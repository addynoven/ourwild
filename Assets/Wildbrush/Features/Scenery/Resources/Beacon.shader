// The lighthouse's lamp (solid, _Dst 0) and its beam (added light, _Dst 1). _Beacon is 0 by day.
Shader "Wildbrush/Beacon"
{
    Properties
    {
        [HideInInspector] _Src ("Source blend", Float) = 1
        [HideInInspector] _Dst ("Destination blend", Float) = 0
        [HideInInspector] _Write ("Depth write", Float) = 1
        _Beam ("A beam", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite [_Write]
            Blend [_Src] [_Dst]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ WILDBRUSH_PHONE WILDBRUSH_PC
            #include "Air.hlsl"

            float _Beam;
            float _Beacon;

            struct A { float4 p : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; };

            V Vert(A a)
            {
                V o;
                o.w = TransformObjectToWorld(a.p.xyz);
                o.cs = TransformWorldToHClip(o.w);
                o.color = a.color;
                o.uv = a.uv;
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                if (_Beam < .5)
                {
                    float3 glass = Fogged(float3(.62, .70, .74), i.w);
                    return float4(lerp(glass * (.4 + .6 * i.color.rgb), i.color.rgb, _Beacon), 1);
                }
                // uv.x runs out along the beam, uv.y across it: soft at both sides, fading with distance.
                float across = 1. - abs(i.uv.y * 2. - 1.);
                float along = pow(saturate(1. - i.uv.x), 1.6);
                // Where the eye looks down the beam it must not turn into a white wall.
                float near = smoothstep(3., 16., distance(i.w, _WorldSpaceCameraPos));
                return float4(i.color.rgb, _Beacon * along * across * across * near * i.color.a);
            }
            ENDHLSL
        }
    }
}
