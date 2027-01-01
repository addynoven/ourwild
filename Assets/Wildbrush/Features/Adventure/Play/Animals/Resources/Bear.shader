// The bear's own coat: the Solid look of Scenery's Model.shader, a little darker and warmer, with a pale
// edge and its own share of the haze, so that one can make it out across a clearing.
Shader "Wildbrush/Bear"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        HLSLINCLUDE
        #include "../../../../Scenery/Resources/Air.hlsl"
        #include "../../../../Scenery/Resources/Cave.hlsl"

        struct A
        {
            float4 p : POSITION; float3 n : NORMAL; float4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct V
        {
            float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float3 color : COLOR;
            Haze haze;
        };

        V Vert(A a)
        {
            UNITY_SETUP_INSTANCE_ID(a);
            V o = (V)0;
            o.w = TransformObjectToWorld(a.p.xyz);
            o.n = TransformObjectToWorldNormal(a.n);
            o.cs = TransformWorldToHClip(o.w);
            // The project draws in gamma space; the file's colours are linear.
            o.color = pow(max(a.color.rgb, 0.), 1. / 2.2);
            o.haze = HazeAt(o.w);
            // Between some fifteen and a hundred metres less of the haze lies on it; beyond, it goes as all does.
            float d = distance(o.w, _WorldSpaceCameraPos);
            float share = 1. - .45 * smoothstep(12., 40., d) * smoothstep(140., 100., d);
            o.haze.distant.a *= share;
            o.haze.mist.a *= share;
            o.haze.more.x *= share;
            return o;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ WILDBRUSH_PHONE

            float4 Frag(V i) : SV_Target
            {
                float3 c = i.color * float3(.80, .64, .52);
                float3 n = normalize(i.n), view = normalize(_WorldSpaceCameraPos - i.w);
                if (dot(n, view) < 0) n = -n;
                float3 L = lerp(float3(.17, .21, .40), float3(.50, .60, .80), n.y * .5 + .5)
                           + float3(1., .62, .38) * smoothstep(-.05, .6, dot(n, _LightDir.xyz)) * .9 * (1. - .8 * _Night);
                float rim = pow(1. - saturate(dot(n, view)), 3.) * saturate(n.y * .5 + .6);
                L += float3(1., .60, .36) * rim * .55 * (1. - .7 * _Night);
                L *= 1. - .35 * ShadeAt(i.w.xz).r * smoothstep(2.5, 0., i.w.y);
                float3 lamps = SpotGlow(i.w, n);
                float3 done = WetOver(c * L, i.w, n);
                done = WithFire(Fronted(done, i.w), Firelight(c, i.w, n), i.w) + c * (rim * 2. * _LookRim.rgb + (rim * 2. + saturate(n.y) * .6) * _LookMoon.rgb);
                done = FoggedBy(done, i.w, i.haze);
                // The light edge: wider than the sun's, and only from afar, in the air's own colour made paler.
                float far = smoothstep(18., 45., distance(i.w, _WorldSpaceCameraPos));
                float edge = smoothstep(.45, .95, 1. - saturate(dot(n, view))) * saturate(n.y + .7);
                float3 pale = lerp(i.haze.mist.rgb, float3(1., .93, .80), .35 * (1. - _Night));
                done = lerp(done, pale, edge * far * (.5 - .25 * _Night));
                return float4(Caved(done, c, n, lamps, i.w), 1);
            }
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

            float4 Depth(V i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
