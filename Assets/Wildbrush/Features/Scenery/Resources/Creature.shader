// Fur and feathers: the same low sun, blue shade and haze as the rest of the forest, with a warm rim.
Shader "Wildbrush/Creature"
{
    Properties { _Pictures ("Pictures", 2DArray) = "" {} }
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

            TEXTURE2D_ARRAY(_Pictures);
            SAMPLER(sampler_Pictures);

            struct A { float4 p : POSITION; float3 n : NORMAL; float4 color : COLOR; float3 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float3 uv : TEXCOORD2; float4 color : COLOR; float3 p : TEXCOORD3; };

            V Vert(A a)
            {
                V o;
                o.w = TransformObjectToWorld(a.p.xyz);
                o.p = a.p.xyz;
                o.cs = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(a.n);
                o.uv = a.uv;
                o.color = a.color;
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                float3 n = normalize(i.n), view = normalize(_WorldSpaceCameraPos - i.w);
                if (dot(n, view) < 0) n = -n;
                float3 t = SAMPLE_TEXTURE2D_ARRAY(_Pictures, sampler_Pictures, i.uv.xy, (int)(i.uv.z + .5)).rgb;
                float3 c = i.color.rgb * t * 1.6 * (.85 + .3 * fb(i.p.xz * 17. + i.p.y * 13.));
                float3 sun = _LightDir.xyz;
                float3 L = lerp(float3(.30, .32, .48), float3(.62, .66, .80), n.y * .5 + .5)
                           + float3(1., .66, .44) * smoothstep(-.1, .7, dot(n, sun)) * .75;
                L += float3(1., .62, .40) * pow(1. - saturate(dot(n, view)), 3.) * .45 * saturate(n.y * .5 + .6);
                return float4(Fogged(Foreground(c * L, i.w), i.w), 1);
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

            TEXTURE2D_ARRAY(_Pictures);
            SAMPLER(sampler_Pictures);

            struct A { float4 p : POSITION; float3 n : NORMAL; float4 color : COLOR; float3 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float3 uv : TEXCOORD2; float4 color : COLOR; float3 p : TEXCOORD3; };

            V Vert(A a)
            {
                V o;
                o.w = TransformObjectToWorld(a.p.xyz);
                o.p = a.p.xyz;
                o.cs = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(a.n);
                o.uv = a.uv;
                o.color = a.color;
                return o;
            }

            V Cast(A a) { V o = Vert(a); o.cs = PcCast(o.w, normalize(o.n)); return o; }
            float4 Depth(V i) : SV_Target { return 0; }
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

            TEXTURE2D_ARRAY(_Pictures);
            SAMPLER(sampler_Pictures);

            struct A { float4 p : POSITION; float3 n : NORMAL; float4 color : COLOR; float3 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float3 uv : TEXCOORD2; float4 color : COLOR; float3 p : TEXCOORD3; };

            V Vert(A a)
            {
                V o;
                o.w = TransformObjectToWorld(a.p.xyz);
                o.p = a.p.xyz;
                o.cs = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(a.n);
                o.uv = a.uv;
                o.color = a.color;
                return o;
            }

            float4 Depth(V i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
