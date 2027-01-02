//! Per-pointer work is limited to small affine transforms on GPU-resident visuals.
//! The host supplies only premultiplied bitmaps and display-local coordinates.
use super::*;
use windows::Foundation::Numerics::Matrix3x2;

#[derive(Clone, Copy)]
#[repr(C)]
pub(super) struct Geometry {
    kind: u32,
    x: i32,
    y: i32,
    width: u32,
    height: u32,
}

impl Geometry {
    fn valid(self) -> bool {
        (1..=4).contains(&self.kind)
            && self.x.unsigned_abs() <= 8192
            && self.y.unsigned_abs() <= 8192
            && (1..=8192).contains(&self.width)
            && (1..=8192).contains(&self.height)
    }

    fn transform(self, u: f32, v: f32, px: f32, py: f32) -> Matrix3x2 {
        let (w, h) = (self.width as f32, self.height as f32);
        let (x, y) = (self.x as f32, self.y as f32);
        let (cx, cy) = (x + w * 0.5, y + h * 0.5);
        let (mut a, mut b, mut c, mut d, mut dx, mut dy) = (1., 0., 0., 1., cx, cy);
        match self.kind {
            1 => {
                let angle = (py - cy).atan2(px - cx);
                (b, a) = angle.sin_cos();
                c = -b;
                d = a;
            }
            2 => {
                // Parallax and tilt in the luminous curtain.
                a = 1.14;
                b = u * 0.115 * h / w;
                dy += v * h * 0.26;
                dx += u * w * 0.1;
            }
            3 => {
                // The foreground glass moves against the light.
                a = 1.12;
                d = 1.12;
                dx -= u * w * 0.105;
                dy -= v * h * 0.105;
            }
            _ => {
                dx = px;
                dy = py;
            }
        }
        Matrix3x2 {
            M11: a,
            M12: b,
            M21: c,
            M22: d,
            M31: dx - (a * w + c * h) * 0.5,
            M32: dy - (b * w + d * h) * 0.5,
        }
    }
}

// The software fallback and gallery use the same math as the desktop compositor.
#[unsafe(no_mangle)]
unsafe extern "C" fn winwid_transform(
    geo: Geometry,
    w: u32,
    h: u32,
    x: i32,
    y: i32,
    out: *mut Matrix3x2,
) -> i32 {
    if !geo.valid() || out.is_null() || !out.is_aligned() || w == 0 || h == 0 {
        return -1;
    }
    let (x, y) = (x as f32, y as f32);
    unsafe {
        out.write(geo.transform(x / w as f32 - 0.5, y / h as f32 - 0.5, x, y));
    }
    0
}

pub(super) struct Sprite {
    visual: IDCompositionVisual,
    _chain: IDXGISwapChain1,
    geo: Geometry,
}
impl Sprite {
    unsafe fn upload(parent: &Layer, geo: Geometry, pixels: *const c_void) -> Result<Self> {
        let dev = &parent.device;
        let desc = DXGI_SWAP_CHAIN_DESC1 {
            Width: geo.width,
            Height: geo.height,
            Format: DXGI_FORMAT_B8G8R8A8_UNORM,
            SampleDesc: DXGI_SAMPLE_DESC {
                Count: 1,
                Quality: 0,
            },
            BufferUsage: DXGI_USAGE_RENDER_TARGET_OUTPUT,
            BufferCount: 2,
            SwapEffect: DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL,
            AlphaMode: DXGI_ALPHA_MODE_PREMULTIPLIED,
            ..Default::default()
        };
        // Upload once, before attaching the visual. Its lifetime is tied to the root.
        unsafe {
            let chain = dev
                .factory
                .CreateSwapChainForComposition(&dev.gpu, &desc, None)?;
            let texture: ID3D11Texture2D = chain.GetBuffer(0)?;
            dev.context
                .UpdateSubresource(&texture, 0, None, pixels, 4 * geo.width, 0);
            chain.Present(0, DXGI_PRESENT(0)).ok()?;
            let visual = dev.composer.CreateVisual()?;
            visual.SetContent(&chain)?;
            parent.visual.AddVisual(&visual, true, None)?;
            Ok(Self {
                visual,
                _chain: chain,
                geo,
            })
        }
    }
}

#[unsafe(no_mangle)]
unsafe extern "C" fn winwid_sprite(
    handle: *mut c_void,
    geo: Geometry,
    pixels: *const c_void,
    stride: u32,
) -> i32 {
    let Some(layer) = (unsafe { handle.cast::<Layer>().as_mut() }) else {
        return -1;
    };
    if !geo.valid()
        || pixels.is_null()
        || geo.width * geo.height > 16_777_216
        || stride != geo.width * 4
        || layer.sprites.len() >= 2
    {
        return -1;
    }
    match unsafe { Sprite::upload(layer, geo, pixels) } {
        Ok(s) => {
            layer.sprites.push(s);
            0
        }
        Err(e) => e.code().0,
    }
}

#[unsafe(no_mangle)]
unsafe extern "C" fn winwid_pointer(handle: *mut c_void, x: i32, y: i32) -> i32 {
    let Some(layer) = (unsafe { handle.cast::<Layer>().as_ref() }) else {
        return -1;
    };
    let (x, y) = (x as f32, y as f32);
    let (u, v) = (x / layer.width as f32 - 0.5, y / layer.height as f32 - 0.5);
    for sprite in &layer.sprites {
        let m = sprite.geo.transform(u, v, x, y);
        if let Err(e) = unsafe { sprite.visual.SetTransform2(&m) } {
            return e.code().0;
        }
    }
    unsafe { layer.device.composer.Commit() }.map_or_else(|e| e.code().0, |_| 0)
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn pointer_hit_and_rotation_are_exact() {
        let geo = Geometry {
            kind: 4,
            x: 0,
            y: 0,
            width: 128,
            height: 128,
        };
        let m = geo.transform(0., 0., 137., 209.);
        assert_eq!((m.M31, m.M32), (73., 145.));
        let ring = Geometry {
            kind: 1,
            x: 26,
            y: 26,
            ..geo
        };
        let m = ring.transform(0., 0., 90., 190.);
        assert!((m.M12 - 1.).abs() < 0.0001 && (m.M31 - 154.).abs() < 0.0001);
        assert!(!Geometry { width: 0, ..geo }.valid());
    }
}
