using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace FrameCut;

public record Media(string Path, double Duration, double Fps, int Width, int Height, bool Audio,
    double Tick, double Start, bool VariableRate)
{
    public double[]? FrameTimes { get; internal set; }
    public double Snap(double seconds)
    {
        if (seconds >= Duration - .000001) return Duration;
        if (FrameTimes is {Length:>0} times)
        {
            int i = Array.BinarySearch(times,seconds);
            if (i >= 0) return times[i];
            i = ~i;
            if (i == 0) return 0;
            double next = i == times.Length ? Duration : times[i];
            return next-seconds < seconds-times[i-1] ? next : times[i-1];
        }
        double t = Math.Round(seconds * Fps) / Fps;
        if (Tick > 0 && Tick < 1/Fps) t = Math.Round(t/Tick, MidpointRounding.AwayFromZero) * Tick;
        return Math.Clamp(t, 0, Duration);
    }
}

public static class Engine
{
    public static readonly string Tools = System.IO.Path.Combine(AppContext.BaseDirectory, "tools");
    static Process Start(string tool, IEnumerable<string> args)
    {
        var info = new ProcessStartInfo(FFmpegTools.Executable(tool))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
            RedirectStandardError = true, StandardErrorEncoding = Encoding.UTF8
        };
        foreach (string arg in args) info.ArgumentList.Add(arg);
        return Process.Start(info) ?? throw new IOException(Tr("CantStart",tool));
    }

    static void Stop(Process p)
    {
        try { if (!p.HasExited) p.Kill(); }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
    }

    static double Value(string? s)
    {
        var parts = s?.Split('/');
        if (parts is null || !double.TryParse(parts[0], CultureInfo.InvariantCulture, out double n)) return 0;
        if (parts.Length == 2 && double.TryParse(parts[1], CultureInfo.InvariantCulture, out var d))
            n = d > 0 ? n / d : 0;
        return double.IsFinite(n) ? n : 0;
    }

    public static async Task<Media> Probe(string path, CancellationToken token)
    {
        if (!File.Exists(path)) throw new IOException(Tr("NotFound"));
        using var p = Start("ffprobe", ["-v","error","-protocol_whitelist","file,pipe,crypto",
            "-show_entries","format=duration,start_time:stream=codec_type,width,height,duration,avg_frame_rate,r_frame_rate,time_base:stream_disposition=attached_pic",
            "-of","json",path]);
        using var cancel = token.Register(() => Stop(p));
        var err = p.StandardError.ReadToEndAsync();
        string json = await p.StandardOutput.ReadToEndAsync();
        await p.WaitForExitAsync();
        token.ThrowIfCancellationRequested();
        if (p.ExitCode != 0) throw new IOException(Tr("ReadError")+"\n" + Short(await err));

        using var doc = JsonDocument.Parse(json);
        var tracks = doc.RootElement.GetProperty("streams").EnumerateArray().ToArray();
        static string? Get(JsonElement e, string key) => e.TryGetProperty(key, out var v) ? v.ToString() : null;
        var video = tracks.FirstOrDefault(s => Get(s, "codec_type") == "video" &&
            (!s.TryGetProperty("disposition", out var d) || Get(d, "attached_pic") != "1"));
        if (video.ValueKind == JsonValueKind.Undefined) throw new IOException(Tr("NoVideo"));
        double duration = Value(Get(video, "duration"));
        if (duration <= 0) duration = Value(Get(doc.RootElement.GetProperty("format"), "duration"));
        if (duration <= 0 || duration > 31536000) throw new IOException(Tr("NoDuration"));
        double rate = Value(Get(video, "avg_frame_rate"));
        if (rate < 1 || rate > 1000) rate = Value(Get(video, "r_frame_rate"));
        if (rate < 1 || rate > 1000) rate = 30;
        double nominal = Value(Get(video,"r_frame_rate"));
        return new Media(path, duration, rate, video.GetProperty("width").GetInt32(),
            video.GetProperty("height").GetInt32(), tracks.Any(t => Get(t, "codec_type") == "audio"),Value(Get(video,"time_base")),
            Value(Get(doc.RootElement.GetProperty("format"),"start_time")), Math.Abs(nominal-rate) > .0001);
    }

    // Fetch presentation times in the background on short VFR recordings. Opening long files
    // should never require scanning the entire source. Keyboard marks use the player clock.
    public static async Task IndexFrames(Media media, CancellationToken token)
    {
        if (!media.VariableRate || media.Duration * media.Fps > 250000 ||
            new FileInfo(media.Path).Length > 256L * 1024 * 1024) return;
        using var p = Start("ffprobe", ["-v","error","-protocol_whitelist","file,pipe,crypto",
            "-select_streams","V:0","-show_packets","-show_entries","packet=pts_time","-of","csv=p=0",media.Path]);
        using var cancel = token.Register(() => Stop(p));
        var err = p.StandardError.ReadToEndAsync();
        var times = new List<double>();
        while (await p.StandardOutput.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            if (double.TryParse(line.Split(',')[0], CultureInfo.InvariantCulture, out double raw))
            {
                double t = raw - media.Start;
                if (t>=0 && t<media.Duration) times.Add(t);
            }
            if (times.Count > 300000) { Stop(p); return; }
        }
        await p.WaitForExitAsync().ConfigureAwait(false);
        await err.ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if (p.ExitCode == 0 && times.Count > 1)
            media.FrameTimes = times.Distinct().Order().ToArray();
    }

    public static async Task<byte[]> Thumbnail(Media media, double at, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var p = Start("ffmpeg", ["-nostdin","-v","error","-threads","2","-filter_threads","1",
            "-ss",Stamp.Number(at),"-protocol_whitelist","file,pipe,crypto","-i",media.Path,
            "-an","-sn","-frames:v","1","-vf","scale=192:108:force_original_aspect_ratio=increase,crop=192:108",
            "-c:v","mjpeg","-threads","1","-f","image2pipe","pipe:1"]);
        using var cancel = token.Register(() => Stop(p));
        using var bytes = new MemoryStream();
        var err = p.StandardError.ReadToEndAsync();
        await p.StandardOutput.BaseStream.CopyToAsync(bytes);
        await p.WaitForExitAsync();
        await err;
        token.ThrowIfCancellationRequested();
        return bytes.ToArray();
    }

    static string Short(string s) => s.Length > 650 ? s[^650..] : s;

    static async Task Encode(List<string> args, double duration, Action<double> report, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var p = Start("ffmpeg", ["-hide_banner","-v","error","-nostdin","-n","-nostats","-progress","pipe:1",..args]);
        using var cancel = token.Register(() => Stop(p));
        var errors = p.StandardError.ReadToEndAsync();
        while (await p.StandardOutput.ReadLineAsync() is { } line)
        {
            if (line.StartsWith("out_time_us=", StringComparison.Ordinal) &&
                long.TryParse(line[12..], out var us))
                report(Math.Clamp(us / 1e6 / duration, 0, 1));
        }
        await p.WaitForExitAsync();
        string error = await errors;
        token.ThrowIfCancellationRequested();
        if (p.ExitCode != 0) throw new IOException(Tr("WriteError")+"\n" + Short(error));
    }

    // Encode only the kept intervals. Separate seeks bound memory and work even for long sources.
    // Intermediate audio is lossless to avoid AAC priming/padding at each join.
    public static async Task Export(Media media, Clip[] clips, string destination,
        IProgress<double> progress, CancellationToken token, bool omitAudio = false)
    {
        if (clips.Length == 0 || clips.Any(c => c.Length <= 0 || c.Start < 0 || c.End > media.Duration + .000001))
            throw new ArgumentException(Tr("InvalidRange"));
        string target = Path.GetFullPath(destination);
        if (StringComparer.OrdinalIgnoreCase.Equals(target, Path.GetFullPath(media.Path)))
            throw new IOException(Tr("Protect"));
        if (File.Exists(target)) throw new IOException(Tr("NameInUse"));
        token.ThrowIfCancellationRequested();
        string temp = Path.Combine(Path.GetDirectoryName(target)!, ".framecut-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            string result = Path.Combine(temp, "result.mp4");
            double total = clips.Sum(c => c.Length), done = 0;
            bool join = clips.Length > 1;
            bool includeAudio = media.Audio && !omitAudio;
            var manifest = new StringBuilder("ffconcat version 1.0\n");
            for (int i = 0; i < clips.Length; i++)
            {
                var clip = clips[i];
                string name = $"part{i:D6}.mp4";
                string output = join ? Path.Combine(temp, name) : result;
                // Place the thresholds just before the indicated frame, avoiding rounding across a PTS.
                double epsilon = Math.Min(.0015, .2/media.Fps);
                var start = Math.Max(0, clip.Start - epsilon);
                var end = clip.End >= media.Duration - .000001 ? media.Duration : clip.End - epsilon;
                string length = Stamp.Number(end - start);
                List<string> args = ["-ss",Stamp.Number(start),"-protocol_whitelist","file,pipe,crypto","-i",media.Path,
                    "-t",length,"-map","0:V:0","-map_chapters","-1","-map_metadata","-1",
                    "-vf",$"trim=end={length},setpts=PTS-STARTPTS,pad=ceil(iw/2)*2:ceil(ih/2)*2",
                    "-c:v","libx264","-preset","veryfast","-crf","17","-pix_fmt","yuv420p",
                    "-fps_mode","vfr","-enc_time_base","1:90000","-video_track_timescale","90000"];
                if (includeAudio)
                {
                    string audioTime = Stamp.Number(clip.Length);
                    args.AddRange(["-map","0:a:0","-af",$"aresample=48000:async=1:first_pts=0,apad=whole_dur={audioTime},atrim=end={audioTime}",
                        "-ac","2","-c:a",join ? "alac" : "aac"]);
                    if (!join) args.AddRange(["-b:a","192k"]);
                }
                else args.Add("-an");
                if (!join) args.AddRange(["-movflags","+faststart"]);
                args.Add(output);
                await Encode(args, clip.Length, f => progress.Report((join ? .92 : .99) * (done + f * clip.Length) / total), token);
                manifest.Append($"file {name}\nduration {Stamp.Number(clip.Length)}\n");
                done += clip.Length;
            }
            if (join)
            {
                string list = Path.Combine(temp, "clips.txt");
                await File.WriteAllTextAsync(list, manifest.ToString(), new UTF8Encoding(false), token);
                List<string> args = ["-f","concat","-safe","1","-i",list,"-map","0:v:0","-c:v","copy"];
                if (includeAudio) args.AddRange(["-map","0:a:0","-c:a","aac","-b:a","192k"]);
                else args.Add("-an");
                args.AddRange(["-movflags","+faststart",result]);
                await Encode(args, total, f => progress.Report(.92 + .07 * f), token);
            }
            var check = await Probe(result, token);
            if (check.Audio != includeAudio)
                throw new IOException(includeAudio ? Tr("SaveAudioError") : Tr("RemoveAudioError"));
            token.ThrowIfCancellationRequested();
            File.Move(result, target, false);
            progress.Report(1);
        }
        finally
        {
            try { Directory.Delete(temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
