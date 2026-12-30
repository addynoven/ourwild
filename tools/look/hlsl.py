"""Parse our shaders without Unity: glslangValidator reads each stage with small stand-ins for URP's includes.

    python3 -I tools/look/hlsl.py [Ground Water ...]

It finds wrong names, types and syntax in seconds. The builder's Unity compile is still the judge.
"""
import glob
import os
import re
import subprocess
import sys
import tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SCENERY = ROOT + "/Assets/Wildbrush/Features/Scenery/"

CORE = """
#define TEXTURE2D(name) Texture2D name
#define TEXTURE2D_ARRAY(name) Texture2DArray name
#define SAMPLER(name) SamplerState name
#define SAMPLE_TEXTURE2D(t, s, uv) t.Sample(s, uv)
#define SAMPLE_TEXTURE2D_LOD(t, s, uv, lod) t.SampleLevel(s, uv, lod)
#define SAMPLE_TEXTURE2D_ARRAY(t, s, uv, i) t.Sample(s, float3(uv, i))
#define SAMPLE_TEXTURE2D_GRAD(t, s, uv, x, y) t.SampleGrad(s, uv, x, y)
float3 _WorldSpaceCameraPos;
float4x4 unity_ObjectToWorld, unity_MatrixVP, unity_MatrixV;
#define UNITY_MATRIX_V unity_MatrixV
float3 TransformObjectToWorld(float3 p) { return mul(unity_ObjectToWorld, float4(p, 1.)).xyz; }
float3 TransformWorldToObject(float3 p) { return p; }
float3 TransformObjectToWorldNormal(float3 n) { return n; }
float4 TransformWorldToHClip(float3 p) { return mul(unity_MatrixVP, float4(p, 1.)); }
float4 TransformObjectToHClip(float3 p) { return TransformWorldToHClip(TransformObjectToWorld(p)); }
"""


def main():
    names = sys.argv[1:]
    failed = checked = 0
    with tempfile.TemporaryDirectory(dir="/storage/tmp-wildbrush") as work:
        core = work + "/Packages/com.unity.render-pipelines.universal/ShaderLibrary"
        os.makedirs(core)
        with open(core + "/Core.hlsl", "w") as file:
            file.write(CORE)
        for path in sorted(glob.glob(SCENERY + "**/*.shader", recursive=True)):
            name = os.path.basename(path)[:-7]
            if names and name not in names:
                continue
            text = open(path).read()
            if "Blit.hlsl" in text:
                continue
            for program in re.findall(r"HLSLPROGRAM(.*?)ENDHLSL", text, re.S):
                for pragma, stage in (("vertex", "vert"), ("fragment", "frag")):
                    entry = re.search(r"#pragma " + pragma + r" (\w+)", program).group(1)
                    source = f"{work}/{name}.{stage}.hlsl"
                    with open(source, "w") as file:
                        file.write(program)
                    ran = subprocess.run(
                        ["glslangValidator", "-D", "-V", "--auto-map-bindings", "--auto-map-locations", "-S", stage,
                         "-e", entry, "-I" + work, "-I" + os.path.dirname(path), "-I" + SCENERY + "Resources", "-o", work + "/out.spv", source],
                        capture_output=True, text=True)
                    checked += 1
                    if ran.returncode:
                        failed += 1
                        print(f"--- {name} {stage}")
                        print("\n".join((ran.stdout + ran.stderr).replace(work, "").splitlines()[:8]))
    print(f"hlsl: {checked - failed} of {checked} stages parsed")
    return 1 if failed else 0


sys.exit(main())
