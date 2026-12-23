# Run with PowerShell 7 on Windows after building app/tools.
param([string]$FFmpegBin = '')

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
if (!$FFmpegBin) {
    $preference = Join-Path $env:LOCALAPPDATA 'FrameCut\ffmpeg-9.1-shared.txt'
    $locations = @()
    if (Test-Path -LiteralPath $preference) {
        $locations += Join-Path (Get-Content -LiteralPath $preference -Raw).Trim() 'bin'
    }
    $locations += Join-Path $env:LOCALAPPDATA 'Programs\FFmpeg\9.1-shared\bin'
    $locations += Join-Path $repo '.build\mpv\ffmpeg-9.1-full_build-shared\bin'
    $FFmpegBin = $locations | Where-Object { Test-Path -LiteralPath (Join-Path $_ 'ffmpeg.exe') } | Select-Object -First 1
}
if (!$FFmpegBin) { throw 'Pass -FFmpegBin with the path to the FFmpeg 9.1 Full Shared bin directory.' }
$FFmpegBin = (Resolve-Path -LiteralPath $FFmpegBin).Path
$ffmpeg = Join-Path $FFmpegBin 'ffmpeg.exe'
$check = Join-Path $repo '.build\check'
$runner = Join-Path $check 'Check.exe'
dotnet build (Join-Path $PSScriptRoot 'Check.csproj') -o $check
if ($LASTEXITCODE) { throw 'Failed to build the test runner.' }
& $runner --tools
if ($LASTEXITCODE) { throw 'Setup tests failed.' }

# Keep generated media and test exports outside the source tree.
$work = Join-Path $repo ('.build\samples-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
function New-FrameCutSample([string]$FileName, [string[]]$Inputs) {
    $path = Join-Path $work $FileName
    & $ffmpeg -nostdin -v error -n @Inputs -c:v libx264 -preset ultrafast -pix_fmt yuv420p -c:a aac $path
    if ($LASTEXITCODE) { throw "Could not generate $FileName" }
    & $runner $path $FFmpegBin
    if ($LASTEXITCODE) { throw "Check failed for $FileName" }
}

$pattern = @('-f','lavfi','-i','testsrc2=size=960x540:rate=30:duration=12')
$tone = @('-f','lavfi','-i','sine=frequency=440:duration=12')
New-FrameCutSample 'Кадры 30 fps.mp4' ($pattern + $tone)
New-FrameCutSample 'Кадры.mkv' $pattern
New-FrameCutSample 'portrait.mp4' @('-f','lavfi','-i','testsrc2=size=360x640:rate=60000/1001:duration=4',
    '-f','lavfi','-i','sine=frequency=660:duration=4')
New-FrameCutSample 'silent.mp4' @('-f','lavfi','-i','testsrc2=size=480x270:rate=30000/1001:duration=6')
New-FrameCutSample 'variable.mp4' ($pattern + $tone + @('-vf',"select='not(eq(mod(n,12),5))'",'-fps_mode','vfr'))
Write-Host "All five samples passed. Inspect the exports in $work"
