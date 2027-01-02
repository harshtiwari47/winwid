//! One UI-thread device shared by all widget surfaces. COM references are RAII-owned.
use std::{
    cell::RefCell,
    ffi::c_void,
    rc::{Rc, Weak},
};
use windows::{
    Win32::{
        Foundation::{E_FAIL, HMODULE, HWND},
        Graphics::{
            Direct3D::*,
            Direct3D11::*,
            DirectComposition::*,
            Dxgi::{Common::*, *},
        },
    },
    core::{Interface, Result},
};

struct Device {
    gpu: ID3D11Device,
    context: ID3D11DeviceContext,
    composer: IDCompositionDevice,
    factory: IDXGIFactory2,
}
thread_local! {static SHARED: RefCell<Weak<Device>> = const {RefCell::new(Weak::new())};}

impl Device {
    fn acquire() -> Result<Rc<Device>> {
        if let Some(found) = SHARED.with_borrow(|d| d.upgrade()) {
            return Ok(found);
        }
        let mut device = None;
        let mut context = None;
        // Both drivers return COM references initialized on this STA thread.
        for driver in [D3D_DRIVER_TYPE_HARDWARE, D3D_DRIVER_TYPE_WARP] {
            let attempt = unsafe {
                D3D11CreateDevice(
                    None,
                    driver,
                    HMODULE::default(),
                    D3D11_CREATE_DEVICE_BGRA_SUPPORT,
                    None,
                    D3D11_SDK_VERSION,
                    Some(&mut device),
                    None,
                    Some(&mut context),
                )
            };
            if attempt.is_ok() {
                break;
            }
            if driver == D3D_DRIVER_TYPE_WARP {
                attempt?;
            }
        }
        let gpu = device.ok_or(E_FAIL)?;
        let dxgi: IDXGIDevice = gpu.cast()?;
        let value = Rc::new(Device {
            gpu,
            context: context.ok_or(E_FAIL)?,
            composer: unsafe { DCompositionCreateDevice(&dxgi)? },
            factory: unsafe { CreateDXGIFactory1()? },
        });
        SHARED.with_borrow_mut(|d| *d = Rc::downgrade(&value));
        Ok(value)
    }
}

mod motion;

struct Layer {
    _target: IDCompositionTarget,
    visual: IDCompositionVisual,
    sprites: Vec<motion::Sprite>,
    texture: ID3D11Texture2D,
    chain: IDXGISwapChain1,
    device: Rc<Device>,
    width: u32,
    height: u32,
}

impl Layer {
    fn new(window: HWND, width: u32, height: u32) -> Result<Self> {
        let device = Device::acquire()?;
        let desc = DXGI_SWAP_CHAIN_DESC1 {
            Width: width,
            Height: height,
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
        // Caller owns the child HWND and holds it until layer destruction.
        unsafe {
            let chain = device
                .factory
                .CreateSwapChainForComposition(&device.gpu, &desc, None)?;
            let texture = chain.GetBuffer(0)?;
            let target = device.composer.CreateTargetForHwnd(window, true)?;
            let visual = device.composer.CreateVisual()?;
            visual.SetContent(&chain)?;
            target.SetRoot(&visual)?;
            device.composer.Commit()?;
            Ok(Self {
                _target: target,
                visual,
                sprites: Vec::new(),
                texture,
                chain,
                device,
                width,
                height,
            })
        }
    }
}

#[unsafe(no_mangle)]
extern "C" fn winwid_attach(window: *mut c_void, w: u32, h: u32) -> *mut c_void {
    if window.is_null()
        || !(1..=8192).contains(&w)
        || !(1..=8192).contains(&h)
        || w * h > 16_777_216
    {
        return std::ptr::null_mut();
    }
    Layer::new(HWND(window), w, h)
        .map(|layer| Box::into_raw(Box::new(layer)).cast())
        .unwrap_or_default()
}

// The host passes only its own live layer and a locked PArgb bitmap on the same thread.
#[unsafe(no_mangle)]
unsafe extern "C" fn winwid_draw(
    handle: *mut c_void,
    pixels: *const c_void,
    width: u32,
    height: u32,
    stride: u32,
) -> i32 {
    let Some(layer) = (unsafe { handle.cast::<Layer>().as_ref() }) else {
        return -1;
    };
    if pixels.is_null() || width != layer.width || height != layer.height || stride != 4 * width {
        return -1;
    }
    unsafe {
        layer
            .device
            .context
            .UpdateSubresource(&layer.texture, 0, None, pixels, stride, 0);
        let hr = layer.chain.Present(0, DXGI_PRESENT(0));
        if hr.is_err() {
            SHARED.with_borrow_mut(|shared| *shared = Weak::new());
        }
        hr.0
    }
}

#[unsafe(no_mangle)]
unsafe extern "C" fn winwid_detach(handle: *mut c_void) {
    if !handle.is_null() {
        drop(unsafe { Box::from_raw(handle.cast::<Layer>()) });
    }
}
