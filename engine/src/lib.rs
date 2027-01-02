//! Narrow native interface. Inputs and outputs are counted byte slices, never executable commands.
mod animation;
mod graphics;
mod markup;
mod media;
mod model;
mod photo;
mod radios;
mod values;

type EngineResult<T> = Result<T, &'static str>;

fn dispatch(op: u32, data: &[u8], local: i64, offset: i32) -> EngineResult<Vec<u8>> {
    let text = || std::str::from_utf8(data).map_err(|_| "Expected UTF-8 text.");
    match op {
        1 => Ok(values::expand(text()?, local, offset)?.into_bytes()),
        2 => Ok(values::names().into_bytes()),
        3 => Ok(values::period(text()?).to_le_bytes().to_vec()),
        4 => serde_json::to_vec(&markup::parse(text()?)?).map_err(|_| "Invalid template."),
        5 => photo::import(data),
        6 => photo::bitmap(data),
        7 => model::canonical(data, false),
        8 => model::canonical(data, true),
        9 => media::request(data),
        10 => animation::import(data),
        11 => animation::frames(data),
        12 => radios::request(data),
        13 if data.is_empty() => radios::wifi_name(),
        _ => Err("Unknown operation."),
    }
}

// The host pins input for this call. One returned boxed slice must be released with
// winwid_free and the unchanged length. No user-controlled pointers cross this ABI.
#[unsafe(no_mangle)]
unsafe extern "C" fn winwid_call(
    op: u32,
    ptr: *const u8,
    len: usize,
    local: i64,
    offset: i32,
    bytes: *mut *mut u8,
    size: *mut usize,
) -> i32 {
    if bytes.is_null() || size.is_null() || !bytes.is_aligned() || !size.is_aligned() {
        return -1;
    }
    unsafe {
        *bytes = std::ptr::null_mut();
        *size = 0;
    }
    if (ptr.is_null() && len != 0) || len > 64 * 1024 * 1024 {
        return -1;
    }
    let data = if len == 0 {
        &[]
    } else {
        unsafe { std::slice::from_raw_parts(ptr, len) }
    };
    let result = std::panic::catch_unwind(|| dispatch(op, data, local, offset))
        .unwrap_or(Err("Native processing failed."));
    let (status, payload) = match result {
        Ok(data) if data.len() <= 64 * 1024 * 1024 => (0, data),
        Ok(_) => (1, b"Result exceeds size limit.".to_vec()),
        Err(reason) => (1, reason.as_bytes().to_vec()),
    };
    unsafe {
        *size = payload.len();
        *bytes = Box::into_raw(payload.into_boxed_slice()).cast();
    }
    status
}
#[unsafe(no_mangle)]
unsafe extern "C" fn winwid_free(data: *mut u8, len: usize) {
    // The caller returns exactly the original allocation and length once.
    if !data.is_null() && len <= 64 * 1024 * 1024 {
        drop(unsafe { Box::from_raw(std::ptr::slice_from_raw_parts_mut(data, len)) });
    }
}

#[cfg(test)]
mod ffi_tests {
    use super::*;
    #[test]
    fn checked_call_and_release() {
        let mut result = std::ptr::null_mut();
        let mut size = 123;
        unsafe {
            assert_eq!(
                winwid_call(1, std::ptr::null(), 1, 0, 0, &mut result, &mut size),
                -1
            );
            assert!(result.is_null() && size == 0);
            assert_eq!(
                winwid_call(2, std::ptr::null(), 0, 0, 0, &mut result, &mut size),
                0
            );
            assert!(!result.is_null() && size > 0);
            winwid_free(result, size);
            assert_eq!(
                winwid_call(99, std::ptr::null(), 0, 0, 0, &mut result, &mut size),
                1
            );
            winwid_free(result, size);
        }
    }
}
