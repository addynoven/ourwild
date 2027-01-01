// Soft shade on the ground under a tree or a cabin, seen from above so things stand on the land.
Shader "Wildbrush/Shade"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor Zero
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ WILDBRUSH_PHONE WILDBRUSH_PC
            #include "Air.hlsl"

            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float2 uv : TEXCOORD1; };

            V Vert(float4 p : POSITION, float2 uv : TEXCOORD0)
            {
                V o;
                o.w = TransformObjectToWorld(p.xyz);
                o.cs = TransformWorldToHClip(o.w);
                o.uv = uv;
                if (Above() < .02) o.cs = float4(0, 0, 0, 0);
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                float s = smoothstep(1., .15, length(i.uv * 2. - 1.)) * .62 * Above();
                // Shade fades with the haze, or it would darken the mist far off.
                s *= exp(-max(distance(i.w, _WorldSpaceCameraPos) - _FogStart, 0.) * _FogDensity);
                return float4(lerp(float3(1, 1, 1), float3(.38, .45, .70), s), 1);
            }
            ENDHLSL
        }
    }
}
