// Painted flames: tongues of noise rising in a soft shape. They glow over what is dark and cover what is bright,
// so a fire also shows by day before pale stones.
Shader "Wildbrush/Flame"
{
    Properties { _Flare ("Fresh log", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+50" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ WILDBRUSH_PHONE WILDBRUSH_PC
            #include "Air.hlsl"

            float _Flare;

            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float seed : TEXCOORD1; };

            V Vert(float4 p : POSITION, float2 uv : TEXCOORD0, float2 card : TEXCOORD1)
            {
                V o;
                p.y += uv.y * uv.y * _Flare * .2;
                o.cs = TransformObjectToHClip(p.xyz);
                o.uv = uv;
                o.seed = card.x;
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                float x = i.uv.x * 2. - 1., y = i.uv.y;
                float up = _Now * 1.9;
                float wave = fb(float2(i.uv.x * 3.2 + i.seed, y * 2.6 - up)) - .5;
                x += wave * (.25 + y * .7);
                float tongue = fb(float2(i.uv.x * 5.5 + i.seed * 3., y * 3. - up * 1.35));
                float shape = smoothstep(1., .25, abs(x) + y * y * .8) * smoothstep(0., .14, y);
                float a = smoothstep(.12, .55, shape * (tongue + .65 - y * .85));
                float3 c = lerp(float3(.95, .20, .03), float3(1., .58, .10), smoothstep(.2, .75, a));
                c = lerp(c, float3(1., .9, .55), smoothstep(.7, 1., a) * (1. - y));
                return float4(c * a * .85, a * .7);
            }
            ENDHLSL
        }
    }
}
