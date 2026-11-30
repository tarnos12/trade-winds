#!/usr/bin/env node
// Turns a large AI-drawn pixel-art image back into exact pixels (docs/art/README.md):
//   node tools/art/reduce.cjs <in.png> <out.png> <width> <height> [--key RRGGBB] [--tolerance 40]
// The input must show the art as a grid of <width> × <height> art pixels filling the whole canvas
// (any canvas size, blocks need not be whole numbers of screen pixels). Each output pixel takes the most
// common colour in the middle 60% of its block, so anti-aliased block edges are ignored. A background in
// the --key colour (default: the corner colour when the image has no transparency) becomes alpha 0.
"use strict";
const fs = require("fs");
const zlib = require("zlib");

const [, , inPath, outPath, wArg, hArg, ...rest] = process.argv;
if (!inPath || !outPath || !wArg || !hArg) {
  console.error("usage: reduce.cjs <in.png> <out.png> <width> <height> [--key RRGGBB] [--tolerance 40]");
  process.exit(1);
}
const opt = k => { const i = rest.indexOf(k); return i >= 0 ? rest[i + 1] : null; };
const W = +wArg, H = +hArg;
const tol = +(opt("--tolerance") || 40);

const src = decodePng(fs.readFileSync(inPath));
let key = opt("--key");
let keyRgb = key ? [parseInt(key.slice(0, 2), 16), parseInt(key.slice(2, 4), 16), parseInt(key.slice(4, 6), 16)] : null;
if (!keyRgb && !src.hasAlpha) keyRgb = px(src, 0, 0).slice(0, 3);

const out = Buffer.alloc(W * H * 4);
const bw = src.width / W, bh = src.height / H;
for (let y = 0; y < H; y++)
  for (let x = 0; x < W; x++) {
    const counts = new Map();
    const x0 = Math.floor((x + 0.2) * bw), x1 = Math.ceil((x + 0.8) * bw);
    const y0 = Math.floor((y + 0.2) * bh), y1 = Math.ceil((y + 0.8) * bh);
    for (let sy = y0; sy < y1; sy++)
      for (let sx = x0; sx < x1; sx++) {
        let [r, g, b, a] = px(src, sx, sy);
        if (keyRgb && Math.abs(r - keyRgb[0]) + Math.abs(g - keyRgb[1]) + Math.abs(b - keyRgb[2]) <= tol) a = 0;
        // Bucket colours to 4 bits per channel so JPEG-ish noise in the generator's output collapses together.
        const k = a < 128 ? -1 : ((r >> 4) << 8) | ((g >> 4) << 4) | (b >> 4);
        const e = counts.get(k) || { n: 0, r: 0, g: 0, b: 0 };
        e.n++; e.r += r; e.g += g; e.b += b;
        counts.set(k, e);
      }
    let best = null, bestK = 0;
    for (const [k, e] of counts) if (!best || e.n > best.n) { best = e; bestK = k; }
    const o = (y * W + x) * 4;
    if (bestK === -1) continue;
    out[o] = Math.round(best.r / best.n);
    out[o + 1] = Math.round(best.g / best.n);
    out[o + 2] = Math.round(best.b / best.n);
    out[o + 3] = 255;
  }
fs.writeFileSync(outPath, encodePng(W, H, out));
console.log(`${inPath} (${src.width}×${src.height}, blocks ${bw.toFixed(2)}×${bh.toFixed(2)}) → ${outPath} (${W}×${H})`);

function px(img, x, y) {
  const o = (y * img.width + x) * 4;
  return [img.data[o], img.data[o + 1], img.data[o + 2], img.data[o + 3]];
}

/** Minimal PNG reader: 8-bit greyscale, RGB, palette, grey+alpha or RGBA; not interlaced. Returns RGBA. */
function decodePng(buf) {
  if (buf.readUInt32BE(0) !== 0x89504e47) throw new Error("not a PNG");
  let pos = 8, width = 0, height = 0, depth = 0, type = 0, interlace = 0, palette = null, trns = null;
  const idat = [];
  while (pos < buf.length) {
    const len = buf.readUInt32BE(pos), name = buf.toString("latin1", pos + 4, pos + 8), body = buf.slice(pos + 8, pos + 8 + len);
    if (name === "IHDR") { width = body.readUInt32BE(0); height = body.readUInt32BE(4); depth = body[8]; type = body[9]; interlace = body[12]; }
    else if (name === "PLTE") palette = body;
    else if (name === "tRNS") trns = body;
    else if (name === "IDAT") idat.push(body);
    else if (name === "IEND") break;
    pos += 12 + len;
  }
  if (depth !== 8 || interlace) throw new Error(`unsupported PNG (bit depth ${depth}, interlace ${interlace})`);
  const ch = { 0: 1, 2: 3, 3: 1, 4: 2, 6: 4 }[type];
  const raw = zlib.inflateSync(Buffer.concat(idat));
  const stride = width * ch, data = Buffer.alloc(width * height * 4);
  let prev = Buffer.alloc(stride), p = 0;
  for (let y = 0; y < height; y++) {
    const f = raw[p++], line = Buffer.from(raw.slice(p, p + stride));
    p += stride;
    for (let i = 0; i < stride; i++) {
      const a = i >= ch ? line[i - ch] : 0, b = prev[i], c = i >= ch ? prev[i - ch] : 0;
      let v = line[i];
      if (f === 1) v += a;
      else if (f === 2) v += b;
      else if (f === 3) v += (a + b) >> 1;
      else if (f === 4) { const pa = Math.abs(b - c), pb = Math.abs(a - c), pc = Math.abs(a + b - 2 * c); v += pa <= pb && pa <= pc ? a : pb <= pc ? b : c; }
      line[i] = v & 255;
    }
    for (let x = 0; x < width; x++) {
      const o = (y * width + x) * 4, s = x * ch;
      if (type === 6) line.copy(data, o, s, s + 4);
      else if (type === 2) { data[o] = line[s]; data[o + 1] = line[s + 1]; data[o + 2] = line[s + 2]; data[o + 3] = 255; }
      else if (type === 0) { data[o] = data[o + 1] = data[o + 2] = line[s]; data[o + 3] = 255; }
      else if (type === 4) { data[o] = data[o + 1] = data[o + 2] = line[s]; data[o + 3] = line[s + 1]; }
      else { const k = line[s]; palette.copy(data, o, k * 3, k * 3 + 3); data[o + 3] = trns && k < trns.length ? trns[k] : 255; }
    }
    prev = line;
  }
  return { width, height, data, hasAlpha: type === 6 || type === 4 || !!trns };
}

function encodePng(w, h, rgba) {
  const raw = Buffer.alloc((w * 4 + 1) * h);
  for (let y = 0; y < h; y++) rgba.copy(raw, y * (w * 4 + 1) + 1, y * w * 4, (y + 1) * w * 4);
  const chunk = (name, body) => {
    const len = Buffer.alloc(4); len.writeUInt32BE(body.length);
    const nb = Buffer.concat([Buffer.from(name, "latin1"), body]);
    const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(nb) >>> 0);
    return Buffer.concat([len, nb, crc]);
  };
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(w, 0); ihdr.writeUInt32BE(h, 4); ihdr[8] = 8; ihdr[9] = 6;
  return Buffer.concat([Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]), chunk("IHDR", ihdr), chunk("IDAT", zlib.deflateSync(raw)), chunk("IEND", Buffer.alloc(0))]);
}

function crc32(b) {
  let c, crc = 0xffffffff;
  for (let n = 0; n < b.length; n++) {
    c = (crc ^ b[n]) & 0xff;
    for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
    crc = (crc >>> 8) ^ c;
  }
  return crc ^ 0xffffffff;
}
