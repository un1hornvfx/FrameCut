<p align="center">
  <img src="docs/framecut.png" width="80" height="80" alt="">
</p>

<h1 align="center">FrameCut</h1>
<p align="center">A frame-by-frame video trimmer for Windows. Keep the parts you want and save them as one MP4.</p>
<p align="center">
  <a href="https://github.com/un1hornvfx/FrameCut/releases/download/v1.4.1/FrameCut-1.4.1-win-x64.zip"><strong>Download for Windows x64</strong></a>
  · <a href="https://github.com/un1hornvfx/FrameCut/releases/tag/v1.4.1">Release notes</a>
  · <a href="README.ru.md">По-русски</a>
</p>

## Get started

1. Install the [Microsoft .NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/download/dotnet/10.0) if needed.
2. Extract the entire ZIP and open **FrameCut.exe** in the **app** folder. Keep the **tools** folder alongside it.
3. If prompted, install FFmpeg Shared. Select **Change…** to choose the drive and folder before downloading.
4. Drag a video into the window. Drag across the timeline for each section you want to keep.

FrameCut runs locally. After setup, playback and export work offline. The globe menu switches between English and Russian. FrameCut starts in English and remembers your choice.

## Cut on the right frame

Pause the video and use **←** and **→** to step one frame at a time. Press **I** on the first frame to keep and **O** on the first frame to exclude. For example, marking frame 10 and then frame 15 keeps frames 10 through 14.

| Action | Shortcut |
| --- | --- |
| Play or pause | Space |
| Mark a start or end | I / O |
| Adjust the selected clip at the playhead | Shift + I / Shift + O |
| Preview all selected clips | P |
| Undo or redo | Ctrl + Z / Ctrl + Y |
| Save MP4 | Ctrl + S |
| Show all shortcuts | F1 |

Clips stay in their original order. Overlapping selections merge automatically. Select **No audio** to remove the audio track from the exported file. Muting the player only affects playback.

The original file stays intact. Save your edit before closing the video. Selections are kept in memory for the current session.

### Export details

FrameCut encodes the selected frames as 8-bit H.264 video. If audio is enabled, the first audio track becomes stereo AAC. Extra tracks, subtitles, chapters and HDR are omitted. Leave space on the output drive for temporary files during export.

For variable frame rate video, FrameCut indexes timestamps in the background for files up to 256 MiB and 250,000 estimated frames. Larger files use the average frame rate for mouse selection. Use the arrow keys and **I** / **O** to refine the boundaries.

## FFmpeg Shared

Playback, thumbnails and export use the same [FFmpeg 9.1 Full Shared build from Gyan](https://github.com/GyanD/codexffmpeg/releases/tag/9.1). FrameCut checks both executables and seven shared libraries against pinned SHA-256 hashes. Standalone FFmpeg and FFprobe executables lack those DLLs.

- The optional installer downloads about **60 MiB** and uses **235 MiB** after extraction. It uses Windows tar with 7z support and removes the archive afterwards.
- The default folder is `%LOCALAPPDATA%\Programs\FFmpeg\9.1-shared`. The installer leaves PATH and other versions unchanged.
- To switch folders later, click **FFmpeg** on the start screen, then **Change…** and **Apply**. FrameCut reuses a compatible installation or copies the files locally. The previous installation stays in place.
- For offline setup, extract the [matching shared archive](https://github.com/GyanD/codexffmpeg/releases/download/9.1/ffmpeg-9.1-full_build-shared.7z) yourself and choose its folder in the installation window.

## Build from source

Use Windows x64, PowerShell 7 and the .NET 10 SDK. Run the commands from the repository root with FrameCut closed.

```powershell
dotnet publish src/FrameCut.csproj -c Release -o app --no-self-contained -p:DebugType=None
```

The C# build needs the playback libraries in `app/tools` at runtime. For a fresh checkout, either copy the **tools** folder from the [matching Windows release](https://github.com/un1hornvfx/FrameCut/releases/tag/v1.4.1) into **app**, or build the libraries below.

### Build libmpv

Install Python 3.13 and make sure `curl.exe` and `tar.exe` with zstd and 7z support are available. The [build script](native/build.py) downloads mpv 0.42.0 and the [pinned MSYS2 toolchain](native/packages.lock.json), verifies the archives and builds libmpv with shared FFmpeg imports under `.build/mpv`. Start with a fresh build directory after changing native dependencies.

```powershell
python -m venv .build/venv
& .\.build\venv\Scripts\python.exe -m pip install meson==1.9.2 ninja==1.13.0 pefile==2024.8.26
$env:PATH = "$PWD\.build\venv\Scripts;$env:PATH"
& .\.build\venv\Scripts\python.exe native/build.py
if ($LASTEXITCODE) { throw "libmpv build failed" }
Copy-Item .build/mpv/dist/tools/* app/tools -Recurse -Force
```

Launch `app/FrameCut.exe`. The [English guide](app/Quick%20start.txt) and [Russian guide](app/Как%20пользоваться.txt) are included with the application.

## Tests

After building the application and adding the playback libraries, run the test suite in PowerShell 7.

```powershell
.\tests\run.ps1
```

The script generates five synthetic clips under `.build`, including a silent video, a portrait video, an MKV file and a variable frame rate MP4. It checks frame stepping, clip previews, exact export frame counts, audio removal, cancellation and protection of the original file.

Pass `-FFmpegBin` with the path to the shared build’s **bin** directory to override detection. To test downloading and repairing an installation in a temporary folder, run `.\.build\check\Check.exe --tools --download` after the suite. This downloads the FFmpeg archive twice.

## License

FrameCut is distributed under the [GNU General Public License, version 3](LICENSE). Third-party components retain their own licenses. See [native component sources and build information](native/SOURCES.md) and [component notices](app/tools/Components.txt).
