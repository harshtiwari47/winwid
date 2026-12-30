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
}

#[derive(Deserialize, Serialize)]
#[serde(rename_all = "PascalCase", deny_unknown_fields)]
struct Workspace {
    version: u32,
    items: Vec<Widget>,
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
        if !matches!(state.version, 1 | 2) || state.items.len() > 20 {
            return Err("Unsupported workspace.");
        }
        let mut seen = std::collections::HashSet::new();
        for w in &mut state.items {
            w.check(true)?;
            if !seen.insert(w.id.to_ascii_lowercase()) {
                return Err("Duplicated widget ID.");
            }
        }
        state.version = 2;
        serde_json::to_vec(&state).map_err(|_| "Workspace read failed.")
    } else {
        let mut widget: Widget =
            serde_json::from_slice(input).map_err(|_| "Invalid or unsupported .still package.")?;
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
    fn deny_ambiguous_data() {
        let item = ITEM.replace("html", "text");
        assert!(canonical(item.as_bytes(), false).is_ok());
        for key in ["Name", "__type", "File", "Path"] {
            let data = item.replace('}', &format!(",\"{key}\":\"bad\"}}"));
            assert!(canonical(data.as_bytes(), false).is_err());
        }
    }
}
