use crate::{EngineResult, markup, photo};
use serde::{Deserialize, Serialize};

#[derive(Deserialize, Serialize)]
#[serde(rename_all = "PascalCase", deny_unknown_fields)]
struct Widget {
    kind: String,
    id: String,
    name: String,
    content: String,
    theme: u32,
    x: i32,
    y: i32,
    width: u32,
    #[serde(default)]
    height: u32,
    #[serde(default)]
    pack: String,
    #[serde(default)]
    personal: bool,
    #[serde(default)]
    collection: Option<String>,
    radius: Option<u32>,
    #[serde(default)]
    border: u32,
    #[serde(default)]
    border_color: u32,
    #[serde(default)]
    family: u32,
    #[serde(default)]
    glass_ink: bool,
    #[serde(default)]
    style: u32,
    #[serde(default)]
    scale: u32,
    background: Option<u32>,
    foreground: Option<u32>,
    #[serde(default)]
    effect: u32,
    opacity: Option<u32>,
    gradient: Option<u32>,
    #[serde(default)]
    count: i32,
    #[serde(default)]
    variant: u32,
    #[serde(default)]
    interval: u32,
    #[serde(default)]
    elapsed: u64,
    #[serde(default)]
    lap: u64,
    #[serde(default)]
    focus_minutes: u32,
    #[serde(default)]
    break_minutes: u32,
    #[serde(default)]
    long_minutes: u32,
    #[serde(default)]
    rounds: u32,
    #[serde(default)]
    fed_at: u64,
}

#[derive(Deserialize, Serialize)]
#[serde(rename_all = "PascalCase", deny_unknown_fields)]
struct Workspace {
    version: u32,
    #[serde(default)]
    wallpaper: u8,
    #[serde(default)]
    fit_nexus: bool,
    // Accept pre-0.13 backups without keeping or re-exporting shell preferences.
    #[serde(default, rename = "Dock", skip_serializing)]
    _legacy_dock: Option<serde::de::IgnoredAny>,
    #[serde(deserialize_with = "bounded")]
    items: Vec<Widget>,
    #[serde(default)]
    #[serde(deserialize_with = "bounded")]
    categories: Vec<String>,
    #[serde(default)]
    #[serde(deserialize_with = "bounded")]
    category_icons: Vec<u8>,
    #[serde(default)]
    #[serde(deserialize_with = "bounded")]
    library: Vec<Widget>,
}

// Stop oversized arrays while decoding, before allocating the entire container.
fn bounded<'de, T: Deserialize<'de>, D: serde::Deserializer<'de>>(
    d: D,
) -> Result<Vec<T>, D::Error> {
    struct Limited<T>(std::marker::PhantomData<T>);
    impl<'de, T: Deserialize<'de>> serde::de::Visitor<'de> for Limited<T> {
        type Value = Vec<T>;
        fn expecting(&self, f: &mut std::fmt::Formatter) -> std::fmt::Result {
            f.write_str("a bounded workspace list")
        }
        fn visit_seq<A: serde::de::SeqAccess<'de>>(self, mut seq: A) -> Result<Vec<T>, A::Error> {
            let mut values = Vec::new();
            while let Some(item) = seq.next_element()? {
                if values.len() == 160 {
                    return Err(serde::de::Error::custom("too many entries"));
                }
                values.push(item);
            }
            Ok(values)
        }
    }
    d.deserialize_seq(Limited(std::marker::PhantomData))
}

fn valid_category(name: &str) -> bool {
    !name.is_empty()
        && name.trim() == name
        && name.encode_utf16().count() <= 28
        && !name.chars().any(|c| c.is_control() || forbidden(c))
        && !matches!(
            name.to_lowercase().as_str(),
            "all widgets" | "minimalistic" | "default" | "system"
        )
}

fn forbidden(c: char) -> bool {
    (c.is_control() && !matches!(c, '\n' | '\r' | '\t'))
        || matches!(c,'\u{202a}'..='\u{202e}'|'\u{2066}'..='\u{2069}')
}
impl Widget {
    fn check(&mut self, local: bool) -> EngineResult<()> {
        if self.height == 0 {
            self.height = self.width / 2;
        }
        if self.id.len() != 32
            || !self.id.bytes().all(|b| b.is_ascii_hexdigit())
            || !(240..=960).contains(&self.width)
            || !(100..=960).contains(&self.height)
            || self.x.unsigned_abs() > 100000
            || self.y.unsigned_abs() > 100000
            || self.theme > 5
            || self.name.trim().is_empty()
            || self.name.encode_utf16().count() > 48
            || self.name.chars().any(|c| forbidden(c) || c.is_control())
        {
            return Err("Invalid widget name, identifier or bounds.");
        }
        let custom = self.focus_minutes != 0
            || self.break_minutes != 0
            || self.long_minutes != 0
            || self.rounds != 0;
        if custom
            && (self.kind != "pomodoro"
                || !(1..=60).contains(&self.focus_minutes)
                || !(1..=60).contains(&self.break_minutes)
                || !(1..=60).contains(&self.long_minutes)
                || !(1..=8).contains(&self.rounds))
        {
            return Err("Invalid focus session settings.");
        }
        let cycle = if custom {
            u64::from(
                (self.focus_minutes + self.break_minutes) * (self.rounds - 1)
                    + self.focus_minutes
                    + self.long_minutes,
            ) * 60000
        } else {
            1800000
        };
        let variants = match self.kind.as_str() {
            "gallery" | "pomodoro" => 4,
            "media" | "quote" => 3,
            _ => 2,
        };
        if self.radius.unwrap_or(0) > 480
            || self.border > 16
            || self.family > 8
            || (self.glass_ink && self.kind != "text")
            || self.effect > 6
            || self.opacity.unwrap_or(100) > 100
            || self.gradient.unwrap_or(0) > 0xffffff
            || self.count.unsigned_abs() > 999999
            || (self.kind == "water" && !(0..=8).contains(&self.count))
            || self.variant > variants
            || self.fed_at > 253402300799
            || (self.kind == "room" && (!(50..=90).contains(&self.count) || self.theme > 1))
            || self.elapsed > 359999999
            || self.lap > self.elapsed
            || (self.kind == "pomodoro" && self.elapsed >= cycle)
            || self.style > 4
            || (self.scale != 0 && !(60..=160).contains(&self.scale))
            || [
                self.border_color,
                self.background.unwrap_or(0),
                self.foreground.unwrap_or(0),
            ]
            .iter()
            .any(|n| *n > 0xffffff)
            || (!self.pack.is_empty() && !valid_category(&self.pack))
        {
            return Err("Invalid category or appearance.");
        }
        if let Some(label) = &self.collection
            && !matches!(
                label.as_str(),
                "Minimalistic"
                    | "Midnight"
                    | "Sorbet"
                    | "Neon"
                    | "Glassmorphism"
                    | "Skeuomorphism"
                    | "Liquid glass"
                    | "Neumorphism"
            )
        {
            return Err("Invalid style label.");
        }
        if self.kind == "folder" {
            // Links belong to this desktop only. Portable designs must be empty.
            if self.content.is_empty() {
                return Ok(());
            }
            let paths = self.content.split('\n');
            if !local || self.content.len() > 65536 || paths.clone().count() > 48 {
                return Err("Invalid file collection.");
            }
            for path in paths {
                let b = path.as_bytes();
                if b.len() < 4
                    || !b[0].is_ascii_alphabetic()
                    || &b[1..3] != b":\\"
                    || path.encode_utf16().count() > 259
                    || path.chars().any(|c| c.is_control() || forbidden(c))
                    || path[3..].contains([':', '/', '"', '*', '?', '<', '>', '|'])
                    || path[3..]
                        .split('\\')
                        .any(|s| s.is_empty() || s.ends_with(['.', ' ']))
                {
                    return Err("Invalid file link.");
                }
            }
            return Ok(());
        }
        if self.kind == "gif" {
            if self.theme > 1 {
                return Err("Invalid animation fit.");
            }
            return crate::animation::validate(self.content.as_bytes());
        }
        if self.kind == "gallery" {
            if self.theme > 1
                || !(5..=86400).contains(&self.interval)
                || self.content.len() > 16 * 1024 * 1024
            {
                return Err("Invalid gallery settings.");
            }
            let slides: Vec<_> = self.content.splitn(11, '\n').collect();
            if !(2..=10).contains(&slides.len()) {
                return Err("Select 2 to 10 images.");
            }
            for slide in slides {
                photo::validate(slide.as_bytes())?;
            }
            return Ok(());
        }
        if self.kind == "photo" {
            if self.theme > 1 {
                return Err("Invalid picture layout.");
            }
            photo::validate(self.content.as_bytes())?;
            return Ok(());
        }
        if self.content.chars().any(forbidden) {
            return Err("Unsupported control characters.");
        }
        match self.kind.as_str() {
            "html" if local && self.content.encode_utf16().count() <= 65536 => {
                // Preserve old code as inert text until explicitly edited.
                if markup::parse(&self.content).is_err() {
                    self.kind = "legacy".into();
                }
            }
            "legacy" if local && self.content.encode_utf16().count() <= 65536 => (),
            "html" => {
                markup::parse(&self.content)?;
            }
            "note" if self.content.encode_utf16().count() <= 500 => {}
            "text" | "quote"
                if self.content.encode_utf16().count() <= 500
                    && !self.content.trim().is_empty() => {}
            "countdown"
                if self.content.len() == 10
                    && chrono::NaiveDate::parse_from_str(&self.content, "%Y-%m-%d")
                        .is_ok_and(|d| (1754..=9998).contains(&chrono::Datelike::year(&d))) => {}
            "clock" | "calendar" | "year" | "analog" | "week" | "day" | "memory" | "world"
            | "cpu" | "battery" | "counter" | "water" | "media" | "stopwatch" | "pomodoro"
            | "room" | "pet" | "dial" | "controls" | "charge"
                if self.content.is_empty() => {}
            _ => return Err("Unsupported widget type or invalid content."),
        }
        Ok(())
    }
}
pub fn canonical(input: &[u8], local: bool) -> EngineResult<Vec<u8>> {
    if local {
        let mut state: Workspace =
            serde_json::from_slice(input).map_err(|_| "Invalid workspace JSON.")?;
        if !matches!(state.version, 1..=3)
            || state.wallpaper > 3
            || state.items.len() > 20
            || state.categories.len() > 128
            || state.library.len() > 160
            || state.category_icons.len() > state.categories.len()
            || state.category_icons.iter().any(|&i| i >= 10)
        {
            return Err("Unsupported workspace.");
        }
        state.category_icons.resize(state.categories.len(), 0);
        let mut seen = std::collections::HashSet::new();
        let mut names = std::collections::HashSet::new();
        for name in &state.categories {
            if !valid_category(name) || !names.insert(name.to_lowercase()) {
                return Err("Invalid or duplicate category.");
            }
        }
        if state
            .library
            .iter()
            .any(|w| !state.categories.contains(&w.pack))
        {
            return Err("Unknown category.");
        }
        for w in state.items.iter_mut().chain(&mut state.library) {
            w.check(true)?;
            if !seen.insert(w.id.to_ascii_lowercase()) {
                return Err("Duplicated widget ID.");
            }
        }
        state.version = 3;
        serde_json::to_vec(&state).map_err(|_| "Workspace read failed.")
    } else {
        let mut widget: Widget =
            serde_json::from_slice(input).map_err(|_| "Invalid or unsupported WinWid package.")?;
        widget.check(false)?;
        serde_json::to_vec(&widget).map_err(|_| "Widget read failed.")
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    const ITEM: &str = r#"{"Id":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","Name":"Test","Kind":"html","Content":"<script>x</script>","Theme":0,"Width":360,"X":0,"Y":0}"#;
    #[test]
    fn stop_oversized_workspace_lists() {
        let data = format!(
            r#"{{"Version":3,"Items":[],"CategoryIcons":[{}]}}"#,
            vec!["1"; 161].join(",")
        );
        assert!(serde_json::from_str::<Workspace>(&data).is_err());
    }
    #[test]
    fn reject_active_import_preserve_old_workspace() {
        assert!(canonical(ITEM.as_bytes(), false).is_err());
        let workspace = format!(r#"{{"Version":1,"Items":[{ITEM}]}}"#);
        let parsed = String::from_utf8(canonical(workspace.as_bytes(), true).unwrap()).unwrap();
        assert!(parsed.contains("legacy") && parsed.contains("\"Height\":180"));
    }
    #[test]
    fn file_links_are_local_only() {
        let folder = ITEM.replace("html", "folder");
        for (path, valid) in [
            (r"C:\\Test\\report.docx", true),
            (r"C:\\..\\test", false),
            (r"\\\\server\\share", false),
            ("file://host", false),
            (r"C:\\test:stream", false),
        ] {
            let item = folder.replace("<script>x</script>", path);
            let workspace = format!(r#"{{"Version":3,"Items":[{item}]}}"#);
            assert_eq!(canonical(workspace.as_bytes(), true).is_ok(), valid);
            assert!(canonical(item.as_bytes(), false).is_err());
        }
        assert!(canonical(folder.replace("<script>x</script>", "").as_bytes(), false).is_ok());
    }
    #[test]
    fn validate_design_fields_and_categories() {
        let item = ITEM.replace("html", "text");
        for field in [
            r#""Border":17"#,
            r#""Radius":481"#,
            r#""Variant":3"#,
            r#""Rounds":99"#,
            r#""FedAt":253402300800"#,
            r#""Elapsed":360000000"#,
            r#""Lap":1"#,
            r#""Style":5"#,
            r#""Family":"url(x)""#,
            r#""Background":16777216"#,
            r#""Pack":"bad\u202e""#,
        ] {
            let data = item.replace('}', &format!(",{field}}}"));
            assert!(canonical(data.as_bytes(), false).is_err());
        }
        let names = r#"{"Version":3,"Items":[],"Categories":["Work","work"]}"#;
        assert!(canonical(names.as_bytes(), true).is_err());
        let old = format!(r#"{{"Version":2,"Items":[{item}]}}"#);
        let upgraded = String::from_utf8(canonical(old.as_bytes(), true).unwrap()).unwrap();
        assert!(upgraded.contains("\"Version\":3") && upgraded.contains("\"Library\":[]"));
    }
    #[test]
    fn retired_preferences_are_discarded_on_import() {
        let base = br#"{"Version":3,"Items":[],"Categories":["Study"]}"#;
        let expected = canonical(base, true).unwrap();
        assert!(!String::from_utf8_lossy(&expected).contains("Dock"));
        for legacy in [
            r#"null"#,
            r#"{"Enabled":true,"Style":4,"Size":38,"Gap":10}"#,
            r#"{"Enabled":true,"Native":true,"Style":1,"Reveal":true,"Finish":3}"#,
        ] {
            let input =
                format!(r#"{{"Version":3,"Items":[],"Categories":["Study"],"Dock":{legacy}}}"#);
            assert_eq!(canonical(input.as_bytes(), true).unwrap(), expected);
        }
        assert!(canonical(br#"{"Version":3,"Items":[],"Other":1}"#, true).is_err());
    }
    #[test]
    fn deny_ambiguous_data() {
        let item = ITEM.replace("html", "text");
        assert!(canonical(item.as_bytes(), false).is_ok());
        for key in ["Name", "__type", "File", "Path"] {
            let data = item.replace('}', &format!(",\"{key}\":\"bad\"}}"));
            assert!(canonical(data.as_bytes(), false).is_err());
        }
    }
}
