using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Runtime.InteropServices;

namespace FrameCut;

static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            var app = new Application();
            LoadLanguage();
            LanguageMenu.ApplyLanguage();
            app.Run(new MainWindow(args.FirstOrDefault()));
        }
        catch (Exception error)
        {
            MessageBox.Show(error.GetBaseException().Message, "FrameCut", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}

public sealed class VideoHost : HwndHost
{
    [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern nint CreateWindowEx(int ex, string type, string title, int style, int x,int y,int width,int height,
        nint parent, nint menu, nint module, nint data);
    [DllImport("user32.dll")] static extern bool DestroyWindow(nint handle);
    protected override HandleRef BuildWindowCore(HandleRef parent)
    {
        // WS_CHILD | WS_VISIBLE | WS_DISABLED | WS_CLIPCHILDREN | WS_CLIPSIBLINGS | SS_BLACKRECT
        var view = CreateWindowEx(0,"static","",0x5E000004,0,0,1,1,parent.Handle,0,0,0);
        if (view == 0) throw new System.ComponentModel.Win32Exception();
        return new HandleRef(this,view);
    }
    protected override void DestroyWindowCore(HandleRef hwnd) => DestroyWindow(hwnd.Handle);
}
