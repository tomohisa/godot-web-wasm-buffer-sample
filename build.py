"""Build an isolated, editor-free Godot 4.7.2 Web demo."""
import argparse
import base64
import hashlib
import io
from pathlib import Path
import shutil
import struct
import subprocess
import sys
from zipfile import ZipFile

root = Path(__file__).resolve().parent
build = root / "build"
site = build / "site"
feed = build / "feed"
runtime = "microsoft.netcore.app.runtime.mono.multithread.browser-wasm"
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("archive", type=Path)
parser.add_argument("--public-only", action="store_true", help="Leave the template JavaScript unchanged")
args = parser.parse_args()
archive = args.archive.read_bytes()
if hashlib.sha256(archive).hexdigest() != "43e83e140c69faa3d61a67805e6d9c1d73bee9afab3cfeb8ce265c1308eb10e0":
    sys.exit("Expected ComplexRobot 4.7.2-stable macOS arm64 ZIP")
for folder in (site, feed):
    folder.mkdir(exist_ok=True, parents=True)
with ZipFile(io.BytesIO(archive)) as bundle:
    for path in bundle.namelist():
        if "/nuget/" in path and path.endswith(".nupkg"):
            (feed / Path(path).name).write_bytes(bundle.read(path))
    template = bundle.read(next(p for p in bundle.namelist() if p.endswith("/web_release.zip")))

(build / "NuGet.Config").write_text("""<configuration>
<packageSources><clear/><add key="fork" value="feed"/>
<add key="nuget" value="https://api.nuget.org/v3/index.json"/></packageSources>
<packageSourceMapping>
<packageSource key="fork"><package pattern="Godot*"/></packageSource>
<packageSource key="nuget"><package pattern="Microsoft.*"/></packageSource>
</packageSourceMapping></configuration>""")
for name in ("Demo.cs", "Program.cs", "BufferDemo.csproj", "project.godot"):
    shutil.copyfile(root / name, build / name)
subprocess.run(["dotnet", "build", "BufferDemo.csproj", "-c", "ExportRelease",
                "-p:GodotTargetPlatform=web", "-p:RunAnalyzers=false",
                "-p:RestorePackagesPath=" + str(build / "packages"), "-o", "managed"],
               cwd=build, check=True)

files = {name: (root / name).read_bytes() for name in ("project.godot", "Demo.tscn")}
files["Demo.cs"] = b"\n"
files[".godot/global_script_class_cache.cfg"] = b"list=[]\n"
prefix = ".godot/mono/publish/wasm32/"
libs = build / "packages" / runtime / "9.0.23/runtimes/browser-wasm"
if not (libs / "native/System.Private.CoreLib.dll").exists():
    sys.exit("Missing browser runtime")
manifest = []
for lib in [*sorted(libs.rglob("*.dll")), build / "managed/GodotSharp.dll", build / "managed/BufferDemo.dll"]:
    data = lib.read_bytes()
    files[prefix + lib.name] = data
    digest = base64.b64encode(hashlib.sha512(data).digest()).decode()
    manifest.append(f"{lib.name}\t{digest}\n")
files[prefix + ".dotnet-publish-manifest"] = "".join(manifest).encode()

# PCK v3: append the directory after the aligned data and backfill its offset.
with (site / "index.pck").open("wb") as stream:
    stream.write(struct.pack("<4s5IQQ64x", b"GDPC", 3, 4, 7, 2, 0, 0, 0))
    directory = bytearray(struct.pack("<I", len(files)))
    for name, payload in files.items():
        key = ("res://" + name).encode()
        key += bytes(-len(key) % 4)
        directory.extend(struct.pack("<I", len(key)) + key)
        directory.extend(struct.pack("<QQ16sI", stream.tell(), len(payload), hashlib.md5(payload).digest(), 0))
        stream.write(payload)
        stream.write(bytes(-stream.tell() % 16))
    offset = stream.tell()
    stream.write(directory)
    stream.seek(32)
    stream.write(struct.pack("<Q", offset))

with ZipFile(io.BytesIO(template)) as web:
    for suffix in ("wasm", "audio.worklet.js", "audio.position.worklet.js"):
        (site / ("index." + suffix)).write_bytes(web.read("godot." + suffix))
    js = web.read("godot.js").decode()
anchor = 'if(typeof window[name]!=="undefined"){return GodotJSWrapper.get_proxied(window[name])}'
if not args.public_only:
    if js.count(anchor) != 1:
        sys.exit("Unsupported JavaScriptBridge template")
    js = js.replace(anchor, (root / "bridge.js").read_text() + "\n" + anchor)
(site / "index.js").write_text(js)
(site / "kernel.wasm").write_bytes(bytes.fromhex((root / "kernel.hex").read_text()))
shutil.copyfile(root / "index.html", site / "index.html")
