//! Small, non-browser display language. Only typed text and bounded presentation
//! attributes leave this module. There is no DOM, selector engine, or URL resolver.
use crate::EngineResult;
use serde::Serialize;

#[derive(Serialize)]
pub struct Line {
    pub text: String,
    pub color: String,
    pub size: u32,
    pub bold: bool,
}
#[derive(Serialize)]
pub struct Layout {
    pub background: String,
    pub radius: u32,
    pub lines: Vec<Line>,
}

fn open<'a>(source: &mut &'a str, tag: &str) -> EngineResult<&'a str> {
    let (head, rest) = source
        .trim_start()
        .split_once('>')
        .ok_or("Missing opening tag.")?;
    let attr = head
        .strip_prefix('<')
        .and_then(|s| s.strip_prefix(tag))
        .ok_or("Unsupported tag.")?;
    *source = rest;
    if attr.is_empty() {
        return Ok("");
    }
    let style = attr
        .strip_prefix(" style=\"")
        .and_then(|s| s.strip_suffix('"'))
        .ok_or("Only a double-quoted style attribute is allowed.")?;
    if style.len() > 256
        || !style
            .bytes()
            .all(|b| b.is_ascii_alphanumeric() || b" #:;-".contains(&b))
    {
        return Err("Unsupported characters in style.");
    }
    Ok(style)
}

fn color(value: &str) -> EngineResult<String> {
    if value.len() != 7
        || !value.starts_with('#')
        || !value.as_bytes()[1..].iter().all(u8::is_ascii_hexdigit)
    {
        return Err("Colors must use six hexadecimal digits, e.g. #ffeebb.");
    }
    Ok(value.to_owned())
}
fn pixels(value: &str, min: u32, max: u32) -> EngineResult<u32> {
    value
        .strip_suffix("px")
        .and_then(|s| s.parse().ok())
        .filter(|n| (min..=max).contains(n))
        .ok_or("Invalid size. Use 10–72px text or 0–48px corners.")
}
fn styles(style: &str) -> EngineResult<Vec<(&str, &str)>> {
    let mut list = Vec::new();
    for part in style.split(';').map(str::trim).filter(|s| !s.is_empty()) {
        let (key, value) = part.split_once(':').ok_or("Incomplete style.")?;
        if list.iter().any(|&(k, _)| k == key.trim()) {
            return Err("Duplicate style.");
        }
        list.push((key.trim(), value.trim()));
    }
    Ok(list)
}

pub fn parse(mut source: &str) -> EngineResult<Layout> {
    if source.len() > 8192
        || source
            .chars()
            .any(|c| c.is_control() && !matches!(c, '\n' | '\r' | '\t'))
    {
        return Err("Invalid template or more than 8 KiB.");
    }
    let mut layout = Layout {
        background: "#20344b".into(),
        radius: 20,
        lines: vec![],
    };
    for (key, value) in styles(open(&mut source, "main")?)? {
        match key {
            "background" | "background-color" => layout.background = color(value)?,
            "border-radius" => layout.radius = pixels(value, 0, 48)?,
            _ => return Err("Only background and border-radius are allowed on main."),
        }
    }
    while !source.trim_start().starts_with("</main>") {
        if layout.lines.len() >= 6 {
            return Err("Use up to six lines.");
        }
        let tag = source
            .trim_start()
            .strip_prefix('<')
            .and_then(|s| s.split([' ', '>']).next())
            .unwrap_or("");
        let (size, bold) = match tag {
            "h1" => (44, true),
            "p" => (23, false),
            "small" => (16, false),
            _ => return Err("Use h1, p or small inside main. No scripts, nested tags or links."),
        };
        let mut line = Line {
            text: String::new(),
            color: "#ffffff".into(),
            size,
            bold,
        };
        for (key, value) in styles(open(&mut source, tag)?)? {
            match key {
                "color" => line.color = color(value)?,
                "font-size" => line.size = pixels(value, 10, 72)?,
                "font-weight" if matches!(value, "bold" | "normal") => line.bold = value == "bold",
                _ => return Err("Use color, font-size or font-weight on text."),
            }
        }
        let (text, rest) = source.split_once('<').ok_or("Missing closing tag.")?;
        source = rest
            .strip_prefix(format!("/{tag}>").as_str())
            .ok_or("Mismatched or nested tag.")?;
        if text.trim().is_empty() || text.len() > 512 || text.contains('>') {
            return Err("Use 1–512 bytes of plain text in each tag.");
        }
        line.text = text.trim().to_owned();
        layout.lines.push(line);
    }
    if source.trim() != "</main>" || layout.lines.is_empty() {
        return Err("Use a single main element with text inside.");
    }
    Ok(layout)
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn typed_style_only() {
        let t = parse(r##"<main style="background:#123456"><h1 style="color:#ffaabb;font-size:36px">{time}</h1></main>"##).unwrap();
        assert_eq!(t.lines[0].size, 36);
        for value in [
            "<main><script>example</script></main>",
            "<main><p onclick=\"test\">x</p></main>",
            "<main><p>x</p></main><p>y</p>",
            "<main><p><img></p></main>",
            "<main style=\"background:url(something)\"><p>x</p></main>",
            "<main><p style=\"font-size:9999px\">x</p></main>",
            "<main><p style=\"color:#123456; color:#ff0000\">x</p></main>",
            "<main><p style=\"color:#123456\" id=\"extra\">x</p></main>",
        ] {
            assert!(parse(value).is_err(), "{value}");
        }
    }
}
