// Reference/sketch/post.py as full-screen passes: a painterly (Kuwahara) filter, bloom, a soft
// glaze, the grade, a warm vignette, a dark blue foreground and grain.
Shader "Hidden/Wildbrush/Painted"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always
        ZWrite Off
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        float4 _Texel; // xy = step of one painted pixel in uv

        // 0 as ever; towards 1 the dark edges and the dark front of the picture lift (Scenery/PaintedFilter.cs).
        float _PaintOpen;

        float3 Tap(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb; }
        ENDHLSL

        Pass // 0: Kuwahara, radius 2, second half: of the four squares round a pixel the calmest wins
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Varyings i) : SV_Target
            {
                float3 sum = 0;
                float total = 0;
                for (int y = -1; y <= 1; y += 2)
                for (int x = -1; x <= 1; x += 2)
                {
                    float4 square = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, i.texcoord + float2(x, y) * _Texel.xy, 0);
                    float w = 1. / (1e-5 + square.a);
                    w = w * w * 1e-6;
                    sum += square.rgb * w;
                    total += w;
                }
                return float4(sum / total, 1);
            }
            ENDHLSL
        }

        Pass // 1: the photograph and the painting mixed
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D(_Painted);
            TEXTURE2D(_CameraDepthTexture);
            float _PaintNear;
            float4 Frag(Varyings i) : SV_Target
            {
                float3 p = SAMPLE_TEXTURE2D(_Painted, sampler_LinearClamp, i.texcoord).rgb;
                float paint = .58;
                if (_PaintNear > 0.)
                {
                    float depth = SAMPLE_TEXTURE2D_LOD(_CameraDepthTexture, sampler_PointClamp, i.texcoord, 0).r;
                    paint *= 1. - _PaintNear * smoothstep(14., 4., LinearEyeDepth(depth, _ZBufferParams));
                }
                return float4(lerp(Tap(i.texcoord), p, paint), 1);
            }
            ENDHLSL
        }

        Pass // 2: shrink to a quarter
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float _Cut;
            float4 Frag(Varyings i) : SV_Target
            {
                float3 c = 0;
                for (int y = -1; y <= 1; y += 2)
                for (int x = -1; x <= 1; x += 2)
                    c += max(Tap(i.texcoord + float2(x, y) * _Texel.xy) - _Cut, 0);
                return float4(c * .25, 1);
            }
            ENDHLSL
        }

        Pass // 3: blur one way
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 _Along;
            float4 Frag(Varyings i) : SV_Target
            {
                float3 c = 0;
                float total = 0;
                for (int k = -8; k <= 8; k++)
                {
                    float w = exp(-k * k / 32.);
                    c += Tap(i.texcoord + _Along.xy * k) * w;
                    total += w;
                }
                return float4(c / total, 1);
            }
            ENDHLSL
        }

        Pass // 4: bloom, glaze, grade, vignette, foreground, grain
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D(_Bloom);
            TEXTURE2D(_Glaze);
            float4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float3 im = Tap(uv);
                im += SAMPLE_TEXTURE2D(_Bloom, sampler_LinearClamp, uv).rgb * .42;
                im += (SAMPLE_TEXTURE2D(_Glaze, sampler_LinearClamp, uv).rgb - im) * .10;
                float l = dot(im, 1. / 3.);
                im = saturate(l + (im - l) * 1.12);
                im = im * im * (3 - 2 * im) * .35 + im * .65;
                float x = uv.x, y = 1 - uv.y; // y from the top, as in the sketch
                float d = length(float2((x - .5) * 1.0, (y - .42) * 1.05));
                float g = saturate((d - .28) / .44);
                g = g * g * (3 - 2 * g) * .62 * (1. - _PaintOpen);
                im = im * (1 - g) + im * float3(.20, .22, .46) * g + float3(.030, .022, .085) * g;
                float f = pow(saturate((y - .66) / .34), 1.5) * .55 * (1. - _PaintOpen);
                im = im * (1 - f) + (im * float3(.36, .34, .55) + float3(.020, .012, .050)) * f;
                float2 px = floor(uv * _ScreenParams.xy);
                float n = frac(sin(dot(px, float2(12.9898, 78.233))) * 43758.5453) - .5;
                return float4(im + n * .016, 1);
            }
            ENDHLSL
        }

        Pass // 5: the phone's whole filter in one read: the grade, vignette, foreground and grain of pass 4
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float3 im = Tap(uv);
                float l = dot(im, 1. / 3.);
                im = saturate(l + (im - l) * 1.12);
                im = im * im * (3 - 2 * im) * .35 + im * .65;
                float x = uv.x, y = 1 - uv.y;
                float d = length(float2(x - .5, (y - .42) * 1.05));
                float g = saturate((d - .28) / .44);
                g = g * g * (3 - 2 * g) * .62 * (1. - _PaintOpen);
                im = im * (1 - g) + im * float3(.20, .22, .46) * g + float3(.030, .022, .085) * g;
                float f = saturate((y - .66) / .34);
                f = f * sqrt(f) * .55 * (1. - _PaintOpen);
                im = im * (1 - f) + (im * float3(.36, .34, .55) + float3(.020, .012, .050)) * f;
                return float4(im, 1);
            }
            ENDHLSL
        }

        Pass // 6: Kuwahara, first half: the mean colour of the 3 by 3 pixels round this one, and how much they differ
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Varyings i) : SV_Target
            {
                float3 m = 0, q = 0;
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    float3 c = Tap(i.texcoord + float2(x, y) * _Texel.xy);
                    m += c;
                    q += c * c;
                }
                m /= 9;
                float3 v = max(q / 9 - m * m, 0);
                return float4(m, v.r + v.g + v.b);
            }
            ENDHLSL
        }
    }
}
