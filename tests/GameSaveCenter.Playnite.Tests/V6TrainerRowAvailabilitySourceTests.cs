using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class V6TrainerRowAvailabilitySourceTests
{
    [Fact]
    public void InstalledRowKeepsFileReadinessAndShowsDisabledToolApartFromManualLaunch()
    {
        var view = XDocument.Load(Path.Combine(TestRepositoryContext.Root, "src", "GameSaveCenter.Playnite", "Views", "TrainerCenterView.xaml"));
        XNamespace presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
        var installedList = Assert.Single(view.Descendants(presentation + "ListBox"), node => (string?)node.Attribute(xaml + "Name") == "TrainerToolsList");
        var itemTemplate = Assert.Single(installedList.Elements(presentation + "ListBox.ItemTemplate"));
        var state = Assert.Single(itemTemplate.Descendants(presentation + "TextBlock"), node => (string?)node.Attribute(xaml + "Name") == "TrainerRowRunMode");
        Assert.Contains(state.Parent!.Elements(presentation + "TextBlock"), node => (string?)node.Attribute("Text") == "{Binding FileStateDisplay}");

        var style = Assert.Single(Assert.Single(state.Elements(presentation + "TextBlock.Style")).Elements(presentation + "Style"));
        Assert.Equal("{Binding AutoStartDisplay, Mode=OneWay}", SetterValue(style, "Text"));
        var disabled = Assert.Single(style.Descendants(presentation + "DataTrigger"), node => (string?)node.Attribute("Binding") == "{Binding Enabled, Mode=OneWay}");
        Assert.Equal("False", (string?)disabled.Attribute("Value"));
        Assert.Equal("未启用", SetterValue(disabled, "Text"));
        var help = SetterValue(disabled, "AutomationProperties.HelpText");
        Assert.Contains("不会随游戏自动启动", help);
        Assert.Contains("文件可用时仍可手动启动", help);
        Assert.Equal(help, SetterValue(disabled, "ToolTip"));

        string SetterValue(XElement parent, string property) => (string)Assert.Single(parent.Elements(presentation + "Setter"), node => (string?)node.Attribute("Property") == property).Attribute("Value")!;
    }
}
