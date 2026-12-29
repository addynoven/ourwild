// One full-screen fragment shader, drawn with Shadeland's own GL layer, so its chunks can be included.
//
//   import { show } from '<path>/tools/look/look.js';
//   show({ chunks: ['core/chunks.js'], frag: `#include <air> ...`, textures: true });
//
// The page's address sets the view: ?hour=21.5&eye=x,y,z&at=x,y,z&time=seconds
import { airAt } from './air.js';

const SHADELAND = 'file:///storage/programs/games/wildbrush-refs/shadeland/src/';
const ask = new URLSearchParams(location.search);
const triple = (name, fallback) => (ask.has(name) ? ask.get(name).split(',').map(Number) : fallback);

function fail(error) {
  console.error('LOOK-ERROR ' + (error.message || error));
  document.body.innerHTML = '<pre style="color:#fff;background:#300;margin:0;padding:16px;white-space:pre-wrap"></pre>';
  document.body.firstChild.textContent = error.stack || String(error);
}

export async function show({ frag, chunks = [], textures = false, hour = 17, eye = [0, 2.2, -6], at = [0, 1.5, 6], uniforms = {} }) {
  try {
    const { Program, createTexture, FULLSCREEN_VS, drawFullscreen, setState } = await import(SHADELAND + 'core/gl.js');
    for (const file of chunks) await import(SHADELAND + file);
    const canvas = document.body.appendChild(document.createElement('canvas'));
    canvas.width = Number(ask.get('w') ?? innerWidth);
    canvas.height = Number(ask.get('h') ?? innerHeight);
    const gl = canvas.getContext('webgl2', { preserveDrawingBuffer: true });
    gl.getExtension('EXT_color_buffer_float');
    const ctx = { gl, shared: {}, program: (name, vs, fs, defines) => new Program(gl, name, vs, fs, ctx.shared, defines) };
    // What a sampler with no picture gets.
    ctx.shared._fallback = createTexture(gl, { w: 1, h: 1 });
    // Shadeland's noise, cell and brush textures (uNoiseTex, uCellTex, uDabTex).
    if (textures) (await import(SHADELAND + 'core/textures.js')).buildTextures(ctx);

    const from = triple('eye', eye), to = triple('at', at);
    const forward = to.map((v, i) => v - from[i]);
    const length = Math.hypot(...forward);
    forward.forEach((v, i) => (forward[i] = v / length));
    // Unity's axes: y up, z forward, x to the right.
    const flat = Math.hypot(forward[2], forward[0]) || 1;
    const right = [forward[2] / flat, 0, -forward[0] / flat];
    const up = [forward[1] * right[2] - forward[2] * right[1], forward[2] * right[0] - forward[0] * right[2],
      forward[0] * right[1] - forward[1] * right[0]];

    const program = ctx.program('look', FULLSCREEN_VS, frag);
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    gl.viewport(0, 0, canvas.width, canvas.height);
    setState(gl, { depth: false, write: false });
    program.use().set({
      ...airAt(Number(ask.get('hour') ?? hour)), ...uniforms,
      _Now: Number(ask.get('time') ?? 3), _Eye: from, _Forward: forward, _Right: right, _Up: up,
      _Lens: [Math.tan(28 * Math.PI / 180) * canvas.width / canvas.height, Math.tan(28 * Math.PI / 180)],
    });
    drawFullscreen(gl);
  } catch (error) {
    fail(error);
  }
}
