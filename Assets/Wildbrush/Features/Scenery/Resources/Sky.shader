// The air, thin streaked clouds, and three far treelines, each paler than the one before.
Shader "Wildbrush/Sky"
{
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Air.hlsl"

            TEXTURE2D(_Ridge0);
            TEXTURE2D(_Ridge1);
            TEXTURE2D(_Ridge2);
            SAMPLER(sampler_Ridge0); // repeats sideways, clamps up and down, as the pictures are set

            struct V { float4 cs : SV_POSITION; float3 dir : TEXCOORD0; };

            V Vert(float4 p : POSITION)
            {
                V o;
                o.cs = TransformObjectToHClip(p.xyz);
                o.dir = p.xyz;
                return o;
            }

            // Seen from a height the ground no longer hides the foot of the woods, so they run solid to below.
            float High() { return saturate((_WorldSpaceCameraPos.y - 4.) / 10.); }

            float3 Line(float3 c, float3 d, TEXTURE2D(map), float far, float height, float k, float shift)
            {
                float flat = max(length(d.xz), .05);
                float y = min(_WorldSpaceCameraPos.y, 10.) + (far + 5.6) * d.y / flat;
                float v = (y + 6.) / height;
                if (v > 1.) return c;
                float u = atan2(d.x, d.z) / 6.2831853 * 2. + shift;
                float a = SAMPLE_TEXTURE2D_LOD(map, sampler_Ridge0, float2(u, max(v, 0.)), 0).a;
                a = max(a, High() * (1. - smoothstep(.1, .25, v)));
                float x = AirX(d);
                float3 air = AirAt(x, d.y);
                float3 tree = lerp(air * float3(.80, .62, .74), air * float3(.30, .72, .92), smoothstep(-.5, .3, x));
                // Only ever darken towards the tree colour: a line never paints pale shapes over the one behind.
                return lerp(c, tree, smoothstep(.3, .55, a) * k * 2. * max(smoothstep(.12, .62, v), High()));
            }

            float4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 c = Air(d);
                float2 p = float2(AirX(d), d.y);
                float k = smoothstep(.52, .72, fb(float2(p.x * 2.2 + p.y * 1.5 + _Now * .004, p.y * 11.))) * smoothstep(.12, .3, p.y);
                c = lerp(c, lerp(float3(1., .86, .76), float3(.55, .88, .92), smoothstep(-.6, .5, p.x)), k * .55);
                c = Line(c, d, _Ridge2, 235., 130., .24, .43);
                c = Line(c, d, _Ridge1, 160., 78., .36, .18);
                c = Line(c, d, _Ridge0, 105., 44., .50, .73);
                // Low mist along the foot of the far woods.
                c = lerp(c, lerp(Air(float3(d.x, .02, d.z)), float3(.62, .90, .92), .25), smoothstep(.05, -.04, d.y) * lerp(.8, .25, High()));
                return float4(c, 1);
            }
            ENDHLSL
        }
    }
}
