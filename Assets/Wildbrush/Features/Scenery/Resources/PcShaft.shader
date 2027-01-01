// The faint beams in the cabin's windows with the PC look, with a few specks of dust in them. Each quad starts on
// a window (position in the cabin's measures, uv.x = which window) and runs in along the light (uv.y 0 to 1).
Shader "Wildbrush/PcShaft"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            Blend One One
            ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #define WILDBRUSH_PC
            #include "Air.hlsl"
            #include "PcRoom.hlsl"

            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float2 side : TEXCOORD1; };
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 uv : TEXCOORD1; };

            V Vert(A a)
            {
                V o;
                int k = (int)(a.uv.x + .5);
                float4 way = WindowWay(k, CabinLocal(_CabinAt.xyz + _PcToLight.xyz));
                float reach = min(3.6, (a.p.y - .6) / max(way.y, .15));
                float3 p = a.p.xyz - way.xyz * reach * a.uv.y;
                o.w = CabinWorld(p);
                o.cs = TransformWorldToHClip(o.w);
                o.uv = float3(a.uv.y, a.side.x, way.w);
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                // Only for one who is inside.
                float inside = _RoomCount > .5 ? RoomAt(_WorldSpaceCameraPos).x : 0.;
                float soft = smoothstep(0., .08, i.uv.x) * (1. - smoothstep(.45, 1., i.uv.x)) * sin(saturate(i.uv.y) * 3.14159);
                float near = smoothstep(.2, 1.2, distance(i.w, _WorldSpaceCameraPos));
                float3 day = lerp(float3(.115, .090, .052), float3(.130, .064, .028), _CabinSky.x);
                float3 colour = lerp(day, float3(.004, .010, .030), _Night);
                float3 c = colour * soft * (.75 + .5 * ns(i.w.xz * 3. + i.w.y * 2. + _Now * .05));
                // Specks: one now and then in cells of 9 cm, sinking slowly.
                float3 cell = (i.w + float3(sin(_Now * .11), -_Now * .05, cos(_Now * .09)) * .35) / .09;
                float h = frac(sin(dot(floor(cell), float3(12.9898, 78.233, 37.719))) * 43758.5453);
                float speck = step(.982, h) * smoothstep(.32, .1, length(frac(cell) - .5));
                c += colour * speck * soft * 7.;
                return float4(c * i.uv.z * near * inside * _CabinSky.y, 0);
            }
            ENDHLSL
        }
    }
}
