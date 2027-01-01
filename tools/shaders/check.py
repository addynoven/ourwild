#!/usr/bin/env python3
"""Compiles the HLSL of Unity shaders with glslangValidator, without Unity.

    python3 tools/shaders/check.py                         every shader under Assets/Wildbrush
    python3 tools/shaders/check.py Model.shader Sky.shader  only these (a name or a path)

The engine's own shader files do not compile with glslang, so stand-in/ holds what our shaders use of them,
written by ourselves. A shader that uses something new of the engine fails until it is added there. Another
folder in front of it: -I DIR, or WB_SHADER_INCLUDE. Not seen here: faults of Unity's own compiler.

Each HLSLPROGRAM of each shader is compiled as a vertex and a fragment stage, and again with
instancing on where the program has multi_compile_instancing. It needs glslangValidator on the PATH;
without it the check stops with "glslangValidator missing". Exit code 0: all compile. 1: some
shader fails (its errors are printed). 2: the check itself could not run (no glslang, no such shader).
"""
import argparse
import os
import pathlib
import re
import shutil
import subprocess
import sys
import tempfile

ROOT = pathlib.Path(__file__).resolve().parents[2]
SHADERS = ROOT / 'Assets' / 'Wildbrush'
DEFINES = []  # keywords that are on (-D)


def find_shader(arg):
    path = pathlib.Path(arg)
    if path.is_file():
        return path.resolve()
    hits = sorted(SHADERS.rglob(arg)) if '/' not in arg else []
    hits = [h for h in hits if h.name == arg]
    if len(hits) == 1:
        return hits[0]
    sys.exit(f'{arg}: no such shader file' if not hits else f'{arg}: more than one such shader: {hits}')


def programs(text):
    """Yields (vertex entry, fragment entry, source of the program with the shared HLSLINCLUDE part)."""
    shared = ''.join(re.findall(r'HLSLINCLUDE(.*?)ENDHLSL', text, re.S))
    for prog in re.findall(r'HLSLPROGRAM(.*?)ENDHLSL', text, re.S):
        vert = re.search(r'#pragma\s+vertex\s+(\w+)', prog)
        frag = re.search(r'#pragma\s+fragment\s+(\w+)', prog)
        if not vert or not frag:
            raise ValueError('an HLSLPROGRAM without #pragma vertex and #pragma fragment')
        body = '\n'.join(line for line in (shared + prog).split('\n') if not line.strip().startswith('#pragma'))
        yield vert.group(1), frag.group(1), prog, body


def compile_stage(glslang, source, entry, stage, define, includes, out_dir, label, instancing):
    cmd = [glslang, '-D', '-V', '-e', entry, '-S', stage, '-DSHADER_API_GLCORE=1', '--auto-map-locations',
           '--auto-map-bindings', '-DUNITY_VERSION=60000701', f'-D{define}=1']
    cmd += [f'-I{inc}' for inc in includes]
    if instancing:
        cmd += ['-DINSTANCING_ON=1', '-DUNITY_INSTANCING_ENABLED=1']
    file = out_dir / f'{label}.{stage}.hlsl'
    file.write_text(''.join(f'#define {d}\n' for d in DEFINES) + source)
    result = subprocess.run(cmd + ['-o', os.devnull, str(file)], capture_output=True, text=True, stdin=subprocess.DEVNULL)
    lines = [l for l in (result.stdout + result.stderr).split('\n') if 'ERROR' in l]
    return result.returncode == 0, lines


def check_shader(glslang, path, includes, out_dir):
    failed = 0
    text = path.read_text()
    try:
        progs = list(programs(text))
    except ValueError as e:
        print(f'{path.name}: FAIL {e}')
        return 1
    if not progs:
        print(f'{path.name}: no HLSLPROGRAM, nothing to check')
        return 0
    for n, (vert, frag, prog, body) in enumerate(progs):
        instancing_variants = [False, True] if 'multi_compile_instancing' in prog else [False]
        for instancing in instancing_variants:
            for stage, entry, define in (('vert', vert, 'SHADER_STAGE_VERTEX'), ('frag', frag, 'SHADER_STAGE_FRAGMENT')):
                label = f'{path.stem}-{n}-{int(instancing)}'
                ok, errors = compile_stage(glslang, body, entry, stage, define,
                                           includes + [str(path.parent)], out_dir, label, instancing)
                print(f'{path.name} program {n} {stage} instancing {int(instancing)}:', 'ok' if ok else 'FAIL')
                if not ok:
                    failed += 1
                    print('   ' + '\n   '.join(errors[:8]))
    return failed


def main():
    ap = argparse.ArgumentParser(description='Compile the HLSL of Unity shaders with glslangValidator.')
    ap.add_argument('shaders', nargs='*', help='shader files or names; default: every .shader under Assets/Wildbrush')
    ap.add_argument('-I', dest='includes', action='append', default=[],
                    help='an include folder (repeat); its Packages/ holds the URP and Core libraries')
    ap.add_argument('-D', dest='defines', action='append', default=[], help='a keyword that is on, such as WILDBRUSH_PC (repeat)')
    args = ap.parse_args()
    DEFINES.extend(args.defines)

    glslang = shutil.which('glslangValidator')
    if glslang is None:
        print('glslangValidator missing: install glslang (the glslangValidator command) and try again', file=sys.stderr)
        sys.exit(2)
    env_inc = os.environ.get('WB_SHADER_INCLUDE', '')
    includes = [str(pathlib.Path(p).resolve()) for p in args.includes + [p for p in env_inc.split(os.pathsep) if p]]
    includes.append(str(pathlib.Path(__file__).resolve().parent / 'stand-in'))

    shaders = [find_shader(a) for a in args.shaders] if args.shaders else sorted(SHADERS.rglob('*.shader'))
    if not shaders:
        sys.exit('no shaders found')
    failed = 0
    with tempfile.TemporaryDirectory(prefix='wb-shaders-') as tmp:
        for path in shaders:
            failed += check_shader(glslang, path, includes, pathlib.Path(tmp))
    if failed:
        print(f'{failed} stage(s) failed')
        sys.exit(1)
    print(f'all {len(shaders)} shader(s) compile')


if __name__ == '__main__':
    main()
