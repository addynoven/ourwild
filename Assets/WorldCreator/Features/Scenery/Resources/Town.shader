// Everything solid: painted vertex colours, a warm low sun with soft shadows, cool shade, coloured
// haze, and pieces that grow in with a small overshoot.
Shader "WorldCreator/Town"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Atmosphere.hlsl"

        float _TownTime;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 color : COLOR;
            float4 grow : TEXCOORD0; // xyz = pivot, w = birth time
        };

        float3 Grown(Attributes v)
        {
            float t = saturate((_TownTime - v.grow.w) / 0.45);
            float u = t - 1.0;
            float s = 1.0 + 2.9 * u * u * u + 1.9 * u * u; // ease out, a little past 1
            return v.grow.xyz + (v.positionOS.xyz - v.grow.xyz) * s;
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 color : COLOR;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(Grown(v));
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 p = i.positionWS;
                if (i.color.a > 0.5) // lit windows and lamps glow (bloom picks them up)
                    return float4(ApplyHaze(i.color.rgb * 2.1, p), 1);

                // Brush strokes: broad, stretched patches that shift value and warmth.
                float2 uv = abs(n.y) > 0.6 ? p.xz : float2(p.x + p.z, p.y);
                float broad = Fbm2(uv * float2(0.9, 2.2)) - 0.47;
                float fine = Noise2(uv * float2(5.0, 16.0)) - 0.5;
                float3 albedo = i.color.rgb * (1.0 + broad * 0.34 + fine * 0.08);
                albedo *= 1.0 + broad * float3(0.12, 0.0, -0.14);

                Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                float ndl = dot(n, sun.direction);
                float ramp = smoothstep(-0.02, 0.2, ndl) * 0.72 + saturate(ndl) * 0.28;
                float lit = ramp * sun.shadowAttenuation;

                float3 shade = lerp(_ShadeGround.rgb, _ShadeSky.rgb, n.y * 0.5 + 0.5);
                float3 color = albedo * (shade + _SunColor.rgb * lit);

                float3 view = normalize(_WorldSpaceCameraPos - p);
                float rim = pow(1.0 - saturate(dot(view, n)), 3.0) * saturate(dot(-view, sun.direction) + 0.4);
                color += _SunColor.rgb * rim * 0.22 * sun.shadowAttenuation;

                return float4(ApplyHaze(color, p), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float3 _LightDirection;

            float4 Vert(Attributes v) : SV_POSITION
            {
                float3 ws = TransformObjectToWorld(Grown(v));
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, n, _LightDirection));
                return ApplyShadowClamping(cs);
            }

            float4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(Attributes v) : SV_POSITION { return TransformObjectToHClip(Grown(v)); }
            float4 Frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }
}
