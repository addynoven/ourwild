"""Compile the game's assemblies with the .NET SDK that ships with Unity, then run tests without Unity.

The assemblies and their references come from the .asmdef files, so a new one needs no change here.
Unity's own DLLs come from the Editor, package DLLs from the main folder's Library.
"""
import fcntl
import glob
import json
import os
import shutil
import hashlib
import shutil
import subprocess
import sys
import tempfile
import time
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
DATA = os.environ.get("UNITY_DATA", "/storage/unity/editors/6000.7.1f1/Editor/Data")
SDK = DATA + "/DotNetSdk"
DOTNET = SDK + "/dotnet"

web = "--web" in sys.argv
tests = "--no-tests" not in sys.argv and not web
# --only Name[,Name] runs the tests with these method or class names; a method also when marked [Explicit].
only = sys.argv[sys.argv.index("--only") + 1] if "--only" in sys.argv else None
started = time.time()


def main_folder():
    """The first worktree: the only one with a Library."""
    common = subprocess.check_output(
        ["git", "-C", ROOT, "rev-parse", "--path-format=absolute", "--git-common-dir"], text=True).strip()
    return os.path.dirname(common)


def assemblies():
    found = {}
    for path in glob.glob(ROOT + "/Assets/**/*.asmdef", recursive=True):
        with open(path, encoding="utf-8-sig") as file:
            data = json.load(file)
        data["folder"] = os.path.dirname(path)
        found[data["name"]] = data
    for name, data in found.items():
        data["files"] = []
        data["own"] = [r for r in data.get("references", []) if r in found]
    folders = sorted(((d["folder"] + "/", n) for n, d in found.items()), key=lambda f: -len(f[0]))
    for path in glob.glob(ROOT + "/Assets/**/*.cs", recursive=True):
        for folder, name in folders:
            if path.startswith(folder):
                found[name]["files"].append(path)
                break
    if web:
        found = {n: d for n, d in found.items()
                 if d.get("includePlatforms") != ["Editor"] and not n.endswith(".Tests")}
    return {n: d for n, d in found.items() if d["files"]}


def defines():
    names = ["UNITY_6000", "UNITY_6000_7", "UNITY_6000_7_1", "UNITY_INCLUDE_TESTS",
             "ENABLE_INPUT_SYSTEM", "ENABLE_MONO", "NET_STANDARD", "NET_STANDARD_2_1", "DEBUG", "TRACE"]
    for year, last in ((5, 6), (2017, 4), (2018, 4), (2019, 4), (2020, 3), (2021, 3), (2022, 3), (2023, 3)):
        names += [f"UNITY_{year}_{n}_OR_NEWER" for n in range(1, last + 1)]
    names += [f"UNITY_6000_{n}_OR_NEWER" for n in range(0, 8)]
    if web:
        names += ["UNITY_WEBGL", "UNITY_WEBGL_API", "PLATFORM_WEBGL"]
    else:
        names += ["UNITY_EDITOR", "UNITY_EDITOR_64", "UNITY_EDITOR_LINUX", "UNITY_STANDALONE"]
    return names


def references(library):
    refs = [DATA + "/NetStandard/ref/2.1.0/netstandard.dll"]
    refs += glob.glob(DATA + "/NetStandard/compat/2.1.0/shims/netstandard/*.dll")
    refs += [DATA + "/NetStandard/compat/2.1.0/shims/netfx/mscorlib.dll"]
    web_modules = DATA + "/PlaybackEngines/WebGLSupport/Variations/il2cpp/Managed/*.dll"
    refs += glob.glob(web_modules if web else DATA + "/Managed/UnityEngine/*.dll")
    refs += [p for p in glob.glob(library + "/ScriptAssemblies/*.dll")
             if not os.path.basename(p).startswith("Wildbrush.")]
    if web:
        refs = [p for p in refs if not os.path.basename(p).startswith("UnityEditor")]
    return refs


def csc(output, sources, refs, extra, work):
    response = os.path.join(work, os.path.basename(output) + ".rsp")
    with open(response, "w", encoding="utf-8") as file:
        file.write("-nologo\n-target:library\n-langversion:9.0\n-nostdlib+\n-debug-\n-parallel-\n"
                   "-nowarn:0649,0169,1701,1702\n-warn:0\n")
        file.write(f'-out:"{output}"\n')
        file.writelines(f'-{line}\n' for line in extra)
        file.writelines(f'-r:"{r}"\n' for r in refs)
        file.writelines(f'"{s}"\n' for s in sources)
    compiler = glob.glob(SDK + "/sdk/*/Roslyn/bincore/csc.dll")[0]
    # One compiler stays awake between checks: starting it anew costs more than the compiling itself.
    shared = [] if "--alone" in sys.argv else ["-shared:wbcheck", "-keepalive:240"]
    return subprocess.run([DOTNET, compiler, "-noconfig", *shared, "@" + response], capture_output=True, text=True, cwd=ROOT)


KEPT = "/storage/tmp-wildbrush/check-kept"


def key_of(sources, refs, own_keys, extra):
    """What an assembly is made of. The same key gives the same assembly, in whichever worktree it was compiled."""
    h = hashlib.sha256()
    for path in refs:
        h.update(f"{path}|{os.path.getmtime(path)}\n".encode())
    h.update("\n".join(own_keys + extra).encode())
    for path in sources:
        h.update(os.path.relpath(path, ROOT).encode() + b"\0")
        with open(path, "rb") as file:
            h.update(file.read() + b"\0")
    return h.hexdigest()[:40]


fresh = []


def compile_all(found, refs, nunit, work):
    done, waiting = {}, dict(found)
    flags = ["define:" + ";".join(defines())]
    keys = {}
    os.makedirs(KEPT, exist_ok=True)
    for old in glob.glob(KEPT + "/*"):  # unused for two hours
        if time.time() - os.path.getmtime(old) > 7200:
            os.remove(old)

    def one(name):
        data = found[name]
        own = [done[r] for r in data["own"]]
        extra_refs = [nunit] if "nunit.framework.dll" in data.get("precompiledReferences", []) else []
        out = os.path.join(work, name + ".dll")
        sources = sorted(data["files"])
        keys[name] = key = key_of(sources, refs + extra_refs, [keys[r] for r in data["own"]], flags + [name])
        kept = os.path.join(KEPT, key + ".dll")
        if os.path.exists(kept):
            shutil.copyfile(kept, out)
            os.utime(kept)
            return name, out, None
        result = csc(out, sources, refs + own + extra_refs, flags, work)
        fresh.append(name)
        if result.returncode == 0:
            shutil.copyfile(out, kept + f".{os.getpid()}")
            os.replace(kept + f".{os.getpid()}", kept)
        return name, out, result

    failed = False
    # At most two compilers at a time, each on one processor.
    with ThreadPoolExecutor(max_workers=2) as pool:
        while waiting and not failed:
            ready = [n for n, d in waiting.items() if all(r in done for r in d["own"])]
            if not ready:
                sys.exit("check: assemblies reference each other in a circle: " + ", ".join(waiting))
            for name, out, result in pool.map(one, ready):
                del waiting[name]
                if result is not None and result.returncode:
                    failed = True
                    print(f"--- {name}")
                    print((result.stdout + result.stderr).replace(ROOT + "/", "").strip())
                else:
                    done[name] = out
    return None if failed else done


def run_tests(done, refs, nunit, work):
    if "Wildbrush.Tests" not in done:
        return 0
    runner = os.path.join(work, "Runner.exe")
    result = csc(runner, [HERE + "/Runner.cs"], refs + [nunit], ["target:exe"], work)
    if result.returncode:
        print(result.stdout + result.stderr)
        return 1
    shutil.copy(nunit, work)
    # Unity's own Mono, not .NET. It rounds almost as the editor does: the frozen worlds have prints for both.
    mono = DATA + "/MonoBleedingEdge"
    profile = mono + "/lib/mono/unityjit-linux"
    env = dict(os.environ, MONO_PATH=profile + ":" + profile + "/Facades", MONO_GC_PARAMS="nursery-size=16m")
    # All tests: two halves at the same time, each class in exactly one of them.
    parts = 1 if only else 2

    def run(part):
        report = os.path.join(work, f"report{part}.txt")
        command = [mono + "/bin/mono", runner, done["Wildbrush.Tests"], DATA + "/Managed/UnityEngine", report,
                   only or "", f"{part}/{parts}"]
        # cwd is the repo root: the tests read and write paths like Assets/... and server/test/worlds.
        ran = subprocess.run(command, cwd=ROOT, env=env, capture_output=True, text=True)
        # Unity's Mono prints its own complaints about engine calls; only the report is worth showing.
        if os.path.exists(report):
            with open(report) as file:
                return ran.returncode, file.read().strip()
        return ran.returncode or 1, ran.stdout + ran.stderr

    with ThreadPoolExecutor(parts) as pool:
        for code, words in pool.map(run, range(parts)):
            print(words)
            result.returncode |= code
    if only and result.returncode:
        print(f"check: no test passed or one failed for --only {only}: full method or class names, please")
    return result.returncode


def turn():
    """Wait for one of two places: many workers check at once and this PC must stay cool."""
    os.makedirs("/storage/tmp-wildbrush", exist_ok=True)
    while True:
        for n in (1, 2):
            place = open(f"/storage/tmp-wildbrush/check-slot-{n}", "w")
            try:
                fcntl.flock(place, fcntl.LOCK_EX | fcntl.LOCK_NB)
                return place
            except OSError:
                place.close()
        time.sleep(1)


def main():
    place = turn()  # kept open until the end
    os.environ.update(DOTNET_PROCESSOR_COUNT="1", DOTNET_gcServer="0", DOTNET_CLI_TELEMETRY_OPTOUT="1",
                      DOTNET_ROOT=SDK)
    main_root = main_folder()
    library = main_root + "/Library"
    nunit = glob.glob(library + "/PackageCache/com.unity.ext.nunit*/**/nunit.framework.dll", recursive=True)
    if not os.path.isdir(library + "/ScriptAssemblies") or not nunit:
        sys.exit(f"check: {library} is missing; open the project in Unity once (the builder does this)")
    with tempfile.TemporaryDirectory(prefix="wbcheck.", dir="/tmp") as work:
        os.environ["TMPDIR"] = work
        refs = references(library)
        done = compile_all(assemblies(), refs, nunit[0], work)
        if done is None:
            print(f"check: COMPILE FAILED ({time.time() - started:.1f} s)")
            return 1
        print(f"check: {len(done)} assemblies fine{' for web' if web else ''}, {len(fresh)} of them compiled now ({time.time() - started:.1f} s)")
        code = run_tests(done, refs, nunit[0], work) if tests else 0
    print(f"check: {'OK' if code == 0 else 'TESTS FAILED'} ({time.time() - started:.1f} s)")
    return code


sys.exit(main())
