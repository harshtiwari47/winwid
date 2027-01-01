use crate::EngineResult;
use windows::Media::Control::{
    GlobalSystemMediaTransportControlsSessionManager as Manager,
    GlobalSystemMediaTransportControlsSessionPlaybackStatus as Status,
};
use windows::Win32::System::WinRT::{RO_INIT_MULTITHREADED, RoInitialize, RoUninitialize};

struct Apartment;
impl Drop for Apartment {
    fn drop(&mut self) {
        unsafe { RoUninitialize() };
    }
}

fn display(s: String) -> String {
    s.chars()
        .filter(|c| !c.is_control() && !matches!(c,'\u{202a}'..='\u{202e}'|'\u{2066}'..='\u{2069}'))
        .take(512)
        .collect()
}

// Explicit commands use the state the user saw. A toggle-only player gets
// a toggle only if the fresh state still requires the requested transition.
fn action(cmd: u8, playing: bool, play: bool, pause: bool, toggle: bool) -> u8 {
    match cmd {
        2 if !playing && play => 2,
        4 if playing && pause => 4,
        2 if !playing && toggle => 5,
        4 if playing && toggle => 5,
        1 | 3 => cmd,
        _ => 0,
    }
}

fn run(command: u8) -> windows::core::Result<String> {
    unsafe { RoInitialize(RO_INIT_MULTITHREADED)? };
    let _apartment = Apartment;
    let manager = Manager::RequestAsync()?.get()?;
    let idle = "idle\nNothing playing\nStart music in a player\n000\n0\n0";
    let Ok(session) = manager.GetCurrentSession() else {
        return Ok(idle.into());
    };
    if command == 5 {
        use windows::Storage::Streams::DataReader;
        let p = session.TryGetMediaPropertiesAsync()?.get()?;
        let stream = p.Thumbnail()?.OpenReadAsync()?.get()?;
        let size = stream.Size()?;
        if size == 0 || size > 4 * 1024 * 1024 {
            return Ok(String::new());
        }
        let reader = DataReader::CreateDataReader(&stream.GetInputStreamAt(0)?)?;
        let loaded = reader.LoadAsync(size as u32)?.get()?;
        if loaded as u64 != size {
            return Ok(String::new());
        }
        let mut data = vec![0; loaded as usize];
        reader.ReadBytes(&mut data)?;
        let encoded = crate::photo::import(&data)
            .ok()
            .and_then(|b| String::from_utf8(b).ok())
            .unwrap_or_default();
        return Ok(format!(
            "{}\n{}\n{encoded}",
            display(p.Title()?.to_string_lossy()),
            display(p.Artist()?.to_string_lossy())
        ));
    }
    let info = session.GetPlaybackInfo()?;
    let c = info.Controls()?;
    let cmd = action(
        command,
        info.PlaybackStatus()? == Status::Playing,
        c.IsPlayEnabled()?,
        c.IsPauseEnabled()?,
        c.IsPlayPauseToggleEnabled()?,
    );
    let accepted = match cmd {
        1 if c.IsPreviousEnabled()? => session.TrySkipPreviousAsync()?.get()?,
        2 => session.TryPlayAsync()?.get()?,
        3 if c.IsNextEnabled()? => session.TrySkipNextAsync()?.get()?,
        4 => session.TryPauseAsync()?.get()?,
        5 => session.TryTogglePlayPauseAsync()?.get()?,
        _ => true,
    };
    let properties = session.TryGetMediaPropertiesAsync()?.get()?;
    let title = display(properties.Title()?.to_string_lossy());
    let artist = display(properties.Artist()?.to_string_lossy());
    let info = session.GetPlaybackInfo()?;
    let state = info.PlaybackStatus()?;
    if state == Status::Closed
        || state == Status::Stopped
        || (state != Status::Playing && title.trim().is_empty())
    {
        return Ok(idle.into());
    }
    let c = info.Controls()?;
    let playing = state == Status::Playing;
    let status = if playing { "playing" } else { "paused" };
    let transport = c.IsPlayPauseToggleEnabled()?
        || if playing {
            c.IsPauseEnabled()?
        } else {
            c.IsPlayEnabled()?
        };
    let detail = if accepted {
        artist.as_str()
    } else {
        "Control unavailable"
    };
    let (pos, total) = session
        .GetTimelineProperties()
        .ok()
        .and_then(|line| {
            let start = line.StartTime().ok()?.Duration;
            let total = line.EndTime().ok()?.Duration.checked_sub(start)? / 10_000_000;
            if !(1..=604800).contains(&total) {
                return None;
            }
            let mut position = line.Position().ok()?.Duration.checked_sub(start)? / 10_000_000;
            if playing {
                let updated = line.LastUpdatedTime().ok()?.UniversalTime / 10_000_000 - 11644473600;
                let now = std::time::SystemTime::now()
                    .duration_since(std::time::UNIX_EPOCH)
                    .ok()?
                    .as_secs() as i64;
                if (0..total).contains(&(now - updated)) {
                    position += now - updated;
                }
            }
            Some((position.clamp(0, total), total))
        })
        .unwrap_or_default();
    Ok(format!(
        "{status}\n{title}\n{detail}\n{}{}{}\n{pos}\n{total}",
        c.IsPreviousEnabled()? as u8,
        transport as u8,
        c.IsNextEnabled()? as u8
    ))
}

pub fn request(input: &[u8]) -> EngineResult<Vec<u8>> {
    match input {
        [cmd @ 0..=5] => run(*cmd)
            .map(String::into_bytes)
            .map_err(|_| "Media access unavailable."),
        _ => Err("Unknown media action."),
    }
}

#[test]
fn explicit_play_pause_never_reverse_a_completed_transition() {
    assert_eq!(action(2, false, true, true, true), 2);
    assert_eq!(action(4, true, true, true, true), 4);
    assert_eq!(action(2, true, true, true, true), 0);
    assert_eq!(action(4, false, true, true, true), 0);
    assert_eq!(action(4, true, false, false, true), 5);
    assert_eq!(action(2, false, false, false, false), 0);
}
