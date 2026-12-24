// Rozbalenie jednej dlaždice: webp 257 x 771 -> výšky, normály, svetlo a povrchy. Beží vo workeri, v núdzi aj na hlavnom vlákne.
export const T = 257;
export async function loadTile(url, level, y0) {
  const r = await fetch(url); if (!r.ok) throw new Error(url + ' ' + r.status);
  const px = await pixels(await r.blob()), n = T * T, h = new Float32Array(n), a = new Uint8Array(n * 4), b = new Uint8Array(n * 4), step = 1 << level;
  for (let i = 0; i < n; i++) h[i] = px[i * 4] + px[i * 4 + 1] / 256 + y0;
  for (let z = 0; z < T; z++) for (let x = 0; x < T; x++) {
    const i = z * T + x, x0 = x ? i - 1 : i, x1 = x < T - 1 ? i + 1 : i, z0 = z ? i - T : i, z1 = z < T - 1 ? i + T : i;
    const gx = (h[x1] - h[x0]) / ((x1 - x0) * step), gz = (h[z1] - h[z0]) / ((z1 - z0) / T * step), l = 1 / Math.hypot(gx, 1, gz), s = (n + i) * 4, f = (2 * n + i) * 4;
    a[i * 4] = 127.5 - gx * l * 127.5; a[i * 4 + 1] = 127.5 - gz * l * 127.5; a[i * 4 + 2] = px[i * 4 + 2]; a[i * 4 + 3] = px[f];  // normála x, z, slnko, les
    b[i * 4] = px[s]; b[i * 4 + 1] = px[s + 1]; b[i * 4 + 2] = px[s + 2]; b[i * 4 + 3] = px[f + 1];                          // blato, cesta, skala, vzdialenosť od osi cesty
  }
  return { h, a, b };
}
export async function pixels(blob) {
  const im = await createImageBitmap(blob, { colorSpaceConversion: 'none', premultiplyAlpha: 'none' }), w = im.width, h = im.height;
  const c = typeof OffscreenCanvas !== 'undefined' ? new OffscreenCanvas(w, h) : Object.assign(document.createElement('canvas'), { width: w, height: h });
  const x = c.getContext('2d', { willReadFrequently: true }); x.drawImage(im, 0, 0); im.close?.(); const d = x.getImageData(0, 0, w, h).data; d.w = w; d.hh = h; return d;
}
