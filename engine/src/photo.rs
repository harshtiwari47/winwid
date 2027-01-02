use crate::EngineResult;
use base64::{Engine, engine::general_purpose::STANDARD};
use image::{DynamicImage, ImageDecoder, ImageFormat, ImageReader, Limits, imageops::FilterType};
use std::io::Cursor;

fn decode(bytes: &[u8], side: u32, pixels: u64) -> EngineResult<DynamicImage> {
    if bytes.is_empty() || bytes.len() > 20 * 1024 * 1024 {
        return Err("Choose an image under 20 MiB.");
    }
    let format = image::guess_format(bytes).map_err(|_| "Unrecognized image.")?;
    if !matches!(format, ImageFormat::Png | ImageFormat::Jpeg) {
        return Err("Only PNG and JPEG images are supported.");
    }
    let mut reader = ImageReader::with_format(Cursor::new(bytes), format);
    let mut limits = Limits::default();
    limits.max_image_width = Some(side);
    limits.max_image_height = Some(side);
    limits.max_alloc = Some(192 * 1024 * 1024);
    reader.limits(limits);
    let mut decoder = reader
        .into_decoder()
        .map_err(|_| "Invalid or oversized image.")?;
    let (w, h) = decoder.dimensions();
    if w == 0 || h == 0 || w as u64 * h as u64 > pixels || decoder.total_bytes() > 128 * 1024 * 1024
    {
        return Err("Image dimensions exceed the permitted size.");
    }
    let orientation = decoder
        .orientation()
        .map_err(|_| "Invalid image metadata.")?;
    let mut image = DynamicImage::from_decoder(decoder).map_err(|_| "Invalid image data.")?;
    image.apply_orientation(orientation);
    Ok(image)
}

// Re-encode just the visible pixels. No source paths or original metadata leave this function.
pub fn import(bytes: &[u8]) -> EngineResult<Vec<u8>> {
    let mut img = decode(bytes, 8192, 32_000_000)?;
    if img.width() > 960 || img.height() > 960 {
        img = img.resize(960, 960, FilterType::Triangle);
    }
    let mut buf = Cursor::new(Vec::new());
    if img.color().has_alpha() {
        DynamicImage::ImageRgba8(img.to_rgba8()).write_to(&mut buf, ImageFormat::Png)
    } else {
        DynamicImage::ImageRgb8(img.to_rgb8()).write_to(&mut buf, ImageFormat::Jpeg)
    }
    .map_err(|_| "Image could not be converted.")?;
    Ok(STANDARD.encode(buf.get_ref()).into_bytes())
}

fn bundled(input: &[u8]) -> Option<&'static [u8]> {
    match input {
        b"sticker:butterfly" => Some(include_bytes!("../../assets/butterfly.png")),
        b"sticker:headphones" => Some(include_bytes!("../../assets/headphones.png")),
        b"sticker:escape" => Some(include_bytes!("../../assets/escape.png")),
        _ => None,
    }
}

fn uploaded(input: &[u8]) -> EngineResult<DynamicImage> {
    if input.len() > 5_300_000 {
        return Err("Encoded photo too large.");
    }
    let raw = STANDARD
        .decode(input)
        .map_err(|_| "Invalid picture data.")?;
    decode(&raw, 960, 960 * 960)
}

// Static resources are part of the engine. Untrusted images still require a
// full decode, but validation never needs a second, premultiplied pixel buffer.
pub fn validate(input: &[u8]) -> EngineResult<()> {
    if bundled(input).is_none() {
        uploaded(input)?;
    }
    Ok(())
}

pub fn bitmap(input: &[u8]) -> EngineResult<Vec<u8>> {
    let img = match bundled(input) {
        Some(bytes) => decode(bytes, 1536, 1536 * 1536)?,
        None => uploaded(input)?,
    };
    let mut out = Vec::with_capacity(8 + img.width() as usize * img.height() as usize * 4);
    out.extend(img.width().to_le_bytes());
    out.extend(img.height().to_le_bytes());
    for p in img.into_rgba8().pixels() {
        let [r, g, b, a] = p.0;
        let pm = |v: u8| ((v as u16 * a as u16 + 127) / 255) as u8;
        out.extend([pm(b), pm(g), pm(r), a]);
    }
    Ok(out)
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn rejects_non_photos() {
        assert!(import(&vec![0; 20 * 1024 * 1024 + 1]).is_err());
        let mut wide = Cursor::new(Vec::new());
        DynamicImage::new_rgba8(8193, 1)
            .write_to(&mut wide, ImageFormat::Png)
            .unwrap();
        assert!(import(wide.get_ref()).is_err());
        assert!(import(b"<svg></svg>").is_err());
        assert!(bitmap(b"file://image.png").is_err());
        assert!(import(b"\x89PNG\r\n\x1a\n").is_err());
    }
    #[test]
    fn sticker_alpha() {
        for id in ["sticker:escape", "sticker:butterfly", "sticker:headphones"] {
            validate(id.as_bytes()).unwrap();
            let image = bitmap(id.as_bytes()).unwrap();
            assert_eq!(image[11], 0);
            assert!(image[8..].as_chunks::<4>().0.iter().any(|px| px[3] > 170));
        }
        assert!(bitmap(b"sticker:../example").is_err());
        assert!(validate(b"sticker:unknown").is_err());
        assert!(validate(b"iVBORw0KGgo=").is_err());
    }
    #[test]
    fn normalized_image() {
        let mut buf = Cursor::new(Vec::new());
        DynamicImage::new_rgba8(1920, 600)
            .write_to(&mut buf, ImageFormat::Png)
            .unwrap();
        let raw = bitmap(&import(buf.get_ref()).unwrap()).unwrap();
        assert_eq!(raw.len(), 960 * 300 * 4 + 8);
    }
}
