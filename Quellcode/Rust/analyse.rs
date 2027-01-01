fn measure(b: &[u8]) -> (f64, f64) {
    let n = 160 * 48;
    let a = &b[..n];
    let next = if b.len() >= 2 * n { &b[n..2 * n] } else { a };
    let mut diff = 0u32;
    let mut edge = 0u32;
    for i in 0..n {
        diff += a[i].abs_diff(next[i]) as u32;
        if i % 160 > 0 {
            edge += a[i].abs_diff(a[i - 1]) as u32
        }
        if i >= 160 {
            edge += a[i].abs_diff(a[i - 160]) as u32
        }
    }
    (
        (diff as f64 / n as f64 / 19.).min(1.),
        (edge as f64 / n as f64 / 40.).min(1.),
    )
}
pub fn bitrate(f: &Film, k: usize, q: usize) -> u32 {
    let pixels = (f.w as f64 * f.h as f64 / 2073600.).powf(0.82);
    let action = 0.68 + 0.76 * f.motion + 0.62 * f.detail;
    let ceiling = if f.len > 0. && q < 2 {
        (f.bytes as f64 / 125000. / f.len * [0.60, 0.82][q] - 0.224 * f.audio as f64)
            .floor()
            .clamp(1., 240.)
    } else {
        240.
    };
    (7.5 * pixels * (f.fps / 60.).powf(0.62) * action * [0.85, 1., 0.72][k] * [0.66, 1., 1.45][q])
        .round()
        .clamp(1., ceiling) as u32
}

