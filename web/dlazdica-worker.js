import { loadTile } from './dlazdica.js';
onmessage = async e => { const { id, url, level, y0 } = e.data;
  try { const t = await loadTile(url, level, y0); postMessage({ id, ...t }, [t.h.buffer, t.a.buffer, t.b.buffer]); } catch (err) { postMessage({ id, error: String(err) }); } };
postMessage({ ready: true });
