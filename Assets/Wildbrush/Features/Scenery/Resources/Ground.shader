Shader "Wildbrush/Ground"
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
            #include "Air.hlsl"
            #include "Sea/Caustics.hlsl"
            #include "Sea/Swash.hlsl"
            #include "Rock.hlsl"

            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float crest : TEXCOORD2; };

            V Vert(float4 p : POSITION, float3 n : NORMAL, float2 shape : TEXCOORD0)
            {
                V o;
                o.n = n;
                o.crest = shape.x;
                o.w = TransformObjectToWorld(p.xyz);
                o.cs = TransformWorldToHClip(o.w);
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                // Slopes catch or lose the low sun, so hills read as hills; flat ground is unchanged.
                float3 n = normalize(cross(ddy(i.w), ddx(i.w)));
                if (n.y < 0) n = -n;
                float3 sun = _LightDir.xyz;
                float3 c = GroundPaint(i.w) * clamp(1. + (dot(n, sun) - sun.y) * .7, .55, 1.4);
                float above = Above();
                if (above > 0.)
                {
                    // Hills: warm on the sun's side, cool away from it, a light crest.
                    float lit = dot(normalize(i.n), sun) - sun.y;
                    c = GroundPaint(i.w);
                    c = lerp(c, c * float3(1.9, 1.4, 1.) + float3(.09, .055, .015), saturate(lit * 2.6));
                    c = lerp(c, c * float3(.52, .58, .92), saturate(-lit * 2.4));
                    c = lerp(c, c * 1.2 + float3(.06, .07, .08), smoothstep(1.5, 10., i.w.y) * .6);
                    c += float3(.20, .14, .09) * saturate(i.crest * 1.6) * smoothstep(1., 3., i.w.y);
                    float3 v = normalize(i.w - _WorldSpaceCameraPos);
                    c *= lerp(float3(1, 1, 1), float3(1.45, 1.1, .88), smoothstep(.5, -.9, AirX(v)));
                    c = RowMist(c, i.w, .6);
                }
                if (_HasCliff > .5)
                {
                    float steep = smoothstep(.82, .62, normalize(i.n).y) * smoothstep(.12, .3, CoastAt(i.w.xz).g);
                    if (steep > 0.)
                    {
                        // Painted rock: warm and cool layers, dark seams, moss hanging over the top.
                        float along = i.w.x * .8 + i.w.z * .6;
                        float layer = i.w.y * 1.25 + fb(i.w.xz * .22) * 2.4;
                        float3 rock = lerp(float3(.33, .25, .39), float3(.68, .49, .43), fb(float2(layer * .9, along * .09)));
                        rock = lerp(rock, float3(.50, .42, .52), smoothstep(.45, .8, fb(float2(along * .5, i.w.y * .5 + 7.))));
                        rock *= .90 + .16 * smoothstep(.0, .35, frac(layer + ns(float2(along * .6, i.w.y)) * 1.3)) - .22 * smoothstep(.62, .75, ns(float2(along * 1.7 + ns(i.w.xz * .9), i.w.y * .35)));
                        rock *= .86 + .28 * fb(float2(along * 2.3, i.w.y * 3.1));
                        float3 face = normalize(normalize(i.n) + (float3(ns(float2(along * .9, layer)), 0, ns(float2(layer, along * .9 + 3.))) - .5) * .8);
                        float lit = dot(face, sun);
                        rock *= lerp(float3(.62, .62, .92), float3(1.35, 1.08, .88), saturate(lit * 1.4 + .35));
                        rock = lerp(rock, float3(.20, .34, .28), smoothstep(.45, .72, normalize(i.n).y + (ns(float2(along * 2., i.w.y * 2.)) - .5) * .4) * .7);
                        c = lerp(c, RockFace(rock, i.w, normalize(i.n), steep), steep);
                    }
                }
                if (_HasSea > .5)
                {
                    float shore = Shore(i.w.xz);
                    if (shore > -5. && i.w.y < .4)
                    {
                        // Each wave runs up the sand, leaves it dark and wet, and draws back.
                        float2 q = i.w.xz;
                        float inland = -shore + .9 * (fb(q * .6) - .5);
                        float turn = _Now * .6 + ns(q * .08) * 7.;
                        float reach = .9 + 1.3 * pow(.5 + .5 * sin(turn), 1.5);
                        c = lerp(c, c * float3(.86, .82, .93), smoothstep(4.6, .9, inland) * .7);
                        float film = smoothstep(reach, reach - .5, inland);
                        c = lerp(c, lerp(float3(.80, .74, .66), AirAt(AirX(normalize(i.w - _WorldSpaceCameraPos)), .1), .3), film * .6);
                        float lace = smoothstep(.22, .6, fb(q * 3.1 + float2(0, sin(turn) * .7)));
                        float edge = smoothstep(.34, .04, abs(inland - reach)) * (.45 + .55 * lace);
                        float behind = smoothstep(reach, reach - 1.1, inland) * smoothstep(.55, .75, fb(q * 4.3 - turn * .2)) * .7;
                        c = lerp(c, float3(1., .96, .94), saturate(edge + behind * film) * .9);
                    }
                    c = SwashOver(CausticsOver(c, i.w, shore), i.w, shore);
                }
                return float4(Fogged(Foreground(c, i.w), i.w), 1);
            }
            ENDHLSL
        }
    }
}
