// The soft lights of a cave, which the dark does not swallow: halos round glowing things, their light lying
// on still water, and the rings of falling drops. Light is added, never taken; nothing is written to depth.
Shader "Wildbrush/CaveGlow"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // offset: xy = the corner in metres; z = 0 faces the eye, 1 lies flat; w = 0 a halo, 1 a ring,
            // 2 the day falling in at the mouth: a halo that goes out with the day (_CaveDay, Caves.cs).
            float _CaveDay;
            struct A { float4 centre : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float4 offset : TEXCOORD1; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; float ring : TEXCOORD1; };

            V Vert(A a)
            {
                V o;
                float3 w = TransformObjectToWorld(a.centre.xyz);
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                if (a.offset.z > .5)
                {
                    right = float3(1, 0, 0);
                    up = float3(0, 0, 1);
                }
                // Each breathes slowly, in its own time.
                float seed = w.x * 1.7 + w.z * 2.3 + w.y * 3.1;
                o.color = a.color;
                if (a.offset.w < .5) o.color.a *= .86 + .14 * sin(_Time.y * .7 + seed);
                o.cs = TransformWorldToHClip(w + right * a.offset.x + up * a.offset.y);
                o.uv = a.uv * 2. - 1.;
                o.ring = a.offset.w;
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                float r = length(i.uv);
                float halo = saturate(1. - r);
                halo *= halo;
                float ring = smoothstep(.16, 0., abs(r - .78)) * step(r, 1.);
                float day = step(1.5, i.ring);
                return float4(i.color.rgb, i.color.a * lerp(lerp(halo, ring, step(.5, i.ring)), halo * _CaveDay, day));
            }
            ENDHLSL
        }
    }
}
