"""Build FrameCut's Windows x64 libmpv and collect its non-FFmpeg imports."""
from concurrent.futures import ThreadPoolExecutor
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys

HERE = Path(__file__).resolve().parent
WORK = HERE.parent / ".build" / "mpv"
FFMPEG = Path("ffmpeg-9.1-full_build-shared")
MPV = Path("mpv-0.42.0")
PREFIX = Path("ucrt64")
PACKAGES = json.loads((HERE / "packages.lock.json").read_text())
FLAGS = """
--buildtype=minsize --wrap-mode=nofallback -Dauto_features=disabled
-Dlibmpv=true -Dcplayer=false -Ddefault_library=shared -Dlua=disabled
-Dwin32-threads=enabled -Dwasapi=enabled -Dgl=enabled -Dgl-win32=enabled
-Ddirect3d=enabled -Dd3d-hwaccel=enabled -Dshaderc=enabled
-Dspirv-cross=enabled -Dd3d11=enabled -Dbuild-date=false -Dstrip=true -Db_lto=true
""".split()


def run(*args):
    subprocess.run(args, check=True)


def fetch(name, url, digest):
    path = Path(name)
    def valid():
        return path.is_file() and hashlib.sha256(path.read_bytes()).hexdigest() == digest.lower()
    if not valid():
        run("curl.exe", "-fsSL", "--retry", "2", "--proto", "=https", "-o", path, url)
        if not valid():
            raise ValueError("SHA-256 mismatch for " + name)
    return path


def msys_package(item):
    name, digest = item
    return fetch("cache/" + name, "https://repo.msys2.org/mingw/ucrt64/" + name, digest)


def prepare():
    stamp = Path("toolchain.sha256")
    revision = hashlib.sha256((HERE / "packages.lock.json").read_bytes() + Path(__file__).read_bytes()).hexdigest()
    if stamp.exists() and stamp.read_text() == revision:
        return
    if PREFIX.exists():
        raise RuntimeError(f"Start with a fresh build directory. Move {WORK} aside and retry.")
    Path("cache").mkdir(exist_ok=True)
    with ThreadPoolExecutor(max_workers=5) as workers:
        for package in workers.map(msys_package, PACKAGES.values()):
            run("tar.exe", "-xf", package, "--include", "ucrt64/*")
    source = fetch("mpv-source.zip",
                   "https://codeload.github.com/mpv-player/mpv/zip/refs/tags/v0.42.0",
                   "5378B08A6438E4BDE992387968FFCC55EF0E87B3C10A28E33CB0EB89A1E62ED6")
    archive = fetch("ffmpeg.7z",
                    f"https://github.com/GyanD/codexffmpeg/releases/download/9.1/{FFMPEG}.7z",
                    "6BC6F09CD4379ED914489728044C1E0115861A9D47F7A1C07D71B8BEC02708D7")
    fetch("libass-LICENSE", "https://raw.githubusercontent.com/libass/libass/0.17.5/COPYING",
          "F7E30699D02798351E7F839E3D3BFEB29CE65E44EFA7735C225464C4FD7DFE9C")
    run("tar.exe", "-xf", source)
    run("tar.exe", "-xf", archive)
    shutil.copytree(FFMPEG / "include", PREFIX / "include", dirs_exist_ok=True)
    for lib in (FFMPEG / "lib").glob("*.dll.a"):
        shutil.copy2(lib, PREFIX / "lib")
    # Gyan supplies Windows import libraries and headers without pkg-config metadata.
    version = subprocess.check_output([FFMPEG / "bin/ffmpeg.exe", "-version"], text=True)
    for name, major, minor, patch in re.findall(r"^lib(\w+)\s+(\d+)\.\s*(\d+)\.\s*(\d+)", version, re.M):
        (PREFIX / f"lib/pkgconfig/lib{name}.pc").write_text(
            f"prefix={PREFIX.resolve().as_posix()}\nName: lib{name}\nDescription: FFmpeg {name}\n"
            f"Version: {major}.{minor}.{patch}\nLibs: -L${{prefix}}/lib -l{name}\nCflags: -I${{prefix}}/include\n",
            encoding="utf-8")
    Path("native.ini").write_text(
        f"[binaries]\npython3 = '{Path(sys.executable).as_posix()}'\n"
        f"pkg-config = '{(PREFIX / 'bin/pkgconf.exe').resolve().as_posix()}'\n", encoding="utf-8")
    stamp.write_text(revision)


def compile_player():
    os.environ.update(CC="gcc", CXX="g++", PKG_CONFIG_PATH=str((PREFIX / "lib/pkgconfig").resolve()),
                      PATH=str((PREFIX / "bin").resolve()) + os.pathsep + os.environ["PATH"])
    run(sys.executable, "-m", "mesonbuild.mesonmain", "setup", "build", MPV,
        "--native-file", "native.ini", *FLAGS)
    run("ninja.exe", "-C", "build", "-j", "8", "libmpv-2.dll")
    run("strip.exe", "--strip-unneeded", "build/libmpv-2.dll")


def collect():
    import pefile
    out = Path("dist/tools")
    out.mkdir(parents=True, exist_ok=True)
    imports = set()

    def include(path):
        if path.name.lower() in imports:
            return
        imports.add(path.name.lower())
        shutil.copy2(path, out / path.name)
        with pefile.PE(str(path), fast_load=True) as pe:
            pe.parse_data_directories(directories=[1, 13])
            for group in ("DIRECTORY_ENTRY_IMPORT", "DIRECTORY_ENTRY_DELAY_IMPORT"):
                for dll in getattr(pe, group, []):
                    name = dll.dll.decode()
                    lib = PREFIX / "bin" / name
                    if (FFMPEG / "bin" / name).exists() or name.lower().startswith("api-ms-"):
                        continue
                    if lib.is_file():
                        include(lib)
                    elif not (Path(os.environ["SystemRoot"]) / "System32" / name).is_file():
                        raise FileNotFoundError(name)

    include(Path("build/libmpv-2.dll"))
    licenses = out / "licenses"
    (licenses / "mpv").mkdir(parents=True, exist_ok=True)
    for name in ["Copyright", "LICENSE.GPL", "LICENSE.LGPL"]:
        shutil.copy2(MPV / name, licenses / "mpv")
    shutil.copy2("libass-LICENSE", licenses / "libass.txt")
    for package in ("brotli bzip2 crt expat fontconfig freetype fribidi gettext-runtime glib2 "
                    "glslang graphite2 harfbuzz lcms2 libdovi libgcc libiconv libplacebo libpng "
                    "libstdc++ libunibreak libwinpthread pcre2 shaderc spirv-cross spirv-tools "
                    "vulkan-loader zlib").split():
        shutil.copytree(PREFIX / "share/licenses" / package, licenses / package, dirs_exist_ok=True)
    for name in ["LICENSE", "README.txt"]:
        shutil.copy2(FFMPEG / name, out)
    shutil.copy2(HERE / "packages.lock.json", licenses)
    print(f"{len(imports)} playback binaries in {out.resolve()}")


if __name__ == "__main__":
    WORK.mkdir(parents=True, exist_ok=True)
    os.chdir(WORK)
    prepare()
    compile_player()
    collect()
