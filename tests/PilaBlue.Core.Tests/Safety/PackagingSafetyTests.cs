using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace PilaBlue.Core.Tests.Safety;

/// <summary>Guards the privacy promises: minimal capabilities, no network code, no certificates in the repo.</summary>
public partial class PackagingSafetyTests
{
    private static readonly string Root = FindRepoRoot();
    private static readonly string ManifestPath = Path.Combine(Root, "packaging", "Package.appxmanifest");
    private static readonly string[] AllowedCapabilities = ["runFullTrust", "bluetooth"];
    private static readonly string[] CertificatePatterns = ["*.pfx", "*.cer", "*.p12"];
    private static readonly string[] InternetCapabilities = ["internetClient", "internetClientServer", "privateNetworkClientServer"];

    [GeneratedRegex(@"\b(HttpClient|WebRequest|WebSocket|Socket|System\.Net\.Http)\b")]
    private static partial Regex NetworkApi();

    [Fact]
    public void Manifest_DeclaresOnlyAllowedCapabilities()
        => Assert.Equal(AllowedCapabilities.Order(), Capabilities().Order());

    [Fact]
    public void Manifest_HasNoInternetCapabilities()
        => Assert.DoesNotContain(Capabilities(), c => InternetCapabilities.Contains(c));

    [Fact]
    public void Source_UsesNoNetworkApis()
    {
        var offenders = SourceFiles(Path.Combine(Root, "src"), "*.cs")
            .Where(f => NetworkApi().IsMatch(File.ReadAllText(f)))
            .Select(f => Path.GetRelativePath(Root, f));
        Assert.Empty(offenders);
    }

    [Fact]
    public void Repo_ContainsNoCertificates()
    {
        var certs = CertificatePatterns
            .SelectMany(p => SourceFiles(Root, p))
            .Select(f => Path.GetRelativePath(Root, f));
        Assert.Empty(certs);
    }

    private static IEnumerable<string> Capabilities()
    {
        var doc = XDocument.Load(ManifestPath);
        var capabilities = doc.Root!.Elements().Single(e => e.Name.LocalName == "Capabilities");
        return capabilities.Elements().Select(e => (string?)e.Attribute("Name") ?? "");
    }

    /// <summary>Files under <paramref name="dir"/>, skipping build output, git data and scratch workspaces.</summary>
    private static IEnumerable<string> SourceFiles(string dir, string pattern)
        => Directory.EnumerateFiles(dir, pattern, SearchOption.AllDirectories)
            .Where(f => !Path.GetRelativePath(Root, f).Split(Path.DirectorySeparatorChar)
                .Any(part => part is "bin" or "obj" or ".git" or ".superpowers" or "artifacts" or "layout"));

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "PilaBlue.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repository root not found");
    }
}
