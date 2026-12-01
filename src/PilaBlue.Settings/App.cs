using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.XamlTypeInfo;

namespace PilaBlue.Settings;

/// <summary>
/// The panel is built in code (no XAML files), so the app supplies the WinUI controls'
/// type metadata itself; without it, controls such as NumberBox fail to load.
/// </summary>
public sealed partial class App : Application, IXamlMetadataProvider
{
    private readonly XamlControlsXamlMetaDataProvider metadata = new();
    private readonly string[] launchArgs;
    private MainWindow? window;

    public App(string[] args) => launchArgs = args;

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Resources.MergedDictionaries.Add(new XamlControlsResources());
        window = new MainWindow(Core.Geometry.RectI.ParseArgument(ArgAfter("--anchor")));
        window.Activate();
    }

    public IXamlType GetXamlType(Type type) => metadata.GetXamlType(type);

    public IXamlType GetXamlType(string fullName) => metadata.GetXamlType(fullName);

    public XmlnsDefinition[] GetXmlnsDefinitions() => metadata.GetXmlnsDefinitions();

    private string? ArgAfter(string name)
    {
        int i = Array.IndexOf(launchArgs, name);
        return i >= 0 && i + 1 < launchArgs.Length ? launchArgs[i + 1] : null;
    }
}
