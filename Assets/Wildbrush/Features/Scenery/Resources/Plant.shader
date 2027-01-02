// Grass takes the colour of the ground under it; bushes, ferns and flowers keep their own.
Shader "Wildbrush/Plant"
{
    Properties { _Pictures ("Pictures", 2DArray) = "" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            AlphaToMask On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ WILDBRUSH_PHONE WILDBRUSH_PC
            #include "Card.hlsl"
            #include "GrassMotion.hlsl"
            #include "Holes.hlsl"

            TEXTURE2D_ARRAY(_Pictures);
            SAMPLER(sampler_Pictures);
            float4 _Walker, _GrassEdge;

            CardOut Vert(CardIn v)
            {
                CardOut o = Stand(v, .12, .45, v.data.w < .5 ? .10 : .04, v.data.w < .5 ? 1.3 : .9);
                // Grass sinks into the winter's snow.
                if (v.data.w < .5 && SeasonAny())
                {
                    o.w.y = lerp(o.w.y, o.foot.y, SeasonAt(o.foot.xz).y * .6);
                    o.cs = TransformWorldToHClip(o.w);
                }
                float3 rest = o.w;
                if (v.data.w < .5)
                {
                    // Grass (Land/ForestCards): the trees' own slow gust, a lean away from the walker's feet, and
                    // on foot the carpet thins out card by card into the painted ground, so that it has no edge.
                    float2 away = o.foot.xz - _Walker.xz;
                    float apart = distance(o.foot.xz, _WorldSpaceCameraPos.xz) + frac(abs(v.data.y) * 7.13) * _GrassEdge.z;
                    o.w.xz += (float2(.8, .6) * (sin(_Now * .9 + o.foot.x * .21 + o.foot.z * .17) * .07)
                               + normalize(away + 1e-4) * (smoothstep(1.1, .25, length(away)) * .2 * _Walker.w)) * (v.uv.y * v.uv.y);
                    o.w = GrassPlace(o.foot, rest, o.w, v.uv.y);
                    o.w = lerp(o.foot, o.w, _GrassEdge.y > 0. ? smoothstep(_GrassEdge.y, _GrassEdge.x, apart) : 1.);
                    o.cs = TransformWorldToHClip(o.w);
                }
                else o.cs = TransformWorldToHClip(o.w = GrassPlace(o.foot, rest, o.w, v.uv.y * .5));
                // A card is small and many lie over each other: the ground's colour and the air are worked out at its corners.
                if (v.data.w < .5)
                    o.ground = float4(GroundColor(o.foot.xz), lerp(ShadeAt(o.foot.xz).g, smoothstep(8., -6., o.foot.x), _SunPatch));
                if (v.data.w < .5) o.ground.rgb = GrassTurned(o.ground.rgb, o.foot);
#ifndef WILDBRUSH_PHONE
                o.fog = HazeOver(o.w);
                o.fog.rgb += FireInFog(o.w);
#endif
                return o;
            }

            float4 Frag(CardOut i) : SV_Target
            {
                CutHoles(i.foot);
                float4 t = SAMPLE_TEXTURE2D_ARRAY(_Pictures, sampler_Pictures, i.uv, i.data.x);
                float a = Coverage(t.a, .45);
                clip(a - .02);
                float3 ink = t.rgb / max(t.a, .01);
                float3 c;
                if (i.data.w < .5)
                {
                    float2 p = float2(i.w.x, -i.w.z);
                    float3 g = i.ground.rgb * (.82 + .36 * ns(p * float2(2.2, 5.)));
                    // On foot (ForestCards) no tip is nearly white: the carpet stays in the ground's hue.
                    float calm = _GrassEdge.y > 0. ? 1. : 0.;
                    c = g * lerp(1., min(1.75 * ink.r + .55, lerp(4., 1.45, calm)), smoothstep(.05, .9, i.uv.y));
#if defined(WILDBRUSH_PC) && defined(WB_GRASS_MOTION)
                    if (_GrassMotion > .5) c = GrassTone(g, i.foot.xz, i.uv.y);
#endif
                    c = lerp(c, c + float3(.20, .12, .03) * (1. - .6 * calm), smoothstep(.55, .95, ink.r) * smoothstep(.4, 1., i.uv.y) * i.ground.a);
                }
                else
                {
                    c = ink * i.color.rgb * lerp(.45, 1.05, smoothstep(0., .6, i.uv.y));
                }
                // Slots: 4 of grass, 3 of bushes, 2 of ferns, then flowers (Textures.Slot).
                if (SeasonAny())
                {
                    float kind = i.data.w < .5 ? 0. : i.data.x > 8.5 ? 3. : i.data.x > 6.5 ? 2. : 1.;
                    float4 turned = SeasonPlant(c, a, i.uv, kind, frac(i.data.y * 7.13 + i.data.x * .61), i.foot);
                    c = turned.rgb;
                    a = turned.a;
                    // Bare for winter, a bush's outermost sprigs hung loose beside it: keep what belongs
                    // to the mass, which the picture seen small (a high mip) shows.
                    if (kind > .5 && kind < 1.5)
                    {
                        float mass = SAMPLE_TEXTURE2D_ARRAY_BIAS(_Pictures, sampler_Pictures, i.uv, i.data.x, 4.).a;
                        a *= lerp(1., smoothstep(.22, .45, mass), SeasonAt(i.foot.xz).y);
                    }
                    clip(a - .02);
                }
#ifdef WILDBRUSH_PHONE
                return float4(Lit(Foreground(c, i.w)) * i.fog.a + i.fog.rgb, a);
#else
                float3 near = Foreground(c, i.w);
                // Grass keeps a lit edge in the dark front: its tips warm against the low sun, pale under the moon.
                if (i.data.w < .5)
                    near += (_GrassEdge.y > 0. ? .35 : 1.) * c * smoothstep(.45, 1., i.uv.y) * (_LookRim.rgb * (2. * smoothstep(.3, -.6, AirX(normalize(i.w - _WorldSpaceCameraPos)))) + _LookMoon.rgb);
                return float4(Lit(near) * i.fog.a + i.fog.rgb, a);
#endif
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            Cull Off
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Depth
            #include "Card.hlsl"
            #include "GrassMotion.hlsl"
            #include "Holes.hlsl"
            TEXTURE2D_ARRAY(_Pictures);
            SAMPLER(sampler_Pictures);
            float4 _Walker, _GrassEdge;

            CardOut Vert(CardIn v)
            {
                CardOut o = Stand(v, .12, .45, v.data.w < .5 ? .10 : .04, v.data.w < .5 ? 1.3 : .9);
                // Grass sinks into the winter's snow.
                if (v.data.w < .5 && SeasonAny())
                {
                    o.w.y = lerp(o.w.y, o.foot.y, SeasonAt(o.foot.xz).y * .6);
                    o.cs = TransformWorldToHClip(o.w);
                }
                float3 rest = o.w;
                if (v.data.w < .5)
                {
                    // Grass (Land/ForestCards): the trees' own slow gust, a lean away from the walker's feet, and
                    // on foot the carpet thins out card by card into the painted ground, so that it has no edge.
                    float2 away = o.foot.xz - _Walker.xz;
                    float apart = distance(o.foot.xz, _WorldSpaceCameraPos.xz) + frac(abs(v.data.y) * 7.13) * _GrassEdge.z;
                    o.w.xz += (float2(.8, .6) * (sin(_Now * .9 + o.foot.x * .21 + o.foot.z * .17) * .07)
                               + normalize(away + 1e-4) * (smoothstep(1.1, .25, length(away)) * .2 * _Walker.w)) * (v.uv.y * v.uv.y);
                    o.w = GrassPlace(o.foot, rest, o.w, v.uv.y);
                    o.w = lerp(o.foot, o.w, _GrassEdge.y > 0. ? smoothstep(_GrassEdge.y, _GrassEdge.x, apart) : 1.);
                    o.cs = TransformWorldToHClip(o.w);
                }
                else o.cs = TransformWorldToHClip(o.w = GrassPlace(o.foot, rest, o.w, v.uv.y * .5));
                // A card is small and many lie over each other: the ground's colour and the air are worked out at its corners.
                if (v.data.w < .5)
                    o.ground = float4(GroundColor(o.foot.xz), lerp(ShadeAt(o.foot.xz).g, smoothstep(8., -6., o.foot.x), _SunPatch));
#ifndef WILDBRUSH_PHONE
                o.fog = HazeOver(o.w);
                o.fog.rgb += FireInFog(o.w);
#endif
                return o;
            }

            float4 Depth(CardOut i) : SV_Target
            {
                CutHoles(i.foot);
                clip(SAMPLE_TEXTURE2D_ARRAY(_Pictures, sampler_Pictures, i.uv, i.data.x).a - .45);
                return 0;
            }
            ENDHLSL
        }
    }
}
