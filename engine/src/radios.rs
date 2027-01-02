//! Radio access starts on the UI thread only after a user click. A worker
//! consumes the single pending action and checks actual hardware state.
use crate::EngineResult;
use std::sync::Mutex;
use windows::Devices::Radios::{Radio, RadioAccessStatus, RadioKind, RadioState};
use windows::Foundation::IAsyncOperation;
use windows::Win32::System::WinRT::{RO_INIT_MULTITHREADED, RoInitialize, RoUninitialize};

struct Pending {
    access: IAsyncOperation<RadioAccessStatus>,
    index: usize,
    desired: RadioState,
}
static PENDING: Mutex<Option<Pending>> = Mutex::new(None);

struct Apartment;
impl Drop for Apartment {
    fn drop(&mut self) {
        unsafe { RoUninitialize() };
    }
}

fn index(kind: RadioKind) -> Option<usize> {
    match kind {
        RadioKind::WiFi => Some(0),
        RadioKind::Bluetooth => Some(1),
        _ => None,
    }
}

fn worker(task: Option<Pending>) -> windows::core::Result<Vec<u8>> {
    unsafe { RoInitialize(RO_INIT_MULTITHREADED)? };
    let _apartment = Apartment;
    let mut result = vec![0, 0, 0];
    let mut devices: [Option<Radio>; 2] = [None, None];
    for radio in Radio::GetRadiosAsync()?.get()? {
        if let Some(i) = index(radio.Kind()?) {
            let state = radio.State()?;
            if matches!(state, RadioState::On | RadioState::Off)
                && (devices[i].is_none() || state == RadioState::On)
            {
                result[i] = state.0 as u8;
                devices[i] = Some(radio);
            }
        }
    }
    if let Some(task) = task
        && task.access.get()? == RadioAccessStatus::Allowed
        && let Some(radio) = &devices[task.index]
        && (radio.State()? == task.desired
            || radio.SetStateAsync(task.desired)?.get()? == RadioAccessStatus::Allowed)
    {
        result[2] = 1;
        result[task.index] = radio.State()?.0 as u8;
    }
    Ok(result)
}

// Only read a currently connected WLAN. Do not list remembered or nearby SSIDs.
pub fn wifi_name() -> EngineResult<Vec<u8>> {
    use windows::Networking::Connectivity::{NetworkConnectivityLevel, NetworkInformation};
    let unavailable = "Wi-Fi name unavailable";
    unsafe { RoInitialize(RO_INIT_MULTITHREADED).map_err(|_| unavailable)? };
    let _apartment = Apartment;
    for profile in NetworkInformation::GetConnectionProfiles().map_err(|_| unavailable)? {
        if profile.IsWlanConnectionProfile().unwrap_or(false)
            && profile
                .GetNetworkConnectivityLevel()
                .map_err(|_| unavailable)?
                != NetworkConnectivityLevel::None
        {
            let name = profile
                .WlanConnectionProfileDetails()
                .and_then(|w| w.GetConnectedSsid())
                .map_err(|_| unavailable)?
                .to_string_lossy();
            let safe: String = name
                .chars()
                .filter(|c| {
                    !c.is_control()
                        && !matches!(*c, '\u{202a}'..='\u{202e}' | '\u{2066}'..='\u{2069}')
                })
                .take(32)
                .collect();
            if safe.trim().is_empty() {
                return Err(unavailable);
            }
            return Ok(safe.into_bytes());
        }
    }
    Ok(Vec::new())
}

pub fn request(data: &[u8]) -> EngineResult<Vec<u8>> {
    let error = "Radio access is unavailable.";
    match data {
        [] => worker(None).map_err(|_| error),
        [i @ 0..=1, state @ 1..=2] => {
            let access = Radio::RequestAccessAsync().map_err(|_| error)?;
            *PENDING.lock().map_err(|_| error)? = Some(Pending {
                access,
                index: *i as usize,
                desired: RadioState(*state as i32),
            });
            Ok(vec![1])
        }
        [2] => {
            let action = PENDING.lock().map_err(|_| error)?.take().ok_or(error)?;
            worker(Some(action)).map_err(|_| error)
        }
        _ => Err("Invalid radio action."),
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn radio_commands_are_bounded() {
        assert_eq!(index(RadioKind::WiFi), Some(0));
        assert_eq!(index(RadioKind::Bluetooth), Some(1));
        assert_eq!(index(RadioKind::MobileBroadband), None);
        for invalid in [&[2, 1][..], &[0, 3], &[1, 0], &[0, 1, 2], &[2]] {
            assert!(request(invalid).is_err());
        }
    }
}
