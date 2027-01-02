use crate::EngineResult;
use base64::{Engine, engine::general_purpose::STANDARD};
use gif::{DecodeOptions, Encoder, Repeat};
use image::{AnimationDecoder, ImageDecoder, Limits, codecs::gif::GifDecoder, imageops};
use std::io::Cursor;

const MAX_BYTES: usize = 8 * 1024 * 1024;
const INVALID: &str = "Choose a valid animated GIF.";
const LARGE: &str =
    "GIF limit: 8 MiB, 960 px per side, 160 frames and 16 million pixels across frames.";

fn unpack(content: &[u8]) -> EngineResult<Vec<u8>> {
    if content.len() > MAX_BYTES.div_ceil(3) * 4 {
        return Err(LARGE);
    }
    STANDARD.decode(content).map_err(|_| INVALID)
}

// Re-encode only indexed frames and palettes. Drop comments, application and text extensions.
fn scan(bytes: &[u8], normalize: bool) -> EngineResult<(usize, Vec<u8>)> {
    if bytes.len() > MAX_BYTES {
        return Err(LARGE);
    }
    let mut options = DecodeOptions::new();
    options.check_frame_consistency(true);
    options.set_memory_limit(gif::MemoryLimit::Bytes(
        std::num::NonZeroU64::new(4 * 1024 * 1024).unwrap(),
    ));
    let mut reader = options.read_info(bytes).map_err(|_| INVALID)?;
    let (w, h) = (reader.width(), reader.height());
    if !(1..=960).contains(&w) || !(1..=960).contains(&h) {
        return Err(LARGE);
    }
    let mut data = Vec::new();
    let mut count = 0;
    {
        let mut writer = if normalize {
            let mut enc =
                Encoder::new(&mut data, w, h, reader.global_palette().unwrap_or_default())
                    .map_err(|_| INVALID)?;
            enc.set_repeat(Repeat::Infinite).map_err(|_| INVALID)?;
            Some(enc)
        } else {
            None
        };
        let colors = reader.global_palette().map_or(0, |p| p.len() / 3);
        while let Some(frame) = reader.read_next_frame().map_err(|_| INVALID)? {
            count += 1;
            if count > 160 || count * w as usize * h as usize > 16_000_000 {
                return Err(LARGE);
            }
            let n = frame.palette.as_ref().map_or(colors, |p| p.len() / 3);
            if frame.width == 0
                || frame.height == 0
                || frame.buffer.iter().any(|&i| i as usize >= n)
            {
                return Err(INVALID);
            }
            if let Some(enc) = writer.as_mut() {
                enc.write_frame(frame).map_err(|_| INVALID)?;
            }
        }
    }
    if count < 2 {
        return Err("Select a GIF with at least two frames.");
    }
    if data.len() > MAX_BYTES {
        return Err(LARGE);
    }
    Ok((count, data))
}

pub fn import(bytes: &[u8]) -> EngineResult<Vec<u8>> {
    let (_, data) = scan(bytes, true)?;
    Ok(STANDARD.encode(data).into_bytes())
}

pub fn validate(content: &[u8]) -> EngineResult<()> {
    scan(&unpack(content)?, false).map(|_| ())
}

// Composite partial frames and disposal modes before resizing. Keep decoded pixels bounded
// independently of the compressed file size. The Windows host receives only BGRA and timings.
pub fn frames(content: &[u8]) -> EngineResult<Vec<u8>> {
    let raw = unpack(content)?;
    let (count, _) = scan(&raw, false)?;
    let mut decoder = GifDecoder::new(Cursor::new(raw)).map_err(|_| INVALID)?;
    let mut limits = Limits::default();
    limits.max_alloc = Some(32 * 1024 * 1024);
    decoder.set_limits(limits).map_err(|_| LARGE)?;
    let (width, height) = decoder.dimensions();
    let scale = (6_000_000.0 / (width * height * count as u32) as f64)
        .sqrt()
        .min(1.);
    let w = ((width as f64 * scale) as u32).max(1);
    let h = ((height as f64 * scale) as u32).max(1);
    let mut buf = Vec::with_capacity(12 + count * (4 + 4 * (w * h) as usize));
    for value in [w, h, count as u32] {
        buf.extend(value.to_le_bytes());
    }
    for frame in decoder.into_frames() {
        if buf.len() >= 12 + count * (4 + 4 * (w * h) as usize) {
            return Err(INVALID);
        }
        let frame = frame.map_err(|_| INVALID)?;
        let (n, d) = frame.delay().numer_denom_ms();
        let delay = n / d.max(1);
        buf.extend(if delay < 20 { 100u32 } else { delay }.to_le_bytes());
        let mut pixels = frame.into_buffer();
        if w != width || h != height {
            pixels = imageops::resize(&pixels, w, h, imageops::FilterType::Triangle);
        }
        for p in pixels.pixels() {
            let [r, g, b, a] = p.0;
            buf.extend([b, g, r, a]);
        }
    }
    if buf.len() != 12 + count * (4 + 4 * (w * h) as usize) {
        return Err(INVALID);
    }
    Ok(buf)
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn animation_is_bounded_and_normalized() {
        let sample = include_bytes!("../../assets/orbit.gif");
        assert!(import(&vec![0; MAX_BYTES + 1]).is_err());
        let encoded = import(sample).unwrap();
        validate(&encoded).unwrap();
        let pixels = frames(&encoded).unwrap();
        assert!(pixels.len() > 12 && pixels.len() < 24_001_000);
        let mut bad = sample.to_vec();
        bad[6..8].copy_from_slice(&4096u16.to_le_bytes());
        assert!(import(&bad).is_err());
        assert!(import(&sample[..19]).is_err());
        assert!(validate(b"https://example.org/image.gif").is_err());
    }
}
