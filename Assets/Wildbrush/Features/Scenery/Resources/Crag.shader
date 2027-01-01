// The painted rocks of RockShapes: buttresses, fallen blocks, boulders, sea stacks, hanging grass.
Shader "Wildbrush/Crag"
{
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

            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 paint : TEXCOORD1; float4 facet : TEXCOORD2; float4 own : TEXCOORD3; };
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float4 paint : TEXCOORD3; float4 facet : TEXCOORD4; float4 own : TEXCOORD5; };

            V Vert(A a)
            {
                V o;
                o.w = TransformObjectToWorld(a.p.xyz);
                o.cs = TransformWorldToHClip(o.w);
                o.n = a.n;
                o.uv = a.uv;
                o.paint = a.paint;
                o.facet = a.facet;
                o.own = a.own;
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                float3 n = normalize(i.n), f = normalize(i.facet.xyz);
                // Grass blades are seen from both sides.
                if (i.facet.w > 1.5 && i.facet.w < 2.5 && dot(n, _WorldSpaceCameraPos - i.w) < 0.) n = -n;
                // From close by the outline is chipped: where a stone turns away, small bites are missing.
                float3 view = normalize(_WorldSpaceCameraPos - i.w);
                float near = RockNotch(i.w, dot(n, view), i.paint.x, i.facet.w, distance(_WorldSpaceCameraPos, i.w));
                clip(near);
                float3 c = CragPaint(i.w, n, f, i.uv, i.paint, i.facet.w, i.own.x, i.own.z);
                bool grass = i.facet.w > 1.5 && i.facet.w < 2.5;
                c = SeasonSnow(c, i.w, n, n.y);
                // Rocks are darker and shine a little while wet.
                if (!grass) c = WetOver(c, i.w, n);
                c = grass ? Foreground(c, i.w) : RockFront(c, distance(_WorldSpaceCameraPos, i.w));
                return float4(Fogged(c, i.w), 1);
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

            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 paint : TEXCOORD1; float4 facet : TEXCOORD2; float4 own : TEXCOORD3; };
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float4 paint : TEXCOORD3; float4 facet : TEXCOORD4; float4 own : TEXCOORD5; };

            V Vert(A a)
            {
                V o;
                o.w = TransformObjectToWorld(a.p.xyz);
                o.cs = TransformWorldToHClip(o.w);
                o.n = a.n;
                o.uv = a.uv;
                o.paint = a.paint;
                o.facet = a.facet;
                o.own = a.own;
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

            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 paint : TEXCOORD1; float4 facet : TEXCOORD2; float4 own : TEXCOORD3; };
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float4 paint : TEXCOORD3; float4 facet : TEXCOORD4; float4 own : TEXCOORD5; };

            V Vert(A a)
            {
                V o;
                o.w = TransformObjectToWorld(a.p.xyz);
                o.cs = TransformWorldToHClip(o.w);
                o.n = a.n;
                o.uv = a.uv;
                o.paint = a.paint;
                o.facet = a.facet;
                o.own = a.own;
                return o;
            }

            float4 Depth(V i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
