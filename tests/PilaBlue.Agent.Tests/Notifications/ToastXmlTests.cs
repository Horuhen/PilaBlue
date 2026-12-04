using System.Xml.Linq;
using PilaBlue.Agent.Notifications;

namespace PilaBlue.Agent.Tests.Notifications;

public class ToastXmlTests
{
    private static string[] Texts(string xml) => XDocument.Parse(xml).Descendants("text").Select(t => t.Value).ToArray();

    [Fact]
    public void ToastXml_EscapesDeviceName()
    {
        var xml = ToastXml.Build("<Mouse & \"Co\">", "battery's at 5% <low>");
        Assert.Equal(["<Mouse & \"Co\">", "battery's at 5% <low>"], Texts(xml));
    }

    [Fact]
    public void ToastXml_TruncatesLongText()
    {
        var xml = ToastXml.Build(new string('a', 500), "b");
        Assert.Equal(ToastXml.MaxFieldLength, Texts(xml)[0].Length);
    }

    [Fact]
    public void ToastXml_KeepsEmoji()
        => Assert.Equal("🎧 Auriculares", Texts(ToastXml.Build("🎧 Auriculares", "x"))[0]);

    [Fact]
    public void ToastXml_UsesGenericTemplate()
        => Assert.Equal("ToastGeneric", XDocument.Parse(ToastXml.Build("a", "b")).Descendants("binding").Single().Attribute("template")!.Value);

    [Fact]
    public void ToastXml_StripsControlCharacters()
        => Assert.Equal("ab", Texts(ToastXml.Build("a\u0001b", "x"))[0]);
}
