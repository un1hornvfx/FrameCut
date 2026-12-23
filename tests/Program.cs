using FrameCut;
using System.Diagnostics;
using System.Globalization;

static void Assert(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
var langFile=Path.Combine(Path.GetTempPath(),"FrameCut-"+Guid.NewGuid().ToString("N")+".txt");
try
{
    LoadLanguage(langFile);
    Assert(!Russian && Tr("Code")=="EN","English should be the first-run language");
    var english=UiText.Keys.ToDictionary(key=>key,key=>Tr(key));
    Assert(english.Values.All(s=>s.Length>0 && !s.Any(c=>c is >= '\u0400' and <= '\u04ff')),"non-English label");
    ChooseLanguage(true,langFile);
    LoadLanguage(langFile);
    Assert(Russian && Tr("Code")=="RU" && Tr("ClipNumber",2)=="Отрезок 02","Russian preference");
    foreach (var key in UiText.Keys)
    {
        Assert(Tr(key).Length>0,"missing Russian label "+key);
        Assert(System.Text.CompositeFormat.Parse(english[key]).MinimumArgumentCount==
               System.Text.CompositeFormat.Parse(Tr(key)).MinimumArgumentCount,"format mismatch "+key);
    }
    ChooseLanguage(false,langFile);
    LoadLanguage(langFile);
    Assert(!Russian && Tr("ClipNumber",2)=="Clip 02","English preference");
    File.WriteAllText(langFile,"invalid");
    LoadLanguage(langFile);
    Assert(!Russian,"invalid preference");
    Console.WriteLine("LANGUAGES PASS: "+english.Count+" pairs");
}
finally { File.Delete(langFile); }
var list = new EditList();
list.Add(new(7,9)); list.Add(new(1,3)); list.Add(new(2,4));
Assert(list.Items.SequenceEqual([new Clip(1,4),new Clip(7,9)]) && list.Total == 5, "union or sort");
list.Undo(); Assert(list.Total == 4,"undo"); list.Redo();
Assert(list.FromPreview(3) == (7.0,1), "preview");
list.Remove(0); list.Undo(); Assert(list.Items.Length == 2, "remove");

if (args[0]=="--check-location")
{
    Assert(await FFmpegTools.Locate(preferenceFile:args[1]),"detection after restart");
    Assert(FFmpegTools.Bin==args[2],"saved location did not take priority");
    using var player=new Mpv(0);
    using var process=Process.GetCurrentProcess();
    var decoder=process.Modules.Cast<ProcessModule>().Single(m=>m.ModuleName=="avcodec-63.dll");
    Assert(Path.GetDirectoryName(decoder.FileName)==args[2],"mpv used the wrong installation");
    Console.WriteLine("RESTART PASS");
    return;
}
if (args[0]=="--tools")
{
    var scratch=Directory.CreateTempSubdirectory("fc-check-").FullName;
    try
    {
        var pref=Path.Combine(scratch,"ffmpeg-path.txt");
        var target=FFmpegTools.Destination(Path.Combine(scratch,"Диск с пробелами"));
        Assert(target==Path.Combine(scratch,"Диск с пробелами","FFmpeg","9.1-shared"),"custom folder");
        Assert(FFmpegTools.Destination(Path.GetDirectoryName(target)!)==target,"duplicated FFmpeg folder");
        Assert(FFmpegTools.Destination(target)==target,"duplicated version folder");
        Assert(FFmpegTools.PreferredHome(pref)==FFmpegTools.Home,"default folder");
        File.WriteAllText(pref,"relative");
        Assert(FFmpegTools.PreferredHome(pref)==FFmpegTools.Home,"ignore relative folder");
        File.WriteAllText(pref,target);
        Assert(FFmpegTools.PreferredHome(pref)==FFmpegTools.Home,"ignore missing folder");
        Assert(!await FFmpegTools.Locate([scratch]),"empty folder");
        File.WriteAllText(Path.Combine(scratch,"ffmpeg.exe"),"not a program");
        Assert(!await FFmpegTools.Locate([scratch]),"missing ffprobe");
        File.Move(Path.Combine(scratch,"ffmpeg.exe"),Path.Combine(scratch,"ffprobe.exe"));
        Assert(!await FFmpegTools.Locate([scratch]),"missing ffmpeg");
        File.WriteAllText(Path.Combine(scratch,"ffmpeg.exe"),"standalone");
        Assert(!await FFmpegTools.Locate([scratch]),"standalone pair without shared libraries");
        var invalid=Path.Combine(scratch,"bad.7z");
        File.WriteAllText(invalid,"bad");
        try { await FFmpegTools.ExtractVerified(invalid,scratch,default); throw new Exception("accepted corrupt download"); }
        catch (InvalidDataException) { }
        var status=new Progress<(string,double)>(s=>{if(s.Item2==0||s.Item2>.85)Console.WriteLine(s.Item1);});
        try
        {
            await FFmpegTools.Install(status,new CancellationToken(true),Path.Combine(scratch,"cancelled"),preferenceFile:pref);
            throw new Exception("cancel failed");
        }
        catch(OperationCanceledException) { }
        Assert(!Directory.EnumerateDirectories(scratch).Any(),"cancel cleanup");
        Assert(File.ReadAllText(pref)==target,"cancel changed preference");
        File.Delete(pref);
        if (args.Length>1 && args[1] is "--download" or "--copy")
        {
            var source=args[1]=="--copy" ? args[2] : null;
            await FFmpegTools.Install(status,default,target,source,pref);
            Assert(File.ReadAllText(pref)==target,"remember custom folder");
            Assert(FFmpegTools.Destination(Path.Combine(target,"bin"))==target,"existing bin folder");
            Assert(await FFmpegTools.Locate([Path.Combine(target,"bin")]),"fresh install");
            Assert(!File.Exists(Path.Combine(target,"download.7z")),"archive cleanup");
            Assert(!File.Exists(Path.Combine(target,"bin","ffplay.exe")),"unnecessary player");
            Assert(Directory.GetFiles(Path.Combine(target,"bin")).Length==9,"shared runtime");
            File.Delete(Path.Combine(target,"bin","avcodec-63.dll"));
            Assert(!await FFmpegTools.Locate([Path.Combine(target,"bin")]),"missing shared DLL");
            File.Delete(Path.Combine(target,"bin","ffprobe.exe"));
            Assert(!await FFmpegTools.Locate([Path.Combine(target,"bin")]),"missing after install");
            await FFmpegTools.Install(status,default,target,source,pref);
            Assert(await FFmpegTools.Locate([Path.Combine(target,"bin")]),"repair");
            var second=FFmpegTools.Destination(Path.Combine(scratch,"Другая папка"));
            await FFmpegTools.Install(status,default,second,FFmpegTools.Bin,pref);
            Assert(File.Exists(Path.Combine(target,"bin","ffmpeg.exe")),"preserve original");
            Assert(FFmpegTools.Bin==Path.Combine(second,"bin"),"activate copy");
            await FFmpegTools.Install(status,default,second,"should not be copied",pref);
            var blocked=Path.Combine(scratch,"blocked");
            Directory.CreateDirectory(blocked);
            File.WriteAllText(Path.Combine(blocked,"LICENSE"),"existing");
            try
            {
                await FFmpegTools.Install(status,default,blocked,FFmpegTools.Bin,pref);
                throw new Exception("overwrote a conflicting installation");
            }
            catch (IOException error) when (error.Message==Tr("Conflict","LICENSE")) { }
            Assert(File.ReadAllText(Path.Combine(blocked,"LICENSE"))=="existing","conflict changed original");
            Assert(File.ReadAllText(pref)==second && FFmpegTools.Bin==Path.Combine(second,"bin"),"conflict changed location");
            var psi=new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute=false };
            if (Path.GetFileNameWithoutExtension(psi.FileName)=="dotnet")
                psi.ArgumentList.Add(typeof(FFmpegTools).Assembly.Location);
            foreach (var arg in new[]{"--check-location",pref,Path.Combine(second,"bin")})
                psi.ArgumentList.Add(arg);
            using var child=Process.Start(psi)!;
            await child.WaitForExitAsync();
            Assert(child.ExitCode==0,"restart");
            Assert(!Directory.EnumerateDirectories(scratch,".ffmpeg-*",SearchOption.AllDirectories).Any(),"stage cleanup");
        }
        Console.WriteLine("TOOLS PASS");
    }
    finally { Directory.Delete(scratch,true); }
    return;
}
Assert(await FFmpegTools.Locate(args.Length>1 ? [Path.GetFullPath(args[1])] : null),"no compatible FFmpeg");
Console.WriteLine(FFmpegTools.Bin);
var file = Path.GetFullPath(args[0]);
var media = await Engine.Probe(file, default);
await Engine.IndexFrames(media,default);
Console.WriteLine(media);
double At(int frame) => media.FrameTimes is {} times ? times[frame] : media.Snap(frame/media.Fps);
Clip Frames(int first, int after) => new(At(first),At(after));
Clip[] clips = [Frames(7,14), Frames(51,52), Frames(78,105), Frames(110,115)];
string folder = Path.Combine(Path.GetDirectoryName(file)!,Guid.NewGuid().ToString("N")[..8]);
Directory.CreateDirectory(folder);
Console.WriteLine(folder);
var progress = new Progress<double>();
using (var mpv = new Mpv(0))
{
    using var current=Process.GetCurrentProcess();
    var codec=current.Modules.Cast<ProcessModule>().Single(m=>m.ModuleName=="avcodec-63.dll");
    Assert(string.Equals(Path.GetDirectoryName(codec.FileName),FFmpegTools.Bin,
        StringComparison.OrdinalIgnoreCase),"mpv must use the same FFmpeg as export");
    bool loaded = false;
    async Task WaitUntil(Func<bool> ready)
    {
        for (int i = 0; i < 250; i++)
        {
            mpv.Pump(() => loaded = true, () => throw new Exception("failed to load"));
            if (ready()) return;
            await Task.Delay(20);
        }
        throw new Exception($"mpv timeout at {mpv.Position}");
    }
    mpv.Load(file);
    await WaitUntil(() => loaded && !mpv.Seeking);
    mpv.Seek(At(51));
    await WaitUntil(() => !mpv.Seeking && Math.Abs(mpv.Position - At(51)) < .001);
    Console.WriteLine($"position {mpv.Position} paused {mpv.Paused}");
    mpv.Command("frame-step");
    await WaitUntil(() => Math.Abs(mpv.Position - At(52)) < .001);
    mpv.Command("frame-back-step");
    await WaitUntil(() => Math.Abs(mpv.Position - At(51)) < .001);
    loaded = false;
    mpv.Load(file, clips);
    await WaitUntil(() => loaded && !mpv.Seeking);
    Console.WriteLine($"EDL {mpv.Read("duration")} at {mpv.Position}");
    Assert(mpv.Position < .002,"preview start");
    mpv.Paused = false;
    await WaitUntil(() => mpv.Ended);
    Console.WriteLine($"EDL end {mpv.Position}");
}
async Task<string> Export(string name, Clip[] ranges, bool omitAudio = false)
{
    var dest = Path.Combine(folder,name + ".mp4");
    await Engine.Export(media,ranges,dest,progress,default,omitAudio);
    var info = await Engine.Probe(dest,default);
    Assert(info.Audio == (media.Audio && !omitAudio), name + " audio track");
    Console.WriteLine($"{name} {info.Duration} {info.Fps} audio={info.Audio}");
    return dest;
}
var last = media.FrameTimes?[^1] ?? media.Snap(media.Duration - 1/media.Fps);
var edges = await Export("edges",[Frames(0,1),new Clip(last,media.Duration)]);
var single = new[]{Frames(13,14)};
foreach (var path in new[]{file,await Export("single",single),await Export("join",clips),edges,
    await Export("muted-single",single,true),await Export("muted-join",clips,true)})
{
    var psi = new ProcessStartInfo(FFmpegTools.Executable("ffprobe"))
        { RedirectStandardOutput=true, UseShellExecute=false };
    foreach(var arg in new[]{"-v","error","-select_streams","v:0","-count_frames","-show_entries","stream=nb_read_frames","-of","csv=p=0",path})
        psi.ArgumentList.Add(arg);
    using var p = Process.Start(psi)!;
    string count = (await p.StandardOutput.ReadToEndAsync()).Trim();
    Console.WriteLine(count + " frames");
    if (path != file) Assert(int.Parse(count) == (path==edges ? 2 : path.EndsWith("single.mp4") ? 1 : 40), "frame count");
}
try { await Engine.Export(media,clips,file,progress,default); throw new Exception("overwrite"); }
catch(IOException) { }
var cancelPath=Path.Combine(folder,"cancel.mp4");
using var cts = new CancellationTokenSource(30);
try { await Engine.Export(media,clips,cancelPath,progress,cts.Token); throw new Exception("cancel failed"); }
catch(OperationCanceledException) { }
Assert(!File.Exists(cancelPath) && !Directory.EnumerateDirectories(folder).Any(), "leftover temporary files");
Console.WriteLine("PASS");
