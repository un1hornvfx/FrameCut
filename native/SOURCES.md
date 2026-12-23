# Native components in FrameCut 1.4.1

The Windows archive includes the FrameCut executable, libmpv and its playback dependencies. The [FrameCut source for this version](https://github.com/un1hornvfx/FrameCut/tree/v1.4.1) includes the C# project, test runner, [native build script](build.py) and [package versions and SHA-256 checksums](packages.lock.json).

## mpv

FrameCut builds libmpv from the unmodified [mpv 0.42.0 source archive](https://codeload.github.com/mpv-player/mpv/zip/refs/tags/v0.42.0) with shared FFmpeg imports. The player uses the GPL build of mpv. See the [mpv copyright and license information](https://github.com/mpv-player/mpv/blob/v0.42.0/Copyright). The Meson options are in the FLAGS list in build.py.

## FFmpeg

FrameCut offers to install [Gyan's FFmpeg 9.1 Full Shared build](https://github.com/GyanD/codexffmpeg/releases/tag/9.1) separately. See the [FFmpeg source identified by the build](https://github.com/FFmpeg/FFmpeg/tree/74e4393595). The applications and libraries are verified against the hashes in [FFmpegTools.cs](../src/FFmpegTools.cs).

## Supporting libraries

The following links point to the matching MSYS2 source packages, including the packaging recipes. GCC supplies libgcc and libstdc++. The release archive includes third-party notices under app/tools/licenses. Each dependency retains its own license.

- [brotli-1.2.1-2](https://repo.msys2.org/mingw/sources/mingw-w64-brotli-1.2.1-2.src.tar.zst)
- [bzip2-1.0.8-4](https://repo.msys2.org/mingw/sources/mingw-w64-bzip2-1.0.8-4.src.tar.zst)
- [crt-14.0.0.r777.g38da246f8-2](https://repo.msys2.org/mingw/sources/mingw-w64-crt-14.0.0.r777.g38da246f8-2.src.tar.zst)
- [expat-2.11.0-1](https://repo.msys2.org/mingw/sources/mingw-w64-expat-2.11.0-1.src.tar.zst)
- [fontconfig-2.18.4-1](https://repo.msys2.org/mingw/sources/mingw-w64-fontconfig-2.18.4-1.src.tar.zst)
- [freetype-2.15.0-1](https://repo.msys2.org/mingw/sources/mingw-w64-freetype-2.15.0-1.src.tar.zst)
- [fribidi-1.0.18-1](https://repo.msys2.org/mingw/sources/mingw-w64-fribidi-1.0.18-1.src.tar.zst)
- [gcc-16.2.0-8](https://repo.msys2.org/mingw/sources/mingw-w64-gcc-16.2.0-8.src.tar.zst)
- [gettext-1.0-1](https://repo.msys2.org/mingw/sources/mingw-w64-gettext-1.0-1.src.tar.zst)
- [glib2-2.90.3-1](https://repo.msys2.org/mingw/sources/mingw-w64-glib2-2.90.3-1.src.tar.zst)
- [glslang-16.7.0-1](https://repo.msys2.org/mingw/sources/mingw-w64-glslang-16.7.0-1.src.tar.zst)
- [graphite2-1.3.15-1](https://repo.msys2.org/mingw/sources/mingw-w64-graphite2-1.3.15-1.src.tar.zst)
- [harfbuzz-15.2.0-2](https://repo.msys2.org/mingw/sources/mingw-w64-harfbuzz-15.2.0-2.src.tar.zst)
- [lcms2-2.20-1](https://repo.msys2.org/mingw/sources/mingw-w64-lcms2-2.20-1.src.tar.zst)
- [libass-0.17.5-1](https://repo.msys2.org/mingw/sources/mingw-w64-libass-0.17.5-1.src.tar.zst)
- [libdovi-3.4.0-1](https://repo.msys2.org/mingw/sources/mingw-w64-libdovi-3.4.0-1.src.tar.zst)
- [libiconv-1.19.1-1](https://repo.msys2.org/mingw/sources/mingw-w64-libiconv-1.19.1-1.src.tar.zst)
- [libplacebo-7.387.0-1](https://repo.msys2.org/mingw/sources/mingw-w64-libplacebo-7.387.0-1.src.tar.zst)
- [libpng-1.6.59-2](https://repo.msys2.org/mingw/sources/mingw-w64-libpng-1.6.59-2.src.tar.zst)
- [libunibreak-7.0-1](https://repo.msys2.org/mingw/sources/mingw-w64-libunibreak-7.0-1.src.tar.zst)
- [pcre2-10.50-2](https://repo.msys2.org/mingw/sources/mingw-w64-pcre2-10.50-2.src.tar.zst)
- [shaderc-2026.5-1](https://repo.msys2.org/mingw/sources/mingw-w64-shaderc-2026.5-1.src.tar.zst)
- [spirv-cross-1~1.4.370.0-1](https://repo.msys2.org/mingw/sources/mingw-w64-spirv-cross-1~1.4.370.0-1.src.tar.zst)
- [spirv-tools-3~1.4.370.0-1](https://repo.msys2.org/mingw/sources/mingw-w64-spirv-tools-3~1.4.370.0-1.src.tar.zst)
- [vulkan-loader-1~1.4.370.0-1](https://repo.msys2.org/mingw/sources/mingw-w64-vulkan-loader-1~1.4.370.0-1.src.tar.zst)
- [winpthreads-14.0.0.r777.g38da246f8-2](https://repo.msys2.org/mingw/sources/mingw-w64-winpthreads-14.0.0.r777.g38da246f8-2.src.tar.zst)
- [zlib-1.4-3](https://repo.msys2.org/mingw/sources/mingw-w64-zlib-1.4-3.src.tar.zst)
