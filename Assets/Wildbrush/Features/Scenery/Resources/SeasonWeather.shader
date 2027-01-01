// What is in the air of a season: snow, falling leaves, blossom petals, and the walker's breath in the cold.
// Every piece is moved here, wrapped in a box that goes with the eye, so it costs the processor nothing.
Shader "Wildbrush/SeasonWeather"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+5" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ WILDBRUSH_PHONE WILDBRUSH_PC
            #include "Air.hlsl"

            #define BOX float3(28., 13., 28.)

            struct A { float4 seed : POSITION; float2 corner : TEXCOORD0; float2 kind : TEXCOORD1; }; // kind: which, rank
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float2 corner : TEXCOORD1; float4 color : COLOR; float soft : TEXCOORD2; };

            V Vert(A a)
            {
                V o = (V)0;
                float kind = a.kind.x, rank = a.kind.y, own = frac(a.seed.x * 17.3 + a.seed.z * 5.7);
                float3 season = SeasonWeights(), eye = _WorldSpaceCameraPos;
                // Only down on the land.
                float ground = saturate(1. - Above() * 4.);
                float there = kind < .5 ? season.y * (1. - _SnowHold) : kind < 1.5 ? season.x : kind < 2.5 ? season.z : season.y;
                if (kind < 2.5 && _Quality < .5) rank *= 2.;
                if (rank >= there || ground <= 0.) return o;

                float3 w;
                float size, alpha;
                float3 colour;
                float soft = 0.;
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                if (kind > 2.5)
                {
                    // Breath: a puff every few seconds, out in front and drifting up.
                    float t = frac(_Now / 3.4 + own * .06), out_ = saturate(t / .45);
                    if (t > .45) return o;
                    float3 ahead = -UNITY_MATRIX_V[2].xyz;
                    w = eye + ahead * (.45 + out_ * .5) - up * (.19 - out_ * .08) + right * ((own - .5) * .12 * out_);
                    size = .03 + .11 * out_;
                    alpha = .17 * sin(out_ * 3.14159) * ground;
                    colour = float3(.92, .94, 1.);
                    soft = 1.;
                }
                else
                {
                    float fall = kind < .5 ? .55 : kind < 1.5 ? .62 : .24;
                    float3 drift = float3(.35, -fall * (.7 + .6 * own), .18) * _Now;
                    float sway = kind < .5 ? .25 : .7;
                    drift.x += sin(_Now * (.6 + own) + own * 40.) * sway;
                    drift.z += cos(_Now * (.5 + own * .7) + own * 23.) * sway;
                    float3 low = eye - float3(BOX.x * .5, 3.5, BOX.z * .5);
                    float3 q = a.seed.xyz * BOX + drift - low;
                    w = low + q - floor(q / BOX) * BOX;
                    size = kind < .5 ? .014 + .020 * own * own : kind < 1.5 ? .055 + .035 * own : .028 + .016 * own;
                    float near_ = distance(w, eye);
                    alpha = smoothstep(.5, 1.6, near_) * smoothstep(14., 9., near_) * ground;
                    if (kind < .5) { colour = float3(.95, .96, 1.); soft = .6; alpha *= .9; }
                    else
                    {
                        colour = kind < 1.5
                            ? (own < .33 ? float3(.90, .58, .08) : own < .66 ? float3(.78, .26, .04) : float3(.52, .07, .09))
                            : (own < .5 ? float3(1., .72, .82) : float3(1., .95, .93));
                        // Turning over as it falls.
                        float spin = _Now * (1.5 + own * 2.) + own * 31.;
                        float3 r = right * cos(spin) + up * sin(spin);
                        up = (up * cos(spin) - right * sin(spin)) * (.25 + .4 * abs(sin(spin * .7)));
                        right = r;
                    }
                }
                w += (right * a.corner.x + up * a.corner.y) * size;
                o.w = w;
                o.cs = TransformWorldToHClip(w);
                o.corner = a.corner;
                o.color = float4(colour, alpha);
                o.soft = soft;
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                float r = length(i.corner);
                float a = i.color.a * (i.soft > .5 ? smoothstep(1., .1, r) : smoothstep(1., .72, r * (1. + .25 * abs(i.corner.y))));
                clip(a - .01);
                return float4(Fogged(i.color.rgb, i.w), a);
            }
            ENDHLSL
        }
    }
}
