# Look pages

Try a shader in a few seconds, without Unity. A private headless Chrome draws the page, silently, and closes.

    tools/look/look.sh shore.html /tmp/shore.jpg
    tools/look/look.sh "shore.html?hour=21.5&eye=1,9,-9&at=0,0,6&time=4" /tmp/night.jpg 960 540

`hour` 17 is the approved evening, 12 day, 21.5 night. Copy `shore.html` for your own page (keep it in your part's
files). `look.js` has `show({ chunks, frag, textures, eye, at, uniforms })`; `<air>` is our fog and light.
Shadeland's chunks: list the file in `chunks` (e.g. `'water/foam.js'`), then `#include <name>`; `textures: true`
gives `uNoiseTex`, `uCellTex`, `uDabTex`. Chunks that need its terrain (`<world>`, `<shore>`) need those textures
filled by your page. Shadeland is MIT: credit it where you port from it.

## GLSL here to our HLSL

| Here (GLSL) | In `Scenery/Resources/*.hlsl` |
|---|---|
| `vec2 vec3 vec4`, `ivec2`, `mat2` | `float2 float3 float4`, `int2`, `float2x2` (rows first: `mul(m, v)`, and transpose the literal) |
| `mix`, `fract`, `clamp(x,0.,1.)` | `lerp`, `frac`, `saturate` |
| `mod(x,y)` | `x - y * floor(x / y)` (`fmod` differs below zero) |
| `atan(y,x)` | `atan2(y,x)` |
| `vec3(x)` | `float3(x, x, x)` or `x.xxx` |
| `m * v` | `mul(m, v)` |
| `texture(t,uv)`, `textureLod` | `SAMPLE_TEXTURE2D(t, sampler_t, uv)`, `SAMPLE_TEXTURE2D_LOD` |
| `textureGrad(t,uv,dx,dy)` | `SAMPLE_TEXTURE2D_GRAD` |
| `dFdx dFdy fwidth` | `ddx ddy fwidth` |
| `discard` | `clip(-1)` or `discard` |
| `uniform` | a global set with `Shader.SetGlobal...` |
| `_Eye` | `_WorldSpaceCameraPos` |

- Axes are the game's: y up, z forward. `Fogged(colour, worldPosition)` is the same function in both.
- `smoothstep(hi, lo, x)` works here and in HLSL (plain GLSL leaves it undefined).
- The look page has no painted treelines, shade map or `GroundColor`, and no painted filter on top: judge the
  final look in the game.
