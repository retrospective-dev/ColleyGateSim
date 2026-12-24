"""Finishes a published Windows build: adds the paperwork and update.json, the file list the updater compares.
usage: package.py <published folder> [<repo folder to copy the build into>]
Pushing the second folder to main is what sends an update out, so the version in ColleyGate.csproj has to go up each time."""
import hashlib, json, pathlib, re, shutil, sys
repo = pathlib.Path(__file__).resolve().parent.parent
src = pathlib.Path(sys.argv[1]).resolve()
version = re.search(r"<Version>([\d.]+)</Version>", (repo / "ColleyGate.csproj").read_text()).group(1)
for f in ("README.md", "LICENSE"): shutil.copy(repo / f, src / f)
shutil.copytree(repo / "licences", src / "licences", dirs_exist_ok=True)
files = [p for p in sorted(src.rglob("*")) if p.is_file() and p.name != "update.json"]
def item(p): return {"path": p.relative_to(src).as_posix(), "size": p.stat().st_size, "sha256": hashlib.sha256(p.read_bytes()).hexdigest()}
(src / "update.json").write_text(json.dumps({"version": version, "exe": "ColleyGate.exe", "files": [item(p) for p in files]}, indent=1) + "\n")
print(version, len(files), "files")
if len(sys.argv) > 2:
    to = pathlib.Path(sys.argv[2]).resolve(); to.mkdir(exist_ok=True); old = to / "update.json"
    if old.exists():
        have = {i["path"] for i in json.loads(old.read_text())["files"]}
        for gone in have - {p.relative_to(src).as_posix() for p in files}: (to / gone).unlink(missing_ok=True)
    shutil.copytree(src, to, dirs_exist_ok=True)
