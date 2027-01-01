// SaarOSS Smart Encoder 0.7.0 / Studio RC2 – GPL-3.0
// Die beiden Berechnungen in analyse.rs stammen unverändert aus core.rs.
pub struct Film {
    w: u32,
    h: u32,
    fps: f64,
    len: f64,
    bytes: u64,
    audio: u32,
    motion: f64,
    detail: f64,
}
include!("analyse.rs");
/// # Safety
/// data zeigt auf len Bytes mit einem oder zwei 160x48-Graubildern.
#[no_mangle]
pub unsafe extern "C" fn saar_analyse(data: *const u8, len: usize) -> u64 {
    if data.is_null() || !(7680..=15360).contains(&len) {
        return u64::MAX;
    }
    let (a, b) = measure(unsafe { std::slice::from_raw_parts(data, len) });
    (((a * 10000.).round() as u64) << 32) | (b * 10000.).round() as u64
}
#[no_mangle]
pub extern "C" fn saar_rate(
    w: u32,
    h: u32,
    fps: u32,
    motion: f64,
    detail: f64,
    codec: usize,
    level: usize,
) -> u32 {
    if w == 0
        || h == 0
        || fps == 0
        || codec > 3
        || level > 2
        || !(0.0..=1.0).contains(&motion)
        || !(0.0..=1.0).contains(&detail)
    {
        return 0;
    }
    // Ein Schnitt hat keine vergleichbare Quelldateigröße. Keine Größenkappung.
    let f = Film {
        w,
        h,
        fps: fps as f64,
        len: 0.,
        bytes: 0,
        audio: 0,
        motion,
        detail,
    };
    if codec == 3 {
        (bitrate(&f, 1, level) as f64 * 1.35).round().min(240.) as u32
    } else {
        bitrate(&f, codec, level)
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn moving() {
        let mut data = vec![0u8; 15360];
        data[7680..].fill(200);
        assert_eq!(
            unsafe { saar_analyse(data.as_ptr(), data.len()) },
            10000u64 << 32
        );
    }
    #[test]
    fn widescreen() {
        assert_eq!(saar_rate(5120, 1440, 60, 0.24, 0.46, 1, 0), 16);
        assert_eq!(saar_rate(5120, 1440, 60, 0.24, 0.46, 0, 1), 21);
    }
    #[test]
    fn bounds() {
        assert_eq!(saar_rate(1, 1, 60, 0., 0., 4, 0), 0);
        assert_eq!(saar_rate(100, 30, 30, f64::NAN, 0., 0, 0), 0);
    }
}

