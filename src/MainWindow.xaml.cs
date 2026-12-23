using Microsoft.Win32;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Diagnostics;

namespace FrameCut;

public partial class MainWindow : Window
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(nint hwnd, int name, ref int value, int size);

    readonly DispatcherTimer timer = new() { Interval=TimeSpan.FromMilliseconds(30) };
    EditList edits = new();
    Clip[] saved = [];
    Mpv? player;
    Media? source;
    CancellationTokenSource? images, exporting, probing, indexing;
    double position, restoreTime, oldVolume = 75;
    double? mark;
    bool loading, previewing, probingFile, fullscreen, closed, atEnd, checkingTools;
    long waiting, noticeUntil;
    int selected = -1;
    WindowState lastState;
    readonly Geometry playGlyph = Geometry.Parse("M0 0 L15 9 0 18 Z");
    readonly Geometry pauseGlyph = Geometry.Parse("M0 0 H5 V18 H0 Z M9 0 H14 V18 H9 Z");
    bool Ready => player != null && source != null && !loading && !probingFile && exporting == null;
    bool Dirty => !edits.Items.SequenceEqual(saved) || mark.HasValue;
    Brush ColorOf(string name) => (Brush)FindResource(name);
    static Visibility ShowIf(bool show) => show ? Visibility.Visible : Visibility.Collapsed;

    public MainWindow(string? path)
    {
        InitializeComponent();
        Width = Math.Min(Width,SystemParameters.WorkArea.Width*.95);
        Height = Math.Min(Height,SystemParameters.WorkArea.Height*.95);
        SourceInitialized += (_,_) => {
            int dark=1;
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle,20,ref dark,4);
        };
        Loaded += async (_,_) => {
            if (path != null) await OpenFile(Path.GetFullPath(path));
            else await RequireTools();
        };
        Strip.Jump += t => Seek(t);
        Strip.SaveRange += (c,index) => Add(c,index);
        Strip.ViewChanged += RefreshImages;
        timer.Tick += Tick;
        timer.Start();
    }

    void Alert(string text) => Prompt.Show(this,text);
    async void ToolsClick(object sender,RoutedEventArgs e)
    {
        if (!probingFile && source==null) await RequireTools(configure:true);
    }
    async Task<bool> RequireTools(bool configure=false)
    {
        if (closed || checkingTools) return false;
        checkingTools=true;
        OpenHero.IsEnabled=OpenTop.IsEnabled=false;
        try
        {
            bool available=await Task.Run(()=>FFmpegTools.Locate());
            return !closed && ((available && !configure) || new ToolSetup(this).ShowDialog()==true);
        }
        catch (Exception ex)
        {
            if (!closed) Alert(Tr("CheckFailed")+"\n"+ex.GetBaseException().Message);
            return false;
        }
        finally
        {
            checkingTools=false;
            OpenHero.IsEnabled=OpenTop.IsEnabled=true;
        }
    }
    bool Discard() => !Dirty || Prompt.Show(this,Tr("Discard"),confirm:true);
    void OpenClick(object sender,RoutedEventArgs e)
    {
        if (exporting != null || probingFile || loading || checkingTools) return;
        if (player != null) player.Paused = true;
        var dialog = new OpenFileDialog
        {
            Title=Tr("OpenVideo"),
            Filter=Tr("VideoFiles")+"|*.mp4;*.m4v;*.mov;*.mkv;*.avi;*.webm;*.ts;*.mts;*.m2ts;*.mpg;*.mpeg;*.wmv;*.flv;*.3gp;*.mxf;*.ogv|"+Tr("AllFiles")+"|*.*"
        };
        if (dialog.ShowDialog(this)==true) _ = OpenFile(dialog.FileName);
    }
    void FileOver(object sender,DragEventArgs e)
    {
        e.Effects = !checkingTools && !probingFile && !loading && exporting == null && e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled=true;
    }
    async void FileDropped(object sender,DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] {Length:>0} paths) await OpenFile(paths[0]);
    }

    async Task OpenFile(string path)
    {
        if (probingFile || loading || exporting != null || checkingTools || !Discard()) return;
        if (fullscreen) ToggleFull();
        if (player != null) player.Paused=true;
        if (!await RequireTools()) return;
        probingFile=true;
        OpenHero.IsEnabled=OpenTop.IsEnabled=false;
        Cursor=Cursors.Wait;
        probing = new CancellationTokenSource(TimeSpan.FromSeconds(35));
        try
        {
            var media=await Engine.Probe(path,probing.Token);
            if (closed) return;
            Welcome.Visibility=Visibility.Collapsed;
            OpenTop.Visibility=FileInfo.Visibility=Save.Visibility=Editor.Visibility=Deck.Visibility=Visibility.Visible;
            UpdateLayout();
            player ??= new Mpv(Host.Handle);
            source=media;
            SilentExport.IsChecked=!media.Audio;
            player.Volume(Volume.Value);
            edits = new();
            saved=[];
            selected=-1;
            mark=null;
            previewing=atEnd=false;
            position=restoreTime=0;
            waiting=noticeUntil=0;
            FileName.Text=Path.GetFileName(path);
            FileName.ToolTip=path;
            Title=FileName.Text+"  ·  FrameCut";
            UpdateDetails();
            Strip.Reset(media);
            IndexMedia(media);
            SetTime(0);
            Reload(false,0);
        }
        catch(Exception ex)
        {
            if (!closed)
            {
                if (source==null) ResetView();
                Alert(ex is OperationCanceledException ? Tr("Slow") : ex.GetBaseException().Message);
            }
        }
        finally
        {
            probingFile=false;
            probing.Dispose();
            probing=null;
            Cursor=null;
            OpenHero.IsEnabled=OpenTop.IsEnabled=true;
            Refresh();
        }
    }
    void UpdateDetails()
    {
        if (source is not {} media) return;
        Details.Text=$"{media.Width} × {media.Height}   ·   "+Tr("Rate",media.Fps)
            + (media.Audio ? "" : "   ·   "+Tr("Silent"));
    }

    internal void RefreshLanguage()
    {
        UpdateDetails();
        if (exporting!=null) Percent.Text=Tr("SavingPercent",Progress.Value);
        ZoomLabel.Content=Strip.Zoom.ToString(Strip.Zoom<10 ? "0.#" : "0",UiText.Culture)+"×";
        Refresh();
    }

    void ResetView()
    {
        images?.Cancel();
        indexing?.Cancel();
        source=null; edits=new(); saved=[]; mark=null;
        loading=previewing=false;
        if (fullscreen) ToggleFull();
        Welcome.Visibility=Visibility.Visible;
        OpenTop.Visibility=FileInfo.Visibility=Save.Visibility=Editor.Visibility=Deck.Visibility=Visibility.Collapsed;
        Title="FrameCut";
    }
    async void IndexMedia(Media media)
    {
        indexing?.Cancel();
        using var task = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        indexing = task;
        try { await Engine.IndexFrames(media,task.Token); }
        catch (Exception ex) { Debug.WriteLine(ex); }
        finally { if (indexing==task) indexing=null; }
    }
    void Reload(bool preview, double time)
    {
        if (source == null || player == null) return;
        loading=true;
        previewing=preview;
        restoreTime=time;
        atEnd=false;
        player.Load(source.Path,preview ? edits.Items : null);
        Refresh();
    }
    void LoadedVideo()
    {
        loading=false;
        if (previewing)
        {
            player!.Paused=false;
            selected=0;
            SetTime(0);
        }
        else if (restoreTime>0) Seek(restoreTime);
        Refresh();
    }
    void LoadFailed()
    {
        if (previewing)
        {
            Reload(false,restoreTime);
            Alert(Tr("PreviewFailed"));
        }
        else
        {
            ResetView();
            Alert(Tr("PlayFailed"));
        }
    }

    async void RefreshImages()
    {
        if (source == null) return;
        ZoomLabel.Content=Strip.Zoom.ToString(Strip.Zoom<10 ? "0.#" : "0",UiText.Culture)+"×";
        images?.Cancel(); images?.Dispose();
        images = new CancellationTokenSource();
        var token=images.Token;
        var media=source;
        var cells=Strip.Images;
        double start=Strip.Offset, step=Strip.Span/Timeline.Tiles;
        try
        {
            await Task.Delay(170,token);
            await Parallel.ForEachAsync(Enumerable.Range(0,Timeline.Tiles),
                new ParallelOptions{MaxDegreeOfParallelism=2,CancellationToken=token},async (i,ct) =>
            {
                try
                {
                    byte[] data=await Engine.Thumbnail(media,start+(i+.25)*step,ct);
                    if (data.Length==0 || token.IsCancellationRequested) return;
                    var img=new BitmapImage();
                    using var stream=new MemoryStream(data);
                    img.BeginInit();
                    img.CacheOption=BitmapCacheOption.OnLoad;
                    img.StreamSource=stream;
                    img.EndInit(); img.Freeze();
                    await Dispatcher.InvokeAsync(() => {
                        if (token.IsCancellationRequested) return;
                        cells[i]=img; Strip.InvalidateVisual();
                    });
                }
                catch (Exception) when (!ct.IsCancellationRequested) { /* Thumbnails are optional. */ }
            });
        }
        catch(OperationCanceledException) { }
    }

    void Tick(object? sender, EventArgs e)
    {
        if (player == null || source == null || closed) return;
        player.Pump(LoadedVideo,LoadFailed);
        if (loading || source == null || closed) return;
        bool paused = player.Paused;
        PlayIcon.Data=paused ? playGlyph : pauseGlyph;
        PlayIcon.Margin=paused ? new Thickness(3,0,0,0) : new Thickness(0);
        if (noticeUntil > 0 && Environment.TickCount64 >= noticeUntil) UpdateHint();
        if (Environment.TickCount64 < waiting || player.Seeking || Strip.IsMouseCaptured) return;
        if (player.Ended)
        {
            if (previewing) { Reload(false,restoreTime); return; }
            atEnd=true;
        }
        var t = atEnd ? source.Duration : player.Position;
        if (Math.Abs(t-position) > .000001) SetTime(t);
    }

    void SetTime(double t)
    {
        if (source==null) return;
        double duration=previewing ? edits.Total : source.Duration;
        position=Math.Clamp(t,0,duration);
        Clock.Text=Stamp.Text(position);
        Duration.Text=" / "+Stamp.Text(duration);
        double original=position;
        if (previewing)
        {
            var (time,index) = edits.FromPreview(position);
            original=time;
            if (index!=selected) { selected=index; DrawCards(); }
        }
        Strip.Active=selected;
        Strip.SetPosition(original);
    }

    void Seek(double t)
    {
        if (!Ready) return;
        if (previewing) { Reload(false,t); return; }
        player!.Paused=true;
        atEnd=t>=source!.Duration-.000001;
        SetTime(t);
        player.Seek(atEnd ? Math.Max(0,source.Duration-.5/source.Fps) : position);
        waiting=Environment.TickCount64+65;
    }
    void PlayClick(object? sender,RoutedEventArgs? e)
    {
        if (!Ready) return;
        if (atEnd || player!.Ended) { Seek(0); player!.Paused=false; }
        else player.Paused=!player.Paused;
    }
    void ScreenClick(object sender,MouseButtonEventArgs e)
    {
        if (e.ClickCount==2) ToggleFull();
        else PlayClick(null,null);
    }
    void Step(int direction)
    {
        if (!Ready) return;
        player!.Paused=true;
        if (atEnd)
        {
            if (direction < 0) Seek(Math.Max(0,source!.Duration-1/source.Fps));
            return;
        }
        if (direction<0 && position < .000001) return;
        player.Command(direction<0 ? "frame-back-step" : "frame-step");
        waiting=Environment.TickCount64+30;
    }
    void Previous(object sender,RoutedEventArgs e) => Step(-1);
    void Next(object sender,RoutedEventArgs e) => Step(1);

    double Current()
    {
        if (!atEnd && !player!.Seeking && Environment.TickCount64 >= waiting) SetTime(player.Position);
        return position;
    }
    void InClick(object? sender,RoutedEventArgs? e)
    {
        if (!Ready || previewing) return;
        double time=Current();
        if (time >= source!.Duration) { Notice(Tr("FirstFrame")); return; }
        mark=time;
        Refresh();
    }
    void OutClick(object? sender,RoutedEventArgs? e)
    {
        if (!Ready || previewing) return;
        double end=Current();
        double start=mark ?? edits.Items.LastOrDefault(c=>c.End <= end).End;
        if (end <= start+.000001) { Notice(Tr("EndAfter")); return; }
        Add(new Clip(start,end),-1);
    }
    void Add(Clip clip,int index)
    {
        if (!Ready || previewing) return;
        int count=edits.Items.Length;
        selected=edits.Add(clip,index);
        mark=null;
        Refresh();
        if (edits.Items.Length < count+(index<0?1:0)) Notice(Tr("Merged"));
    }
    void Adjust(bool end)
    {
        if (!Ready || previewing || selected < 0) return;
        var c=edits.Items[selected];
        double t=Current();
        var next=end?new Clip(c.Start,t):new Clip(t,c.End);
        if (next.Length > .000001) Add(next,selected);
        else Notice(Tr("EndAfter"));
    }

    void Remove(int index)
    {
        if (!Ready || previewing || index < 0) return;
        edits.Remove(index);
        selected=Math.Min(index,edits.Items.Length-1);
        Refresh();
    }
    void UndoClick(object? sender,RoutedEventArgs? e)
    {
        if (!Ready || previewing) return;
        if (mark.HasValue) mark=null;
        else edits.Undo();
        selected=Math.Min(selected,edits.Items.Length-1);
        Refresh();
    }
    void RedoClick(object? sender,RoutedEventArgs? e)
    {
        if (!Ready || previewing) return;
        edits.Redo();
        selected=Math.Min(selected,edits.Items.Length-1);
        Refresh();
    }

    void PreviewClick(object? sender,RoutedEventArgs? e)
    {
        if (!Ready || edits.Items.Length==0 || mark.HasValue) return;
        Reload(!previewing,previewing ? restoreTime : position);
    }
    void ZoomOut(object sender,RoutedEventArgs e) => Strip.ZoomBy(.5);
    void ZoomIn(object sender,RoutedEventArgs e) => Strip.ZoomBy(2);
    void ZoomReset(object sender,RoutedEventArgs e) => Strip.ZoomBy(0);
    void VolumeChanged(object sender,RoutedPropertyChangedEventArgs<double> e)
    {
        if (Speaker == null) return;
        player?.Volume(e.NewValue);
        Speaker.Data=Geometry.Parse(e.NewValue<=0 ? "M1 6 H5 L10 2 V16 L5 12 H1 Z M14 6 L20 12 M14 12 L20 6" :
            "M1 6 H5 L10 2 V16 L5 12 H1 Z M14 5 Q18 9 14 13 M17 2 Q24 9 17 16");
    }
    void MuteClick(object? sender,RoutedEventArgs? e)
    {
        if (Volume.Value>0) { oldVolume=Volume.Value; Volume.Value=0; }
        else Volume.Value=oldVolume;
    }

    void UpdateHint()
    {
        noticeUntil=0;
        Hint.Foreground=ColorOf(mark.HasValue ? "Mint":"Dim");
        Hint.Text=previewing ? Tr("Previewing") :
            mark.HasValue ? Tr("MarkHint",Stamp.Text(mark.Value)) :
            edits.Items.Length>0 ? Tr("DragEdges") :
            Tr("DragSelect");
    }
    void Notice(string text)
    {
        Hint.Foreground=Brushes.Wheat;
        Hint.Text=text;
        noticeUntil=Environment.TickCount64+3200;
    }

    void Refresh()
    {
        if (source == null) return;
        bool edit=Ready && !previewing;
        Strip.Ranges=edits.Items;
        Strip.Active=selected;
        Strip.Pending=mark;
        Strip.IsEnabled=edit;
        Strip.InvalidateVisual();
        OpenTop.IsEnabled=!loading && exporting==null && !probingFile;
        Undo.IsEnabled=edit && (edits.CanUndo || mark.HasValue);
        Redo.IsEnabled=edit && edits.CanRedo;
        In.IsEnabled=Out.IsEnabled=edit;
        In.Background=mark.HasValue ? new SolidColorBrush(Color.FromRgb(30,92,75)) : (Brush)new BrushConverter().ConvertFrom("#272D36")!;
        Save.IsEnabled=edit && !mark.HasValue && edits.Items.Length>0;
        SilentExport.IsEnabled=source.Audio && exporting==null && !probingFile;
        Preview.IsEnabled=Ready && !mark.HasValue && edits.Items.Length>0;
        PreviewLabel.Text=previewing ? Tr("Back") : Tr("Preview");
        PreviewGlyph.Data=Geometry.Parse(previewing ? "M0 0 H12 V12 H0 Z" : "M0 0 L11 7 L0 14 Z");
        Count.Text=edits.Items.Length.ToString();
        Total.Text=Stamp.Text(edits.Total);
        NoClips.Visibility=ShowIf(edits.Items.Length==0);
        Controls.IsEnabled=exporting==null;
        DrawCards();
        UpdateHint();
    }
    void DrawCards()
    {
        Cards.Children.Clear();
        for (int i=0;i<edits.Items.Length;i++)
        {
            var clip=edits.Items[i];
            int index=i;
            bool active=index==selected;
            Brush tint=active?ColorOf("Mint"):ColorOf("Dim");
            var card=new Border
            {
                Background=new SolidColorBrush(active ? Color.FromRgb(28,56,52) : Color.FromRgb(35,40,49)),
                BorderBrush=active?new SolidColorBrush(Color.FromRgb(55,126,105)):Brushes.Transparent,
                BorderThickness=new Thickness(1), CornerRadius=new CornerRadius(8), Padding=new Thickness(10,9,5,9),
                Margin=new Thickness(0,0,2,7),Cursor=Cursors.Hand
            };
            var row=new DockPanel();
            var delete=new Button
            {
                Content="×",Style=(Style)FindResource("Quiet"), ToolTip=Tr("RemoveClip"),
                Width=26,Height=30,FontSize=19,FontWeight=FontWeights.Normal,IsEnabled=Ready&&!previewing
            };
            delete.Click+=(_,_)=>Remove(index);
            DockPanel.SetDock(delete,Dock.Right);
            row.Children.Add(delete);
            var stack=new StackPanel();
            var info=new DockPanel();
            info.Children.Add(new TextBlock{Text=Tr("ClipNumber",index+1),Foreground=tint,FontWeight=FontWeights.SemiBold,FontSize=13});
            info.Children.Add(new TextBlock{Text=Stamp.Text(clip.Length),Style=(Style)FindResource("Code"),FontSize=13,
                Foreground=tint,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,0,6,0)});
            stack.Children.Add(info);
            var times=new TextBlock{Text=Stamp.Text(clip.Start)+"  →  "+Stamp.Text(clip.End),Style=(Style)FindResource("Code"),FontSize=13};
            stack.Children.Add(new Viewbox{Child=times,StretchDirection=StretchDirection.DownOnly,
                HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,6,0,1)});
            stack.ToolTip=Tr("ClipTip");
            stack.Background=Brushes.Transparent;
            stack.MouseLeftButtonDown+=(_,_)=>{
                if (!Ready || previewing) return;
                selected=index;
                Seek(clip.Start);
                DrawCards();
            };
            row.Children.Add(stack);
            card.Child=row;
            Cards.Children.Add(card);
        }
        if (selected>=0 && selected<Cards.Children.Count)
            ((FrameworkElement)Cards.Children[selected]).BringIntoView();
    }

    async void SaveClick(object? sender,RoutedEventArgs? e)
    {
        if (!Save.IsEnabled || !Ready || previewing || edits.Items.Length==0) return;
        player!.Paused=true;
        if (fullscreen) ToggleFull();
        if (!await RequireTools() || !Save.IsEnabled || !Ready) return;
        string root=Path.GetDirectoryName(source!.Path)!;
        string stem=Path.GetFileNameWithoutExtension(source.Path)+Tr("Suffix");
        string name=stem+".mp4";
        for(int i=2;File.Exists(Path.Combine(root,name));i++) name=$"{stem} ({i}).mp4";
        var dialog=new SaveFileDialog { Filter=Tr("Mp4")+"|*.mp4",DefaultExt=".mp4",AddExtension=true,
            FileName=name,InitialDirectory=root,Title=Tr("SaveTitle"),OverwritePrompt=false };
        while (true)
        {
            if (dialog.ShowDialog(this)!=true) return;
            if (File.Exists(dialog.FileName)) { Alert(Tr("NameInUse")); continue; }
            if (!dialog.FileName.EndsWith(".mp4",StringComparison.OrdinalIgnoreCase)) { Alert(Tr("Extension")); continue; }
            break;
        }
        exporting=new CancellationTokenSource();
        Progress.Value=0;
        Percent.Text=Tr("Saving");
        Saving.Visibility=Visibility.Visible;
        Refresh();
        var status=new Progress<double>(v=>{ Progress.Value=v; Percent.Text=Tr("SavingPercent",v); });
        string? result=null;
        try
        {
            await Engine.Export(source,edits.Items,dialog.FileName,status,exporting.Token,
                omitAudio: SilentExport.IsChecked==true);
            saved=edits.Items;
            result=dialog.FileName;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Alert(Tr("SaveError")+"\n\n"+ex.Message); }
        finally
        {
            exporting.Dispose(); exporting=null;
            Saving.Visibility=Visibility.Collapsed;
            Refresh();
        }
        if (result != null)
        {
            if (Prompt.Show(this,Tr("Saved",result),confirm:true))
            {
                try { Process.Start("explorer.exe","/select,\""+result+"\""); }
                catch(Exception) { Alert(result); }
            }
        }
    }
    void CancelClick(object sender,RoutedEventArgs e) => exporting?.Cancel();
    void FullClick(object sender,RoutedEventArgs e) => ToggleFull();
    void ToggleFull()
    {
        if (source==null && !fullscreen || exporting!=null) return;
        fullscreen=!fullscreen;
        if (fullscreen)
        {
            lastState=WindowState;
            WindowState=WindowState.Normal;
            WindowStyle=WindowStyle.None;
            ResizeMode=ResizeMode.NoResize;
            WindowState=WindowState.Maximized;
        }
        else
        {
            WindowState=WindowState.Normal;
            WindowStyle=WindowStyle.SingleBorderWindow;
            ResizeMode=ResizeMode.CanResize;
            WindowState=lastState;
        }
        Header.Visibility=Sidebar.Visibility=Deck.Visibility=ShowIf(!fullscreen);
        Root.Margin=fullscreen ? new Thickness(0) : new Thickness(20,0,20,18);
    }
    void Keys(object sender,KeyEventArgs e)
    {
        if (e.Key==Key.F1) { HelpClick(sender,e); e.Handled=true; return; }
        if (Keyboard.Modifiers==ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.O: OpenClick(sender,e); break;
                case Key.S: SaveClick(sender,e); break;
                case Key.Z: UndoClick(sender,e); break;
                case Key.Y: RedoClick(sender,e); break;
                default:return;
            }
            e.Handled=true; return;
        }
        if (!Ready || (Keyboard.Modifiers & ~ModifierKeys.Shift)!=0) return;
        bool shift=Keyboard.Modifiers==ModifierKeys.Shift;
        if (e.IsRepeat && e.Key!=Key.Left && e.Key!=Key.Right) return;
        switch(e.Key)
        {
            case Key.Escape:
                if (fullscreen) ToggleFull();
                else if (previewing) PreviewClick(sender,e);
                else if (Strip.IsMouseCaptured) Strip.ReleaseMouseCapture();
                else { mark=null; Refresh(); }
                break;
            case Key.Space: PlayClick(sender,e); break;
            case Key.P: PreviewClick(sender,e); break;
            case Key.M: MuteClick(sender,e); break;
            case Key.F: case Key.F11: ToggleFull(); break;
            case Key.Left: case Key.Right:
                int sign = e.Key==Key.Left ? -1:1;
                if (shift && !previewing) Seek(Math.Clamp(position+sign*5,0,source!.Duration));
                else Step(sign);
                break;
            case Key.Home: Seek(0); break;
            case Key.End: Seek(source!.Duration); break;
            case Key.I: if(shift) Adjust(false); else InClick(sender,e); break;
            case Key.O: if(shift) Adjust(true); else OutClick(sender,e); break;
            case Key.Delete: Remove(selected); break;
            default: return;
        }
        e.Handled=true;
    }
    void HelpClick(object sender,RoutedEventArgs e)
    {
        if (player!=null) player.Paused=true;
        Prompt.Show(this,Tr("HelpText"),title:Tr("Help"));
    }
    void ClosingWindow(object? sender,CancelEventArgs e)
    {
        if (exporting!=null)
        {
            e.Cancel=true;
            Alert(Tr("StillSaving"));
            return;
        }
        if (!Discard()) { e.Cancel=true; return; }
        closed=true;
        timer.Stop();
        images?.Cancel(); probing?.Cancel(); indexing?.Cancel();
        player?.Dispose();
        player=null;
    }
}
