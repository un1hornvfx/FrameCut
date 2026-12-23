using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace FrameCut;

public sealed class Mpv : IDisposable
{
    const string Lib = "libmpv-2.dll";
    const CallingConvention C = CallingConvention.Cdecl;
    [DllImport(Lib, CallingConvention=C)] static extern nint mpv_create();
    [DllImport(Lib, CallingConvention=C)] static extern int mpv_initialize(nint handle);
    [DllImport(Lib, CallingConvention=C)] static extern void mpv_terminate_destroy(nint handle);
    [DllImport(Lib, CallingConvention=C)] static extern int mpv_set_option_string(nint handle, string name, string value);
    [DllImport(Lib, CallingConvention=C)] static extern int mpv_set_property_string(nint handle, string name, string value);
    [DllImport(Lib, CallingConvention=C)] static extern int mpv_get_property(nint handle, string name, int format, out double value);
    [DllImport(Lib, CallingConvention=C, EntryPoint="mpv_get_property")] static extern int mpv_get_flag(nint handle, string name, int format, out int value);
    [DllImport(Lib, CallingConvention=C)] static extern int mpv_command_async(nint handle, ulong id, nint[] args);
    [DllImport(Lib, CallingConvention=C)] static extern nint mpv_wait_event(nint handle, double timeout);
    [DllImport(Lib, CallingConvention=C)] static extern nint mpv_error_string(int code);

    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true, SetLastError=true)]
    static extern nint AddDllDirectory(string directory);
    [DllImport("kernel32.dll", ExactSpelling=true)]
    static extern bool RemoveDllDirectory(nint cookie);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true, SetLastError=true)]
    static extern nint LoadLibraryExW(string path, nint file, uint flags);

    static nint LoadPlayer()
    {
        const uint dllDirectory=0x100, userDirectories=0x400, system32=0x800;
        var cookie=AddDllDirectory(FFmpegTools.Bin ?? throw new IOException(Tr("MissingTools")));
        if (cookie==0) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            // Resolve imports from tools, the verified FFmpeg folder and System32 only.
            nint module=LoadLibraryExW(Path.Combine(Engine.Tools,Lib),0,dllDirectory|userDirectories|system32);
            if (module==0) throw new IOException(Tr("PlayerError")+" "+
                new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()).Message);
            return module;
        }
        finally { RemoveDllDirectory(cookie); }
    }
    static Mpv()
    {
        var module=new Lazy<nint>(LoadPlayer,LazyThreadSafetyMode.PublicationOnly);
        NativeLibrary.SetDllImportResolver(typeof(Mpv).Assembly, (lib, _, _) =>
            lib == Lib ? module.Value : IntPtr.Zero);
    }
    nint handle;
    static void Check(int result)
    {
        if (result < 0) throw new InvalidOperationException(Marshal.PtrToStringUTF8(mpv_error_string(result)));
    }
    public Mpv(nint window)
    {
        handle = mpv_create();
        if (handle == 0) throw new IOException(Tr("PlayerError"));
        void Option(string key,string value) => Check(mpv_set_option_string(handle,key,value));
        try
        {
            Option("config","no");
            Option("input-default-bindings","no");
            Option("input-vo-keyboard","no");
            Option("input-cursor","no");
            Option("osd-level","0");
            Option("sub-auto","no");
            Option("sid","no");
            Option("aid","1");
            Option("audio-file-auto","no");
            Option("keep-open","always");
            Option("pause","yes");
            Option("hr-seek","yes");
            Option("volume","75");
            if (window != 0)
            {
                Option("wid",window.ToString(CultureInfo.InvariantCulture));
                Option("vo","gpu,direct3d");
                Option("hwdec","auto-safe");
            }
            else
            {
                Option("vo","null");
                Option("ao","null");
            }
            Check(mpv_initialize(handle));
        }
        catch { Dispose(); throw; }
    }

    public void Command(params string[] arguments)
    {
        nint[] ptr = new nint[arguments.Length + 1];
        try
        {
            for(int i=0; i<arguments.Length; i++) ptr[i] = Marshal.StringToCoTaskMemUTF8(arguments[i]);
            Check(mpv_command_async(handle, 0, ptr));
        }
        finally { foreach (var p in ptr) if (p != 0) Marshal.FreeCoTaskMem(p); }
    }

    public double? Read(string name) => mpv_get_property(handle,name,5,out var d) >= 0 && double.IsFinite(d) ? d : null;
    bool Flag(string name) => mpv_get_flag(handle,name,3,out var value) >= 0 && value != 0;
    public bool Paused
    {
        get => Flag("pause");
        set => Check(mpv_set_property_string(handle,"pause",value ? "yes" : "no"));
    }
    public bool Seeking => Flag("seeking");
    public bool Ended => Flag("eof-reached");
    public void Volume(double value) => Check(mpv_set_property_string(handle,"volume",Stamp.Number(value)));
    public double Position => Read("time-pos") ?? 0;

    public void Seek(double t) => Command("seek", Stamp.Number(Math.Max(0, t - .00005)),"absolute+exact");
    public void Load(string path, Clip[]? preview = null)
    {
        Paused = true;
        if (preview != null)
        {
            string encoded = $"%{Encoding.UTF8.GetByteCount(path)}%{path}";
            path = "edl://" + string.Join(";", preview.Select(c => $"{encoded},{Stamp.Number(Math.Max(0,c.Start-.00005))},{Stamp.Number(c.Length)}"));
        }
        Command("loadfile",path,"replace");
    }
    public void Pump(Action loaded, Action failed)
    {
        // mpv_event begins with event_id, error, reply_userdata and a data pointer (x64).
        while (handle != 0)
        {
            var ev = mpv_wait_event(handle,0);
            switch (Marshal.ReadInt32(ev))
            {
                case 0: return;
                case 8: loaded(); break;
                case 7:
                    var data = Marshal.ReadIntPtr(ev,16);
                    if (data != 0 && Marshal.ReadInt32(data) == 4) failed();
                    break;
            }
        }
    }
    public void Dispose()
    {
        if (handle != 0) mpv_terminate_destroy(handle);
        handle = 0;
    }
}
