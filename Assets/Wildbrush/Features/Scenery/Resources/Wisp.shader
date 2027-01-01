// Mist puffs, specks, lamp glows and shafts of light: soft, see-through, drifting slowly.
Shader "Wildbrush/Wisp"
{
    Properties
    {
        _Picture ("Picture", 2D) = "white" {}
        _Drift ("Drift in metres", Float) = 0
        _Upright ("Keep flat to the sketch view", Float) = 0
        _Air ("Takes the colour of the air behind it", Float) = 0
        _Lit ("Lit by the hour", Float) = 0
        _Daytime ("Gone at night", Float) = 0
        [HideInInspector] _Dst ("Blend", Float) = 10
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha [_Dst]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ WILDBRUSH_PHONE WILDBRUSH_PC
            #include "Air.hlsl"

            TEXTURE2D(_Picture);
            SAMPLER(sampler_Picture);
            float _Drift, _Upright, _Air, _Lit, _Daytime;
            // A sunbeam (DreamyBeams): the card leans along _Lean and turns about it to face the eye.
            float _Slant;
            float4 _Lean, _Tint;

            struct A { float4 centre : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float2 offset : TEXCOORD1; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            V Vert(A a)
            {
                V o;
                float3 w = TransformObjectToWorld(a.centre.xyz);
                float seed = w.x * 1.7 + w.z * 2.3 + w.y * 3.1;
                w.x += sin(_Now * .11 + seed) * _Drift;
                w.y += sin(_Now * .17 + seed * 1.3) * _Drift * .25;
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                if (_Upright > .5)
                {
                    float3 to = _WorldSpaceCameraPos - w;
                    float2 flat = normalize(to.xz + float2(1e-5, -1e-5));
                    right = float3(-flat.y, 0, flat.x);
                    up = float3(0, 1, 0);
                }
                float away = 0.;
                if (_Slant > .5)
                {
                    away = length(w.xz - _WorldSpaceCameraPos.xz);
                    // The beam's foot is at the walker's feet, its head up in the crowns.
                    w.y = _WorldSpaceCameraPos.y + 3.4;
                    up = _Lean.xyz;
                    right = normalize(cross(up, _WorldSpaceCameraPos - w) + float3(1e-4, 0, 0));
                }
                w += right * a.offset.x + up * a.offset.y;
                o.cs = TransformWorldToHClip(w);
                o.uv = a.uv;
                o.color = a.color;
                if (_Air > .5) o.color.rgb = lerp(Air(normalize(float3(w.x - _WorldSpaceCameraPos.x, 0, w.z - _WorldSpaceCameraPos.z) + float3(0, .06, 0))), float3(1, 1, 1), .1);
                if (_Lit > .5) o.color.rgb = Lit(o.color.rgb);
                if (_Daytime > .5) o.color.a *= 1. - _Night;
                // Shafts of light are thinner over the sea, where they washed the sky out.
                if (_Upright > .5 && _HasSea > .5) o.color.a *= .35;
                if (_Air > .5) o.color.a = min(o.color.a * _Haze, 1.);
                if (_Upright > .5) o.color.a *= .8 + .2 * sin(_Now * .23 + seed);
                if (_Slant > .5)
                {
                    // Gone close by, and gone before the grid lets one go, so none ever pops.
                    o.color.rgb = _Tint.rgb;
                    o.color.a *= _Tint.a * smoothstep(3., 9., away) * smoothstep(17., 11., away) * (.85 + .15 * sin(_Now * .19 + seed));
                }
                // Do not let a puff fill the whole picture when walked into.
                o.color.a *= smoothstep(1., 6., length(w - _WorldSpaceCameraPos) + (_Drift > .5 ? 0 : 6));
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                return float4(i.color.rgb, i.color.a * SAMPLE_TEXTURE2D(_Picture, sampler_Picture, i.uv).a);
            }
            ENDHLSL
        }
    }
}
