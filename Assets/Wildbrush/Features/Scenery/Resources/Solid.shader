// Cabin wood (_Stone = 0) and mossy boulders (_Stone = 1), lit as in the sketch.
Shader "Wildbrush/Solid"
{
    Properties { _Wood ("Wood", 2D) = "white" {} _Stone ("Stone", Float) = 0 _Door ("Door", Float) = 0 _House ("Part of a cabin's shell", Float) = 0 _Near ("Takes the near shade", Float) = 0 }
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
            #include "Rock.hlsl"

            TEXTURE2D(_Wood);
            SAMPLER(sampler_Wood);
            float _Stone, _Door, _House, _Near;
            float4 _Lamps[16];
            float _LampCount;

            struct A { float4 p : POSITION; float3 n : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float4 color : COLOR; float3 p : TEXCOORD3; float3 np : TEXCOORD4; };

            V Vert(A a)
            {
                V o;
                o.w = TransformObjectToWorld(a.p.xyz);
                o.cs = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(a.n);
                o.uv = a.uv;
                o.color = a.color;
                o.p = a.p.xyz;
                o.np = a.n;
                return o;
            }

            float4 Frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                // Seen from inside a cabin, its outer timbers must not show between the room's own.
                if (_House > .5)
                {
                    float3 eye = TransformWorldToObject(_WorldSpaceCameraPos);
                    bool indoors = abs(eye.x) < 2.95 && abs(eye.z) < 2.1 && eye.y < 2.72 + 3.05 * (1. - abs(eye.x) / 3.75) && eye.y > -.5;
                    bool within = abs(i.p.x) < 2.93 && abs(i.p.z) < 2.24 && i.p.y < 2.72 + 3.05 * (1. - abs(i.p.x) / 3.75);
                    clip(indoors && within ? -1 : 1);
                }
                float3 n = normalize(i.n);
                if (dot(n, _WorldSpaceCameraPos - i.w) < 0 && _Stone < .5) n = -n;
                float2 p = float2(i.w.x, -i.w.z);
                float3 sun = _LightDir.xyz;
                float3 c, L;
                if (_Stone > .5)
                {
                    float g = fb(p * 1.7 + i.w.y * 2.3), h = fb(float2(p.x * 2. + p.y, i.w.y * 6.));
                    c = i.color.rgb * (.70 + .5 * h);
                    c = lerp(c, float3(.16, .30, .27), smoothstep(.35, .8, n.y + g * .7 - .35) * .75);
                    c = RockStone(c, i.w, n);
                    float sn = smoothstep(.0, .6, dot(n, sun));
                    L = lerp(float3(.20, .24, .44), float3(.62, .74, .90), n.y * .5 + .5) + float3(1., .62, .40) * sn * .8;
                }
                else
                {
                    float3 t = SAMPLE_TEXTURE2D(_Wood, sampler_Wood, i.uv).rgb;
                    c = i.color.rgb * (t * 1.75);
                    float sn = smoothstep(-.05, .55, dot(n, sun));
                    L = lerp(float3(.20, .24, .42), float3(.52, .62, .80), n.y * .5 + .5) + float3(1., .62, .38) * sn * .95;
                    c *= .84 + .32 * fb(float2(i.w.x, i.w.y) * 3. + p.y * 2.);
                }
                float3 lamp = 0;
                // The inner face of the door is lit by the room.
                if (_Door > .5 && i.np.z > .5) L = float3(.62, .39, .28);
                for (int k = 0; k < (int)_LampCount; k++)
                {
                    float3 l = _Lamps[k].xyz - i.w;
                    float d = length(l);
                    lamp += float3(1., .55, .22) * (.35 + .65 * max(dot(n, l / d), 0.)) * 1.15 / (1. + d * d * .9);
                }
                // Snow on roofs, decks, rails and boulders; a cabin's floors and porch stay swept.
                float3 done = c * L;
                // Over the light: snow has its own.
                if (_Door < .5 && (_House < .5 || i.p.y > 2.45))
                {
                    // Seen from the ground a cabin's roof is all edge: the snow lying on it shows along both
                    // gable ends, above the line of the roof (CabinModel's, from the eaves to the ridge).
                    float lip = _House > .5 && abs(i.p.z) > 2.9 && abs(i.p.z) < 3.25 && abs(i.p.x) < 4.
                        && i.p.y > 5.79 - abs(i.p.x) * .813 + (ns(i.p.xz * 7.) - .5) * .09 ? 1. : 0.;
                    done = SeasonSnow(done, i.w, n, max(n.y, lip));
                }
                if (_Near > .5) done = Foreground(done, i.w);
                else done = Sunned(done, i.w);
                return float4(Hazed(NoBurn(Lit(done), c * lamp * (1. + .5 * _Lamplight)), i.w), 1);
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
            #include "Rock.hlsl"

            TEXTURE2D(_Wood);
            SAMPLER(sampler_Wood);
            float _Stone, _Door, _House, _Near;
            float4 _Lamps[16];
            float _LampCount;

            struct A { float4 p : POSITION; float3 n : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float4 color : COLOR; float3 p : TEXCOORD3; float3 np : TEXCOORD4; };

            V Vert(A a)
            {
                V o;
                o.w = TransformObjectToWorld(a.p.xyz);
                o.cs = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(a.n);
                o.uv = a.uv;
                o.color = a.color;
                o.p = a.p.xyz;
                o.np = a.n;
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
            #include "Rock.hlsl"

            TEXTURE2D(_Wood);
            SAMPLER(sampler_Wood);
            float _Stone, _Door, _House, _Near;
            float4 _Lamps[16];
            float _LampCount;

            struct A { float4 p : POSITION; float3 n : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float4 color : COLOR; float3 p : TEXCOORD3; float3 np : TEXCOORD4; };

            V Vert(A a)
            {
                V o;
                o.w = TransformObjectToWorld(a.p.xyz);
                o.cs = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(a.n);
                o.uv = a.uv;
                o.color = a.color;
                o.p = a.p.xyz;
                o.np = a.n;
                return o;
            }

            float4 Depth(V i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
