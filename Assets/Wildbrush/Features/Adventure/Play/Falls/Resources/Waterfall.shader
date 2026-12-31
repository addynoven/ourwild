// A falling sheet of water and the mist at its foot, in one mesh. The sheet's streaks scroll down it, as the
// river's glints run along it. color.a tells the two apart: 0 the sheet, 1 a puff of mist that faces the eye.
Shader "Wildbrush/Waterfall"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ WILDBRUSH_PHONE
            #include "../../../../Scenery/Resources/Air.hlsl"
            #include "../../../../Scenery/Resources/Cave.hlsl"

            struct A { float4 p : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V
            {
                float4 cs : SV_POSITION; float3 w : TEXCOORD0; float2 uv : TEXCOORD1; float2 kind : TEXCOORD2;
                Haze haze;
            };

            V Vert(A a)
            {
                V o = (V)0;
                float3 w = TransformObjectToWorld(a.p.xyz);
                float life = 0.;
                if (a.color.a > .5)
                {
                    // A puff rises, grows and is gone; color.g sets it off from the others, color.b its size.
                    life = frac(_Time.y * .16 + a.color.g);
                    float size = a.color.b * 8. * (.55 + .75 * life);
                    w.y += life * 3.2;
                    w += (UNITY_MATRIX_V[0].xyz * a.uv.x + UNITY_MATRIX_V[1].xyz * a.uv.y) * size;
                }
                o.w = w;
                o.cs = TransformWorldToHClip(w);
                o.uv = a.uv;
                o.kind = float2(a.color.a, life);
                o.haze = HazeAt(w);
                return o;
            }

            float Speck(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float Soft(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3. - 2. * f);
                return lerp(lerp(Speck(i), Speck(i + float2(1, 0)), f.x),
                            lerp(Speck(i + float2(0, 1)), Speck(i + float2(1, 1)), f.x), f.y);
            }

            float4 Frag(V i) : SV_Target
            {
                float3 c;
                float alpha;
                if (i.kind.x > .5)
                {
                    c = float3(.90, .94, .97);
                    alpha = saturate(1. - length(i.uv)) * sin(saturate(i.kind.y) * 3.14159) * .5;
                }
                else
                {
                    // uv.x across, uv.y metres run down from the lip.
                    float t = _Time.y;
                    float streak = Soft(float2(i.uv.x * 11., i.uv.y * .55 - t * 3.6)) * .62
                                 + Soft(float2(i.uv.x * 27., i.uv.y * 1.3 - t * 7.3)) * .38;
                    float white = smoothstep(.38, .78, streak);
                    c = lerp(float3(.47, .66, .74), float3(.95, .97, .99), white);
                    float side = smoothstep(0., .22, i.uv.x) * smoothstep(1., .78, i.uv.x);
                    alpha = side * (.58 + .38 * white) * smoothstep(0., 1.6, i.uv.y);
                }
                c *= 1. - .68 * _Night;
                return float4(FoggedBy(c, i.w, i.haze), alpha);
            }
            ENDHLSL
        }
    }
}
