using System.Windows;

namespace FrameCut;

public partial class Prompt : Window
{
    Prompt(Window owner, string text, bool confirm, string title)
    {
        Owner=owner;
        Resources=owner.Resources;
        InitializeComponent();
        Title=title;
        Width=title=="FrameCut" ? 490 : 580;
        MaxHeight=SystemParameters.WorkArea.Height*.92;
        Body.Text=text;
        Negative.Visibility=confirm ? Visibility.Visible : Visibility.Collapsed;
        Negative.IsDefault=confirm;
        Positive.IsDefault=!confirm;
        Positive.Content=Tr(confirm ? "Yes" : "Ok");
        Loaded+=(_,_) => (confirm ? Negative : Positive).Focus();
        PreviewKeyDown+=(_,e)=>{
            if (e.Key==System.Windows.Input.Key.Escape) { e.Handled=true; DialogResult=false; }
        };
    }

    void Accept(object sender,RoutedEventArgs e) => DialogResult=true;

    internal static bool Show(Window owner,string text,bool confirm=false,string title="FrameCut") =>
        new Prompt(owner,text,confirm,title).ShowDialog()==true;
}
