use crate::EngineResult;
use chrono::{DateTime, Datelike, Timelike, Utc};
use windows::Win32::System::{
    Power::{GetSystemPowerStatus, SYSTEM_POWER_STATUS},
    SystemInformation::{GetTickCount64, GlobalMemoryStatusEx, MEMORYSTATUSEX},
    Threading::GetSystemTimes,
};

// Tokens with their shortest useful time bucket in seconds. Exposed to the picker.
const TOKENS: &[(&str, u32)] = &[
    ("time", 60),
    ("time12", 60),
    ("hour", 3600),
    ("hour12", 3600),
    ("minute", 60),
    ("seconds", 1),
    ("ampm", 3600),
    ("utc", 60),
    ("offset", 60),
    ("unix", 1),
    ("date", 86400),
    ("isoDate", 86400),
    ("day", 86400),
    ("weekday", 86400),
    ("weekdayShort", 86400),
    ("month", 86400),
    ("monthShort", 86400),
    ("monthNumber", 86400),
    ("year", 86400),
    ("quarter", 86400),
    ("week", 86400),
    ("dayOfYear", 86400),
    ("daysInMonth", 86400),
    ("daysLeft", 86400),
    ("greeting", 3600),
    ("dayProgress", 60),
    ("yearProgress", 86400),
    ("ram", 5),
    ("ramUsed", 5),
    ("ramTotal", 60),
    ("battery", 60),
    ("power", 60),
    ("cpu", 1),
    ("uptime", 60),
];
pub fn names() -> String {
    TOKENS
        .iter()
        .map(|(n, _)| format!("{{{n}}}"))
        .collect::<Vec<_>>()
        .join(" ")
}
pub fn period(text: &str) -> u32 {
    TOKENS
        .iter()
        .filter_map(|(token, bucket)| text.contains(&format!("{{{token}}}")).then_some(*bucket))
        .min()
        .unwrap_or(0)
}

// Kernel ticks include idle time. Share a recent sample across all visible widgets.
fn utilization(previous: (u64, u64), current: (u64, u64)) -> Option<u64> {
    let total = current.0.checked_sub(previous.0)?;
    let idle = current.1.checked_sub(previous.1)?;
    (total > 0 && idle <= total).then(|| ((total - idle) * 100 + total / 2) / total)
}

fn cpu() -> String {
    use std::{sync::Mutex, time::Instant};
    use windows::Win32::Foundation::FILETIME;
    struct Sample {
        time: Instant,
        ticks: (u64, u64),
        value: String,
    }
    static LAST: Mutex<Option<Sample>> = Mutex::new(None);
    let mut last = LAST.lock().unwrap_or_else(|e| e.into_inner());
    if let Some(s) = last.as_ref()
        && s.time.elapsed().as_millis() < 450
    {
        return s.value.clone();
    }
    let (mut idle, mut kernel, mut user) = (
        FILETIME::default(),
        FILETIME::default(),
        FILETIME::default(),
    );
    if unsafe { GetSystemTimes(Some(&mut idle), Some(&mut kernel), Some(&mut user)) }.is_err() {
        return "N/A".into();
    }
    let ticks = |t: FILETIME| (u64::from(t.dwHighDateTime) << 32) | u64::from(t.dwLowDateTime);
    let current = (ticks(kernel) + ticks(user), ticks(idle));
    let value = last
        .as_ref()
        .filter(|s| s.time.elapsed().as_secs() < 5)
        .and_then(|s| utilization(s.ticks, current))
        .map_or_else(|| "…".into(), |n| format!("{n}%"));
    *last = Some(Sample {
        time: Instant::now(),
        ticks: current,
        value: value.clone(),
    });
    value
}

fn system(name: &str) -> String {
    if name.starts_with("ram") {
        let mut m = MEMORYSTATUSEX {
            dwLength: size_of::<MEMORYSTATUSEX>() as u32,
            ..Default::default()
        };
        if unsafe { GlobalMemoryStatusEx(&mut m) }.is_ok() {
            return match name {
                "ram" => format!("{}%", m.dwMemoryLoad),
                "ramUsed" => format!(
                    "{:.1} GB",
                    (m.ullTotalPhys - m.ullAvailPhys) as f64 / 1073741824.0
                ),
                _ => format!("{:.1} GB", m.ullTotalPhys as f64 / 1073741824.0),
            };
        }
    } else {
        let mut s = SYSTEM_POWER_STATUS::default();
        if unsafe { GetSystemPowerStatus(&mut s) }.is_ok() {
            if name == "power" {
                return match s.ACLineStatus {
                    0 => "On battery",
                    1 => "Plugged in",
                    _ => "Unknown",
                }
                .into();
            }
            if s.BatteryLifePercent <= 100 {
                return format!("{}%", s.BatteryLifePercent);
            }
        }
    }
    "N/A".into()
}

pub fn expand(text: &str, local: i64, offset: i32) -> EngineResult<String> {
    if text.len() > 8192 || !(-840..=840).contains(&offset) {
        return Err("Invalid value input.");
    }
    let date = DateTime::<Utc>::from_timestamp(local, 0).ok_or("Invalid date.")?;
    let utc = DateTime::<Utc>::from_timestamp(local - offset as i64 * 60, 0)
        .ok_or("Invalid UTC date.")?;
    let days = if date.date_naive().leap_year() {
        366
    } else {
        365
    };
    let mut out = String::with_capacity(text.len());
    let mut rest = text;
    while let Some((part, tail)) = rest.split_once('{') {
        out.push_str(part);
        let Some((key, after)) = tail.split_once('}') else {
            out.push('{');
            rest = tail;
            break;
        };
        rest = after;
        let fmt = |f: &str| date.format(f).to_string();
        let value = match key {
            "time" => fmt("%H:%M"),
            "time12" => fmt("%-I:%M %p"),
            "hour" => fmt("%H"),
            "hour12" => fmt("%-I"),
            "minute" => fmt("%M"),
            "seconds" => fmt("%S"),
            "ampm" => fmt("%p"),
            "utc" => utc.format("%H:%M").to_string(),
            "offset" => format!(
                "UTC{}{:02}:{:02}",
                if offset < 0 { '-' } else { '+' },
                offset.abs() / 60,
                offset.abs() % 60
            ),
            "unix" => utc.timestamp().to_string(),
            "date" => fmt("%-d %b %Y"),
            "isoDate" => fmt("%F"),
            "day" => fmt("%-d"),
            "weekday" => fmt("%A"),
            "weekdayShort" => fmt("%a"),
            "month" => fmt("%B"),
            "monthShort" => fmt("%b"),
            "monthNumber" => fmt("%m"),
            "year" => fmt("%Y"),
            "quarter" => format!("Q{}", (date.month0() / 3) + 1),
            "week" => date.iso_week().week().to_string(),
            "dayOfYear" => date.ordinal().to_string(),
            "daysInMonth" => match date.month() {
                2 => days - 337,
                4 | 6 | 9 | 11 => 30,
                _ => 31,
            }
            .to_string(),
            "daysLeft" => (days - date.ordinal()).to_string(),
            "greeting" => match date.hour() {
                0..=11 => "morning",
                12..=17 => "afternoon",
                _ => "evening",
            }
            .into(),
            "dayProgress" => format!("{}%", date.num_seconds_from_midnight() * 100 / 86400),
            "yearProgress" => format!("{}%", date.ordinal0() * 100 / days),
            "cpu" => cpu(),
            "uptime" => {
                let minutes = unsafe { GetTickCount64() } / 60000;
                format!("{}h {:02}m", minutes / 60, minutes % 60)
            }
            "ram" | "ramUsed" | "ramTotal" | "battery" | "power" => system(key),
            _ => format!("{{{key}}}"),
        };
        out.push_str(&value);
    }
    out.push_str(rest);
    Ok(out)
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn processor_samples() {
        assert_eq!(utilization((100, 60), (300, 210)), Some(25));
        assert_eq!(utilization((100, 60), (100, 60)), None);
        assert_eq!(utilization((100, 60), (200, 10)), None);
        assert_eq!(period("{cpu} {uptime}"), 1);
    }
    #[test]
    fn values_are_literal_and_bounded() {
        assert_eq!(
            expand("{time} {utc} {year} {daysInMonth} {other}", 0, 330).unwrap(),
            "00:00 18:30 1970 31 {other}"
        );
        assert_eq!(period("{time} {seconds}"), 1);
        assert_eq!(period("literal"), 0);
        assert!(!expand(&names(), 0, 0).unwrap().contains('{'));
    }
}
