// One step of the grass's trail picture (Scenery/GrassTrail.cs): the last one moved by whole pixels, risen a
// little, and this frame's stamps drawn in. GrassTrailRules.cs says the same for one pixel.
// rg = which way the grass lies, times how far it is down; b = the ground's rise along that way; a = seconds it still holds,
// or below 0 (with nothing lying) the mark of a lane's darker edge, -1 new.
Shader "Hidden/Wildbrush/GrassTrail"
{
    Properties { _MainTex ("Last", 2D) = "black" {} }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            float4 _Lines[64], _Kinds[64], _Step, _Where, _Times;
            int _Stamps;

            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };

            V Vert(float4 p : POSITION, float2 uv : TEXCOORD0)
            {
                V o;
                o.cs = TransformObjectToHClip(p.xyz);
                o.uv = uv;
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                int2 px = int2(i.uv * _Where.w), was = px + int2(_Step.xy);
                float4 t = all(was >= 0) && all(was < int(_Where.w)) ? LOAD_TEXTURE2D(_MainTex, was) : float4(0, 0, 0, 0);
                float press = length(t.rg);
                float2 way = press > 1e-4 ? t.rg / press : float2(0, 0);
                float hold = t.a - _Step.z;
                // A lane's edge fades as long as its grass takes to stand again.
                if (t.a < 0.) { press = 0.; hold = min(t.a + _Step.z / (_Times.x + _Times.y), 0.); }
                else
                {
                    if (hold < 0.) press = max(0., press + hold / _Times.y);
                    hold = max(hold, 0.);
                }
                float slope = t.b;
                float2 at = _Where.xy + (float2(px) + .5) * _Where.z;
                for (int n = 0; n < _Stamps; n++)
                {
                    float2 a = _Lines[n].xy, ab = _Lines[n].zw - a, ap = at - a;
                    float width = _Kinds[n].x;
                    float along = dot(ab, ab);
                    float2 off = ap - ab * (along > 1e-8 ? saturate(dot(ap, ab) / along) : 1.);
                    float far = length(off);
                    if (far >= width + .2) continue;
                    // Just outside the lane: where the standing grass begins.
                    if (far >= width) { if (press < .02) hold = min(hold, -1.); continue; }
                    float down = (1. - smoothstep(width * .75, width, far)) * _Kinds[n].y;
                    if (down < press * .9 || down <= 0.) continue;
                    // Along the way it went, and parted to both sides of it.
                    float2 aside = far > 1e-4 ? off / far : float2(0, 1);
                    float2 lie = along > 1e-6 ? normalize(ab * rsqrt(along) + aside * .8) : aside;
                    way = lie;
                    press = max(press, down);
                    slope = dot(_Kinds[n].zw, lie);
                    hold = _Times.x;
                }
                return press > 0. ? float4(way * press, slope, max(hold, 0.)) : float4(0, 0, 0, min(hold, 0.));
            }
            ENDHLSL
        }
    }
}
