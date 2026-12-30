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
    radius: Option<u32>,
    #[serde(default)]
    border: u32,
    #[serde(default)]
    border_color: u32,
    #[serde(default)]
    family: u32,
    #[serde(default)]
    style: u32,
    #[serde(default)]
    scale: u32,
    background: Option<u32>,
    foreground: Option<u32>,
}

#[derive(Deserialize, Serialize)]
#[serde(rename_all = "PascalCase", deny_unknown_fields)]
struct Workspace {
    version: u32,
    items: Vec<Widget>,
    #[serde(default)]
    categories: Vec<String>,
    #[serde(default)]
    library: Vec<Widget>,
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
        if self.radius.unwrap_or(0) > 480
            || self.border > 16
            || self.family > 7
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
        if self.kind == "photo" {
            if self.theme > 1 {
                return Err("Invalid picture layout.");
            }
            photo::bitmap(self.content.as_bytes())?;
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
            "text" | "note"
                if self.content.encode_utf16().count() <= 500
                    && !self.content.trim().is_empty() => {}
            "countdown"
                if self.content.len() == 10
                    && chrono::NaiveDate::parse_from_str(&self.content, "%Y-%m-%d")
                        .is_ok_and(|d| (1754..=9998).contains(&chrono::Datelike::year(&d))) => {}
            "clock" | "calendar" | "year" | "analog" | "week" | "day" | "memory" | "world"
            | "cpu" | "battery"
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
            || state.items.len() > 20
            || state.categories.len() > 32
            || state.library.len() > 80
        {
            return Err("Unsupported workspace.");
        }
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
    fn reject_active_import_preserve_old_workspace() {
        assert!(canonical(ITEM.as_bytes(), false).is_err());
        let workspace = format!(r#"{{"Version":1,"Items":[{ITEM}]}}"#);
        let parsed = String::from_utf8(canonical(workspace.as_bytes(), true).unwrap()).unwrap();
        assert!(parsed.contains("legacy") && parsed.contains("\"Height\":180"));
    }
    #[test]
    fn validate_design_fields_and_categories() {
        let item = ITEM.replace("html", "text");
        for field in [
            r#""Border":17"#,
            r#""Radius":481"#,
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
    fn deny_ambiguous_data() {
        let item = ITEM.replace("html", "text");
        assert!(canonical(item.as_bytes(), false).is_ok());
        for key in ["Name", "__type", "File", "Path"] {
            let data = item.replace('}', &format!(",\"{key}\":\"bad\"}}"));
            assert!(canonical(data.as_bytes(), false).is_err());
        }
    }
}
