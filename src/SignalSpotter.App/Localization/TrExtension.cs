using System.Windows.Data;
using System.Windows.Markup;

namespace SignalSpotter.App.Localization;

/// <summary>
/// <c>Text="{l:Tr Nav_Radar}"</c> — a live binding to a translated string that updates when the
/// language changes.
/// </summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TrExtension : MarkupExtension
{
    public TrExtension() { }

    public TrExtension(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]") { Source = Loc.Instance, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider);
}
