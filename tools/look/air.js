// The game's air, fog and hours for look pages: a port of Features/Scenery/Resources/Air.hlsl and of
// DayPalette (Features/World/Day.cs). The game is the truth; keep this in step with it.
// Registered as the chunk <air>.
import { chunk } from 'file:///storage/programs/games/wildbrush-refs/shadeland/src/core/gl.js';

const Dawn = [.99, .78, .66, .90, .74, .73, 1, .88, .70, .96, .86, .77, .72, .66, .80, .52, .60, .78,
  1, .88, .80, .95, .85, .83, 1, .86, .62, 1, .95, .72, .9, .95, .93, .98, .012, .006, .014, 0, .70, .72, .88, 1.9, .8, 0, .15];
const Noon = [.86, .88, .86, .74, .84, .88, .78, .87, .90, .66, .80, .88, .46, .63, .84, .38, .56, .82,
  .92, .92, .90, .82, .90, .92, .98, .95, .86, 1, .98, .90, .5, 1.06, 1.12, 1.02, .012, .018, .006, 0, .86, .92, 1, .5, .9, 0, 0];
const Evening = [.98, .71, .61, .62, .70, .75, .99, .82, .68, .68, .75, .79, .74, .58, .72, .39, .49, .68,
  .98, .84, .76, .68, .86, .89, 1, .82, .66, 1, .94, .78, .85, 1, 1, 1, 0, 0, 0, 0, .56, .62, .86, 1, 0, 0, 0];
const Dark = [.22, .30, .50, .19, .27, .48, .16, .24, .45, .14, .22, .43, .06, .09, .25, .05, .08, .22,
  .32, .41, .62, .28, .38, .60, .34, .42, .66, .55, .66, .90, .25, .46, .58, .86, .018, .034, .074, .42, .22, .30, .56, .9, 0, 1, 1];
const Keys = [[0, Dark], [4.2, Dark], [6, Dawn], [8.6, Noon], [15, Noon], [17, Evening], [18.8, Evening], [21.3, Dark], [24, Dark]];

/** The uniforms of <air> at one hour, as Atmosphere.Day and Atmosphere.Fog set them. 17 is the approved evening. */
export function airAt(hour, sea = true) {
  hour = ((hour % 24) + 24) % 24;
  let next = 1;
  while (next < Keys.length - 1 && hour > Keys[next][0]) next++;
  const [a, one] = Keys[next - 1], [b, two] = Keys[next];
  let t = Math.min(1, Math.max(0, (hour - a) / (b - a)));
  t = t * t * (3 - 2 * t);
  const look = one.map((v, i) => v + (two[i] - v) * t);
  const three = (i) => look.slice(i, i + 3);
  const turn = (hour - 17) * 15, rad = Math.PI / 180;
  const sun = (-23 + turn) * rad, light = (-71.6 + turn) * rad;
  const l = [Math.sin(light) * .79, .5, Math.cos(light) * .79], n = Math.hypot(...l);
  return {
    _SkyLo0: three(0), _SkyLo1: three(3), _SkyMi0: three(6), _SkyMi1: three(9), _SkyHi0: three(12), _SkyHi1: three(15),
    _Mist0: three(18), _Mist1: three(21), _Halo: three(24), _SunGlow: [...three(27), look[30]],
    _LandTint: [...three(31), look[37]], _LandLift: three(34), _Haze: look[41], _Night: look[43], _Lamplight: look[44],
    _SunWay: [Math.sin(sun), Math.cos(sun)], _LightDir: l.map((v) => v / n),
    _FogStart: 7, _FogDensity: .0215, _NearShade: 1, _HasSea: sea ? 1 : 0,
  };
}

chunk('air', /* glsl */ `
uniform float _Now, _FogStart, _FogDensity, _NearShade, _Night, _Lamplight, _Haze, _HasSea;
uniform vec3 _SkyLo0, _SkyLo1, _SkyMi0, _SkyMi1, _SkyHi0, _SkyHi1, _Mist0, _Mist1, _Halo, _LandLift, _LightDir;
uniform vec4 _SunGlow, _LandTint;
uniform vec2 _SunWay;
uniform vec3 _Eye; // Unity's _WorldSpaceCameraPos

float Hash21(ivec2 p) {
  uint h = (uint(p.x + 32768) * 1597334673u) ^ (uint(p.y + 32768) * 3812015801u);
  h = (h ^ (h >> 16)) * 1597334673u;
  return float(h >> 8) / 16777216.0;
}
float ns(vec2 p) {
  vec2 cell = floor(p), f = p - cell;
  ivec2 i = ivec2(cell);
  f = f * f * (3. - 2. * f);
  return mix(mix(Hash21(i), Hash21(i + ivec2(1, 0)), f.x), mix(Hash21(i + ivec2(0, 1)), Hash21(i + ivec2(1, 1)), f.x), f.y);
}
float fb(vec2 p) { return ns(p) * .5 + ns(p * 2.03 + 7.) * .27 + ns(p * 4.1 + 3.) * .15 + ns(p * 8.3) * .08; }

float AirX(vec3 d) {
  float flatness = length(d.xz);
  float c = dot(d.xz / max(flatness, 1e-4), _SunWay);
  return -.9 * c * clamp(flatness * 1.5, 0., 1.);
}
vec3 AirAt(float x, float y) {
  float a = smoothstep(-1.3, 1.25, x);
  vec3 lo = mix(_SkyLo0, _SkyLo1, a), mi = mix(_SkyMi0, _SkyMi1, a), hi = mix(_SkyHi0, _SkyHi1, a);
  vec3 c = mix(lo, mi, smoothstep(0., .14, y));
  c = mix(c, hi, smoothstep(.10, .66, y));
  float away = clamp((x + .9) / 1.8, 0., 1.);
  float g = exp(-away * 20. - (y - .15) * (y - .15) * 18.);
  float halo = exp(-away * 4.5 - y * y * 7.);
  c = mix(c, _Halo, halo * .34);
  vec3 rose = _HasSea > .5 ? vec3(.99, .90, .99) : vec3(1);
  return mix(c * mix(vec3(1), rose, halo), _SunGlow.rgb * rose * rose * rose, g * _SunGlow.a * (_HasSea > .5 ? .5 : 1.));
}
vec3 Air(vec3 d) { return AirAt(AirX(d), d.y); }
float Above() { return clamp(1. - _NearShade, 0., 1.); }
vec3 MistTint(float x) { return mix(_Mist0, _Mist1, smoothstep(-.8, .7, x)); }

// The game's sky also draws three painted treelines; look pages have only the air and the clouds.
vec3 SkyColor(vec3 d) {
  vec3 c = Air(d);
  float x = AirX(d);
  if (d.y > .12) {
    float k = smoothstep(.52, .72, fb(vec2(d.x * 2.2 + d.z * .9 + d.y * 1.5 + _Now * .004, d.y * 11.))) * smoothstep(.12, .3, d.y);
    c = mix(c, MistTint(x) * vec3(1.03, 1.01, .99), k * .55);
  }
  return mix(c, mix(Air(vec3(d.x, .02, d.z)), MistTint(x), .25), smoothstep(.05, -.04, d.y) * .8);
}
vec3 Lit(vec3 c) {
  c = mix(c, vec3(dot(c, vec3(.3, .55, .15))), _LandTint.a);
  return c * _LandTint.rgb + _LandLift;
}
vec3 Hazed(vec3 c, vec3 w) {
  vec3 v = w - _Eye;
  float d = length(v);
  v /= max(d, 1e-4);
  float f = 1. - exp(-pow(max(d - _FogStart, 0.) * _FogDensity, 1.15));
  f = max(f, smoothstep(225., 318., length(w.xz)));
  float far = d - (_FogStart - 7.);
  float l = exp(-max(w.y + .6, 0.) * .30) * smoothstep(10., 46., far) * min(.62 * _Haze, .9);
  float x = AirX(v);
  vec3 a = AirAt(x, max(v.y, 0.) * .7 + .02);
  vec3 deep = mix(a * vec3(.80, .66, .80), a * vec3(.50, .76, .94), smoothstep(-.8, .7, x));
  deep = mix(deep, a, Above() * .5);
  vec3 k = deep;
  if (f > .62) k = mix(deep, SkyColor(v), smoothstep(.62, 1., f));
  c = mix(c, k, f);
  return mix(c, mix(a, MistTint(x), .25), l * (1. - f * .4) * (1. - smoothstep(.75, 1., f)));
}
vec3 Fogged(vec3 c, vec3 w) { return Hazed(Lit(c), w); }
vec3 Foreground(vec3 c, vec3 w) {
  float near = smoothstep(11., 3., distance(w, _Eye)) * _NearShade;
  return mix(c, c * vec3(.42, .64, .84) + vec3(0., .008, .02), near);
}
`);
