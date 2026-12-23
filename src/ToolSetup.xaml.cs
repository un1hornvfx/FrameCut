using System.ComponentModel;
using System.IO;
using Microsoft.Win32;
using System.Windows.Controls;
using System.Net.Http;
using System.Windows;
using System.Windows.Input;

namespace FrameCut;

public partial class ToolSetup : Window
{
    CancellationTokenSource? operation;
    readonly string? currentBin=FFmpegTools.Bin;
    readonly string? currentRoot;
    public ToolSetup(Window owner)
    {
        Owner=owner;
        Resources=owner.Resources;
        InitializeComponent();
        if (currentBin!=null)
        {
            currentRoot=Path.GetFileName(currentBin).Equals("bin",StringComparison.OrdinalIgnoreCase)
                ? Path.GetDirectoryName(currentBin) : currentBin;
            Detail.SetResourceReference(TextBlock.TextProperty,"Loc.LocationDetail");
            Footprint.SetResourceReference(TextBlock.TextProperty,"Loc.LocalSize");
            Notice.SetResourceReference(TextBlock.TextProperty,"Loc.KeepOriginal");
            Later.SetResourceReference(Button.ContentProperty,"Loc.Cancel");
        }
        SetFolder(currentRoot ?? FFmpegTools.PreferredHome());
    }

    void SetFolder(string root)
    {
        Folder.Text=root;
        Reset.Visibility=root.Equals(FFmpegTools.Home,StringComparison.OrdinalIgnoreCase)
            ? Visibility.Collapsed : Visibility.Visible;
        Problem.Visibility=Visibility.Collapsed;
        Headline.SetResourceReference(TextBlock.TextProperty,currentBin==null ? "Loc.SetupQuestion" : "Loc.LocationTitle");
        Install.SetResourceReference(Button.ContentProperty,currentBin==null ? "Loc.Install" : "Loc.Apply");
        Install.IsEnabled=!root.Equals(currentRoot,StringComparison.OrdinalIgnoreCase);
    }

    void ResetFolder(object sender,RoutedEventArgs e) => SetFolder(FFmpegTools.Home);

    void ChangeFolder(object sender,RoutedEventArgs e)
    {
        var initial=new DirectoryInfo(Folder.Text);
        while (!initial.Exists && initial.Parent!=null) initial=initial.Parent;
        var dialog=new OpenFolderDialog { Title=Tr("ChooseFolder"), InitialDirectory=initial.FullName };
        if (dialog.ShowDialog(this)!=true) return;
        if (dialog.FolderName.StartsWith(@"\\",StringComparison.Ordinal))
        {
            Problem.SetResourceReference(TextBlock.TextProperty,"Loc.LocalFolder");
            Problem.Visibility=Visibility.Visible;
            return;
        }
        SetFolder(FFmpegTools.Destination(dialog.FolderName));
    }

    async void Start(object sender,RoutedEventArgs e)
    {
        if (operation!=null) return;
        using var cancel=new CancellationTokenSource();
        operation=cancel;
        string destination=Folder.Text;
        Picker.IsEnabled=Change.IsEnabled=Reset.IsEnabled=false;
        Install.Visibility=Problem.Visibility=Visibility.Collapsed;
        Later.Content=Tr("Cancel");
        Headline.Text=Tr(currentBin==null ? "Installing" : "LocationTitle");
        Meter.Value=0;
        Step.Text=Tr("TestTools");
        Working.Visibility=Visibility.Visible;
        var progress=new Progress<(string label,double value)>(item=>
        {
            if (operation!=cancel || cancel.IsCancellationRequested) return;
            Step.Text=item.label;
            Meter.Value=item.value;
        });
        bool success=false;
        try
        {
            await Task.Run(()=>FFmpegTools.Install(progress,cancel.Token,destination,currentBin));
            success=true;
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        catch (Exception ex)
        {
            Headline.SetResourceReference(TextBlock.TextProperty,"Loc.InstallFailed");
            if (ex is HttpRequestException or OperationCanceledException)
                Problem.SetResourceReference(TextBlock.TextProperty,"Loc.DownloadError");
            else if (ex is UnauthorizedAccessException)
                Problem.SetResourceReference(TextBlock.TextProperty,"Loc.FolderDenied");
            else Problem.Text=ex.Message;
            Problem.Visibility=Visibility.Visible;
            Working.Visibility=Visibility.Collapsed;
            Install.Visibility=Visibility.Visible;
            Install.SetResourceReference(Button.ContentProperty,"Loc.Retry");
            Later.SetResourceReference(Button.ContentProperty,currentBin==null ? "Loc.Later" : "Loc.Cancel");
            Later.IsEnabled=true;
            return;
        }
        finally { operation=null; Picker.IsEnabled=Change.IsEnabled=Reset.IsEnabled=true; }
        DialogResult=success;
    }

    void OnClosing(object? sender,CancelEventArgs e)
    {
        if (operation==null) return;
        e.Cancel=true;
        Later.IsEnabled=false;
        Step.Text=Tr("Cancelling");
        operation.Cancel();
    }
    void Cancel(object sender,RoutedEventArgs e) => Close();
    void OnKey(object sender,KeyEventArgs e)
    {
        if (e.Key==Key.Escape) { e.Handled=true; Close(); }
    }
}
