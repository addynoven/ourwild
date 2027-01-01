// A footprint laid on the land: sole and heel, shaded on the near wall, lit on the far one, filling in.
// The idea after GroundsJS (Apache-2.0), https://github.com/maxliebscher/GroundsJS
Shader "Wildbrush/SeasonPrints"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Offset -2, -2
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ WILDBRUSH_PHONE WILDBRUSH_PC
            #include "Air.hlsl"
            #include "Holes.hlsl"

            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float2 uv : TEXCOORD1; float3 age : TEXCOORD2; float2 sun : TEXCOORD3; };

            V Vert(float4 p : POSITION, float2 uv : TEXCOORD0, float3 age : TEXCOORD1)
            {
                V o;
                o.w = TransformObjectToWorld(p.xyz);
                o.cs = TransformWorldToHClip(o.w);
                o.uv = uv;
                o.age = age;
                o.sun = _LightDir.xz;
                return o;
            }

            // Below zero inside the print.
            float Foot(float2 uv, float grow)
            {
                float sole = length((uv - float2(0, .28)) / float2(.78, .62)) - grow;
                float heel = length((uv - float2(0, -.55)) / float2(.56, .38)) - grow;
                return min(sole, heel);
            }

            float4 Frag(V i) : SV_Target
            {
                CutHoles(i.w);
                float old_ = saturate((_Now - i.age.x) / i.age.y);
                float wet = i.age.z;
                // Filling in: the hollow narrows and pales.
                float grow = lerp(1., .7, old_);
                float ragged = (ns(i.w.xz * 23.) - .5) * .22;
                float d = Foot(i.uv, grow) + ragged;
                float inside = smoothstep(.22, -.26, d);
                float fade = 1. - smoothstep(.45, 1., old_);
                // Snow under summer's sun has melted with its season.
                if (wet < .5) fade *= SeasonAt(i.w.xz).y;
                // Pushed-up snow just outside, on the side away from the sun.
                float rim = smoothstep(.34, .10, d) * (1. - inside) * (1. - wet);
                float3 hollow = lerp(float3(.33, .39, .55), float3(.36, .27, .29), wet);
                // The wall the sun reaches is paler.
                float lit = saturate(.5 - dot(i.uv, normalize(i.sun + 1e-4)) * .5);
                hollow = lerp(hollow, lerp(float3(.62, .68, .80), float3(.55, .43, .40), wet), lit * .55);
                float3 c = lerp(float3(1., .96, .92), hollow, inside / max(inside + rim, 1e-4));
                float a = max(inside * lerp(.78, .62, wet), rim * .40) * fade;
                clip(a - .01);
                return float4(Fogged(Foreground(c, i.w), i.w), a);
            }
            ENDHLSL
        }
    }
}
