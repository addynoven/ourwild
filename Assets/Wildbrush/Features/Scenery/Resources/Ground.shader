Shader "Wildbrush/Ground"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ WILDBRUSH_PHONE WILDBRUSH_PC
            #include "Air.hlsl"
            #include "Sea/Caustics.hlsl"
            #include "Sea/Swash.hlsl"
            #include "Rock.hlsl"
            #include "Holes.hlsl"
            #include "GrassMotion.hlsl"

            struct V
            {
                float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float crest : TEXCOORD2;
#ifdef WILDBRUSH_PHONE
                float3 paint : TEXCOORD3;
                float4 fog : TEXCOORD4;
#endif
            };

            // The painted ground and, seen from above, the light on its hills.
            float3 Land(float3 w, float3 normal, float crest)
            {
                float3 sun = _LightDir.xyz;
                float3 c = GroundPaint(w);
                if (Above() <= 0.) return c;
                // Hills: warm on the sun's side, cool away from it, a light crest.
                float lit = dot(normalize(normal), sun) - sun.y;
                c = lerp(c, c * float3(1.9, 1.4, 1.) + float3(.09, .055, .015), saturate(lit * 2.6));
                c = lerp(c, c * float3(.52, .58, .92), saturate(-lit * 2.4));
                c = lerp(c, c * 1.2 + float3(.06, .07, .08), smoothstep(1.5, 10., w.y) * .6);
                c += float3(.20, .14, .09) * saturate(crest * 1.6) * smoothstep(1., 3., w.y);
                float3 v = normalize(w - _WorldSpaceCameraPos);
                c *= lerp(float3(1, 1, 1), float3(1.45, 1.1, .88), smoothstep(.5, -.9, AirX(v)));
                return RowMist(c, w, .6);
            }

            V Vert(float4 p : POSITION, float3 n : NORMAL, float2 shape : TEXCOORD0)
            {
                V o;
                o.n = n;
                o.crest = shape.x;
                o.w = TransformObjectToWorld(p.xyz);
                // Columns and blocks stand out of steep ground.
                o.cs = TransformWorldToHClip(o.w + RockPush(o.w, n));
#ifdef WILDBRUSH_PHONE
                o.paint = Land(o.w, n, o.crest);
                o.fog = HazeOver(o.w);
#endif
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                CutHoles(i.w);
                // Slopes catch or lose the low sun, so hills read as hills; flat ground is unchanged.
                float3 n = normalize(cross(ddy(i.w), ddx(i.w)));
                if (n.y < 0) n = -n;
                float3 sun = _LightDir.xyz;
                float above = Above();
#ifdef WILDBRUSH_PHONE
                float3 c = i.paint;
                if (above <= 0.)
                {
                    float2 p = float2(i.w.x, -i.w.z);
                    c *= (.82 + .36 * fb(p * float2(2.2, 5.))) * clamp(1. + (dot(n, sun) - sun.y) * .7, .55, 1.4);
                }
#else
                float3 c = above > 0. ? Land(i.w, i.n, i.crest) : Land(i.w, i.n, i.crest) * clamp(1. + (dot(n, sun) - sun.y) * .7, .55, 1.4);
#endif
#ifdef WILDBRUSH_PC
                // The lane walked through the grass shows on the ground between its blades too; not on sand or rock.
                if (above <= 0.) c = lerp(c, GrassTurned(c, i.w), saturate((c.g - c.r) * 12.));
#endif
                // Cliffs: wherever the ground is steep, whatever made it so. Moss and turf hang over the brow.
                float3 smooth = normalize(i.n);
                float steep = smoothstep(.74, .58, smooth.y + (ns(i.w.xz * 1.7) - .5) * .12) * smoothstep(-2.5, -1.2, i.w.y);
                if (steep > 0.)
                {
                    float3 face = RockFace(i.w, smooth);
                    if (above > 0.) face = RowMist(face, i.w, .6);
                    c = lerp(c, face, steep);
                }
                // Winter: snow on the land and on the ledges of the rock.
                // The smooth normal: snow shows every facet of the near ground as a hard edge.
                c = SeasonSnowGround(c, i.w, smooth, smooth.y, ShadeAt(i.w.xz).r, _HasSea > .5 ? -Shore(i.w.xz) : 40.);
                if (_HasSea > .5)
                {
                    float shore = Shore(i.w.xz);
                    c = SwashOver(CausticsOver(c, i.w, shore), i.w, shore);
                }
                c = WetOver(c, i.w, smooth);
                if (MoonHigh() > 0.)
                {
                    float ridge = saturate((dot(smooth, _MoonDisc.xyz) - _MoonDisc.y) * 2.4 + i.crest * 1.2 + smoothstep(1.5, 10., i.w.y) * .5);
                    c += (c * .8 + .03) * float3(.35, .45, .70) * (ridge * MoonHigh());
                }
                c = lerp(Foreground(c, i.w), RockFront(c, distance(_WorldSpaceCameraPos, i.w)), steep);
#ifdef WILDBRUSH_PHONE
                return float4(Lit(c) * i.fog.a + i.fog.rgb, 1);
#else
                return float4(Fogged(c, i.w), 1);
#endif
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            Cull Off
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Cast
            #pragma fragment Depth
            #pragma multi_compile_instancing
            #define WILDBRUSH_PC
            #include "Air.hlsl"
            #include "Sea/Caustics.hlsl"
            #include "Sea/Swash.hlsl"
            #include "Rock.hlsl"
            #include "Holes.hlsl"

            struct V
            {
                float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float crest : TEXCOORD2;
#ifdef WILDBRUSH_PHONE
                float3 paint : TEXCOORD3;
                float4 fog : TEXCOORD4;
#endif
            };

            // The painted ground and, seen from above, the light on its hills.
            float3 Land(float3 w, float3 normal, float crest)
            {
                float3 sun = _LightDir.xyz;
                float3 c = GroundPaint(w);
                if (Above() <= 0.) return c;
                // Hills: warm on the sun's side, cool away from it, a light crest.
                float lit = dot(normalize(normal), sun) - sun.y;
                c = lerp(c, c * float3(1.9, 1.4, 1.) + float3(.09, .055, .015), saturate(lit * 2.6));
                c = lerp(c, c * float3(.52, .58, .92), saturate(-lit * 2.4));
                c = lerp(c, c * 1.2 + float3(.06, .07, .08), smoothstep(1.5, 10., w.y) * .6);
                c += float3(.20, .14, .09) * saturate(crest * 1.6) * smoothstep(1., 3., w.y);
                float3 v = normalize(w - _WorldSpaceCameraPos);
                c *= lerp(float3(1, 1, 1), float3(1.45, 1.1, .88), smoothstep(.5, -.9, AirX(v)));
                return RowMist(c, w, .6);
            }

            V Vert(float4 p : POSITION, float3 n : NORMAL, float2 shape : TEXCOORD0)
            {
                V o;
                o.n = n;
                o.crest = shape.x;
                o.w = TransformObjectToWorld(p.xyz);
                // Columns and blocks stand out of steep ground.
                o.cs = TransformWorldToHClip(o.w + RockPush(o.w, n));
#ifdef WILDBRUSH_PHONE
                o.paint = Land(o.w, n, o.crest);
                o.fog = HazeOver(o.w);
#endif
                return o;
            }

            V Cast(float4 p : POSITION, float3 n : NORMAL, float2 shape : TEXCOORD0) { V o = Vert(p, n, shape); o.cs = PcCast(o.w + RockPush(o.w, n), normalize(o.n)); return o; }
            float4 Depth(V i) : SV_Target { CutHoles(i.w); return 0; }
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
            #pragma multi_compile_instancing
            #include "Air.hlsl"
            #include "Sea/Caustics.hlsl"
            #include "Sea/Swash.hlsl"
            #include "Rock.hlsl"
            #include "Holes.hlsl"

            struct V
            {
                float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float crest : TEXCOORD2;
#ifdef WILDBRUSH_PHONE
                float3 paint : TEXCOORD3;
                float4 fog : TEXCOORD4;
#endif
            };

            // The painted ground and, seen from above, the light on its hills.
            float3 Land(float3 w, float3 normal, float crest)
            {
                float3 sun = _LightDir.xyz;
                float3 c = GroundPaint(w);
                if (Above() <= 0.) return c;
                // Hills: warm on the sun's side, cool away from it, a light crest.
                float lit = dot(normalize(normal), sun) - sun.y;
                c = lerp(c, c * float3(1.9, 1.4, 1.) + float3(.09, .055, .015), saturate(lit * 2.6));
                c = lerp(c, c * float3(.52, .58, .92), saturate(-lit * 2.4));
                c = lerp(c, c * 1.2 + float3(.06, .07, .08), smoothstep(1.5, 10., w.y) * .6);
                c += float3(.20, .14, .09) * saturate(crest * 1.6) * smoothstep(1., 3., w.y);
                float3 v = normalize(w - _WorldSpaceCameraPos);
                c *= lerp(float3(1, 1, 1), float3(1.45, 1.1, .88), smoothstep(.5, -.9, AirX(v)));
                return RowMist(c, w, .6);
            }

            V Vert(float4 p : POSITION, float3 n : NORMAL, float2 shape : TEXCOORD0)
            {
                V o;
                o.n = n;
                o.crest = shape.x;
                o.w = TransformObjectToWorld(p.xyz);
                // Columns and blocks stand out of steep ground.
                o.cs = TransformWorldToHClip(o.w + RockPush(o.w, n));
#ifdef WILDBRUSH_PHONE
                o.paint = Land(o.w, n, o.crest);
                o.fog = HazeOver(o.w);
#endif
                return o;
            }

            float4 Depth(V i) : SV_Target { CutHoles(i.w); return 0; }
            ENDHLSL
        }
    }
}
