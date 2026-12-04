using System.Windows.Markup;
using SignalSpotter.App.Localization;
using Wpf.Ui.Controls;

namespace SignalSpotter.App;

public partial class MainWindow : FluentWindow
{
    public MainWindow()
    {
        InitializeComponent();

        // XAML StringFormat uses the element's Language, not the thread culture: keep them in step
        // so numbers read "3,0" in Indonesian and "3.0" in English.
        ApplyLanguage();
        Loc.Instance.LanguageChanged += (_, _) => ApplyLanguage();
    }

    private void ApplyLanguage() => Language = XmlLanguage.GetLanguage(Loc.Instance.Culture.IetfLanguageTag);
}
