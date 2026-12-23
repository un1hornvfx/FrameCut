using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace FrameCut;

public partial class LanguageMenu : UserControl
{
    public LanguageMenu() => InitializeComponent();

    internal static void ApplyLanguage()
    {
        CultureInfo.CurrentUICulture=UiText.Culture;
        var app=Application.Current;
        foreach (var key in UiText.Keys) app.Resources["Loc."+key]=Tr(key);
        if (app.MainWindow is MainWindow main) main.RefreshLanguage();
    }

    void Open(object sender, RoutedEventArgs e)
    {
        Picker.ContextMenu.PlacementTarget=Picker;
        Picker.ContextMenu.IsOpen=true;
    }

    void MenuOpened(object sender, RoutedEventArgs e)
    {
        foreach (MenuItem item in Picker.ContextMenu.Items)
            item.IsChecked=((string)item.Tag=="ru")==UiText.Russian;
    }

    void SelectLanguage(object sender, RoutedEventArgs e)
    {
        ChooseLanguage((string)((MenuItem)sender).Tag=="ru");
        ApplyLanguage();
    }
}
