using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;

namespace FrameCut;

internal static class FFmpegTools
{
    const string Package = "ffmpeg-9.1-full_build-shared";
    const string Digest = "6BC6F09CD4379ED914489728044C1E0115861A9D47F7A1C07D71B8BEC02708D7";
    const long Bytes = 62725208;
    // libmpv loads these DLLs into the application. Only accept the matching
    // shared release, even when an installation is discovered through PATH.
    static readonly Dictionary<string,string> Binaries = new()
    {
        ["ffmpeg.exe"] = "D412D9E0370B8555F4A706442108761C11D9C874AB2881F35B27E653FD1C607E",
        ["ffprobe.exe"] = "C7732950F4A99F15E42E076A5490D5E0A2874C0648EE4AB95336CD378C03F86F",
        ["avcodec-63.dll"] = "681867C13355A458BFED0CD0308811947DBF7C0966980DA8BF6FC1D8E3BB3C12",
        ["avdevice-63.dll"] = "37B6E1E1D24644C161CFB3F4FA960EE83F04D826403EDFD3905A5DC8B76DAA16",
        ["avfilter-12.dll"] = "D7A6EFC95A3299DAD4B1C1F46F45CF0A411864DF1C77F9E5845601B5835EDA10",
        ["avformat-63.dll"] = "CB0B375E21AC951F459AB6A537E9650C8F564C6CA2800604B954A8D33A3092A8",
        ["avutil-61.dll"] = "9F1310551040599FF02FFAC0BFB8DFD64C39A418BF88FB4A023605169DA9A36A",
        ["swresample-7.dll"] = "CB84FAA87156CB6BED9EAF808057F26BFA075728488AF498876ECC1D6A861847",
        ["swscale-10.dll"] = "65FDC78731A5F1CC3EEAAC2AA16623CA4BC922731C0ADD73B95AEE23A57D2B5C"
    };
    static readonly string[] Files = ["LICENSE", "README.txt", .. Binaries.Keys.Select(name=>"bin/"+name)];
    static readonly string[] Sources = [
        $"https://github.com/GyanD/codexffmpeg/releases/download/9.1/{Package}.7z",
        $"https://www.gyan.dev/ffmpeg/builds/packages/{Package}.7z"
    ];
    static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(45) };
    const string VersionFolder = "9.1-shared";
    static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static readonly string Preference = Path.Combine(Local,"FrameCut","ffmpeg-9.1-shared.txt");
    internal static readonly string Home = Path.Combine(Local,"Programs","FFmpeg",VersionFolder);
    internal static string? Bin { get; private set; }

    public static string Executable(string name) =>
        Path.Combine(Bin ?? throw new IOException(Tr("MissingTools")),name+".exe");

    internal static string Destination(string folder)
    {
        string path=Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        string name=Path.GetFileName(path);
        // Accept an existing shared installation, including a selection of its bin folder.
        if (name.Equals("bin",StringComparison.OrdinalIgnoreCase) && Complete(path))
            return Path.GetDirectoryName(path)!;
        if (name.Equals(VersionFolder,StringComparison.OrdinalIgnoreCase) || Complete(Path.Combine(path,"bin")))
            return path;
        if (name.Equals("FFmpeg",StringComparison.OrdinalIgnoreCase))
            return Path.Combine(path,VersionFolder);
        return Path.Combine(path,"FFmpeg",VersionFolder);
    }

    internal static string PreferredHome(string? preferenceFile=null)
    {
        try
        {
            string path=File.ReadAllText(preferenceFile ?? Preference).Trim();
            if (Path.IsPathFullyQualified(path) && !path.StartsWith(@"\\",StringComparison.Ordinal)
                && Directory.Exists(path))
                return Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        return Home;
    }

    static void Remember(string root,string preferenceFile)
    {
        if (root.Equals(Home,StringComparison.OrdinalIgnoreCase) && !File.Exists(preferenceFile)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(preferenceFile)!);
        string temp=preferenceFile+"."+Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(temp,root);
            File.Move(temp,preferenceFile,true);
        }
        finally { File.Delete(temp); }
    }

    static IEnumerable<string> Candidates(string? preferenceFile)
    {
        yield return Path.Combine(PreferredHome(preferenceFile),"bin");
        yield return Path.Combine(Home,"bin");
        yield return Path.Combine(Home,"..","bin");
        foreach (var entry in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            var dir = entry.Trim().Trim('"');
            if (Path.IsPathFullyQualified(dir) && !dir.StartsWith(@"\\", StringComparison.Ordinal))
                yield return dir;
        }
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"FFmpeg","bin");
        yield return Path.Combine(Path.GetPathRoot(Environment.SystemDirectory)!,"ffmpeg","bin");
    }

    static bool Complete(string dir) => Binaries.Keys.All(name=>File.Exists(Path.Combine(dir,name)));

    // Test actual export options because some Windows builds lack libx264 or -fps_mode.
    static async Task<bool> Compatible(string dir)
    {
        if (!Complete(dir)) return false;
        async Task<bool> Run(string name, params string[] args)
        {
            var info = new ProcessStartInfo(Path.Combine(dir,name+".exe"))
            {
                CreateNoWindow=true, UseShellExecute=false, RedirectStandardOutput=true, RedirectStandardError=true
            };
            foreach (var arg in args) info.ArgumentList.Add(arg);
            using var p=Process.Start(info)!;
            var output=p.StandardOutput.ReadToEndAsync();
            var errors=p.StandardError.ReadToEndAsync();
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(6));
            try { await p.WaitForExitAsync(timeout.Token).ConfigureAwait(false); }
            catch (OperationCanceledException)
            {
                if (!p.HasExited) p.Kill();
                return false;
            }
            await errors.ConfigureAwait(false);
            return p.ExitCode==0 && (name!="ffprobe" ||
                (await output.ConfigureAwait(false)).StartsWith("ffprobe version",StringComparison.OrdinalIgnoreCase));
        }
        try
        {
            foreach (var (name, digest) in Binaries)
            {
                using var binary=File.OpenRead(Path.Combine(dir,name));
                if (Convert.ToHexString(SHA256.HashData(binary))!=digest) return false;
            }
            return await Run("ffmpeg","-nostdin","-v","error","-f","lavfi","-i","color=s=16x16",
                "-frames:v","1","-c:v","libx264","-fps_mode","vfr","-f","null","-").ConfigureAwait(false)
                && await Run("ffprobe","-version").ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or InvalidOperationException or UnauthorizedAccessException)
        { return false; }
    }

    internal static async Task<bool> Locate(IEnumerable<string>? search = null, string? preferenceFile=null)
    {
        if (search == null && preferenceFile == null && Bin is {} cached && Complete(cached)) return true;
        foreach (var dir in (search ?? Candidates(preferenceFile)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (await Compatible(dir).ConfigureAwait(false))
            {
                Bin = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dir));
                return true;
            }
        }
        Bin=null;
        return false;
    }

    static async Task Download(string path, IProgress<(string,double)> progress, CancellationToken token)
    {
        for (int i=0; i<Sources.Length; i++)
        {
            try
            {
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromMinutes(10));
                var ct=timeout.Token;
                using var request=new HttpRequestMessage(HttpMethod.Get,Sources[i]);
                request.Headers.UserAgent.ParseAdd("FrameCut/1.4.1");
                using var response=await Client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct);
                response.EnsureSuccessStatusCode();
                if (response.RequestMessage?.RequestUri?.Scheme != Uri.UriSchemeHttps)
                    throw new InvalidDataException(Tr("Https"));
                await using var input=await response.Content.ReadAsStreamAsync(ct);
                await using var output=new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.None,131072,true);
                byte[] buffer=new byte[131072];
                long total=0, last=-1;
                int read;
                while ((read=await input.ReadAsync(buffer,ct))>0)
                {
                    total+=read;
                    if (total>Bytes) throw new InvalidDataException(Tr("SizeError"));
                    await output.WriteAsync(buffer.AsMemory(0,read),ct);
                    if (total*100/Bytes != last)
                    {
                        last=total*100/Bytes;
                        progress.Report((Tr("DownloadSize", total / 1048576d),.85*total/Bytes));
                    }
                }
                if (total!=Bytes) throw new HttpRequestException(Tr("Interrupted"));
                return;
            }
            catch (Exception ex) when (i==0 && !token.IsCancellationRequested &&
                ex is HttpRequestException or TaskCanceledException or HttpIOException)
            {
                progress.Report((Tr("Mirror"),0));
            }
        }
    }

    internal static async Task ExtractVerified(string archive, string stage, CancellationToken token)
    {
        await using var stream=File.OpenRead(archive);
        string hash=Convert.ToHexString(await SHA256.HashDataAsync(stream,token));
        if (!StringComparer.Ordinal.Equals(hash,Digest))
            throw new InvalidDataException(Tr("Checksum"));
        // Keep the verified archive locked for reading until Windows tar exits.
        string tar=Path.Combine(Environment.SystemDirectory,"tar.exe");
        if (!File.Exists(tar)) throw new IOException(Tr("UnpackFailed"));
        var info=new ProcessStartInfo(tar)
        {
            UseShellExecute=false, CreateNoWindow=true, RedirectStandardError=true,
            // Windows tar can lose non-ASCII characters in command-line paths.
            WorkingDirectory=stage,
            ArgumentList={"-xf",Path.GetRelativePath(stage,archive),"--strip-components","1"}
        };
        foreach (string file in Files) info.ArgumentList.Add(Package+"/"+file);
        token.ThrowIfCancellationRequested();
        using var unpack=Process.Start(info) ?? throw new IOException(Tr("UnpackFailed"));
        var errors=unpack.StandardError.ReadToEndAsync();
        try { await unpack.WaitForExitAsync(token); }
        catch (OperationCanceledException)
        {
            if (!unpack.HasExited) unpack.Kill();
            await unpack.WaitForExitAsync();
            throw;
        }
        var details=await errors;
        if (unpack.ExitCode!=0)
        {
            Debug.WriteLine(details);
            throw new IOException(Tr("UnpackFailed"));
        }
        if (Files.Any(file=>!File.Exists(Path.Combine(stage,file))))
            throw new InvalidDataException(Tr("Incomplete"));
    }

    internal static async Task Install(IProgress<(string,double)> progress,CancellationToken token,
        string destination, string? copyFrom=null, string? preferenceFile=null)
    {
        token.ThrowIfCancellationRequested();
        string root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination));
        string installed=Path.Combine(root,"bin");
        if (!await Compatible(installed))
            await InstallFiles(root,copyFrom,progress,token);
        token.ThrowIfCancellationRequested();
        Remember(root,preferenceFile ?? Preference);
        Bin=installed;
        progress.Report((Tr("Done"),1));
    }

    static async Task InstallFiles(string root,string? copyFrom,IProgress<(string,double)> progress,CancellationToken token)
    {
        // Keep the download and unpacked files on the volume selected by the user.
        string stage=Path.Combine(Directory.Exists(root) ? root : Path.GetDirectoryName(root)!,
            ".ffmpeg-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try
        {
            var bin=Path.Combine(stage,"bin");
            if (copyFrom==null)
            {
                string archive=Path.Combine(stage,"download.7z");
                progress.Report((Tr("Downloading"),0));
                await Download(archive,progress,token);
                progress.Report((Tr("Unpack"),.87));
                await ExtractVerified(archive,stage,token);
                File.Delete(archive);
            }
            else
            {
                Directory.CreateDirectory(bin);
                int count=0;
                foreach (string name in Binaries.Keys)
                {
                    token.ThrowIfCancellationRequested();
                    progress.Report((Tr("Copying"),.9*count++/Binaries.Count));
                    await using var input=File.OpenRead(Path.Combine(copyFrom,name));
                    await using var output=File.Create(Path.Combine(bin,name));
                    await input.CopyToAsync(output,token);
                }
                foreach (string name in new[]{"LICENSE","README.txt"})
                    File.Copy(Path.Combine(Engine.Tools,name),Path.Combine(stage,name));
            }
            token.ThrowIfCancellationRequested();
            progress.Report((Tr("TestTools"),.96));
            if (!await Compatible(bin)) throw new IOException(Tr("RunFailed"));
            token.ThrowIfCancellationRequested();
            // Check for conflicts before restoring any missing files.
            string installed=Path.Combine(root,"bin");
            if (!Directory.Exists(root)) Directory.Move(stage,root);
            else
            {
                foreach (var file in Files)
                {
                    string target=Path.Combine(root,file);
                    string source=Path.Combine(stage,file);
                    if (File.Exists(target))
                    {
                        using var current=File.OpenRead(target);
                        using var incoming=File.OpenRead(source);
                        if (SHA256.HashData(current).SequenceEqual(SHA256.HashData(incoming))) continue;
                        throw new IOException(Tr("Conflict",file));
                    }
                }
                Directory.CreateDirectory(installed);
                foreach (var file in Files)
                    if (!File.Exists(Path.Combine(root,file)))
                        File.Move(Path.Combine(stage,file),Path.Combine(root,file));
            }
        }
        finally
        {
            try { if (Directory.Exists(stage)) Directory.Delete(stage,true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Debug.WriteLine(ex); }
        }
    }
}
