using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class SettingsPathFieldLayoutSourceTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    [Fact]
    public void SettingsPathRowsUseDemoAlignedLabelsAndPreserveInputSemantics()
    {
        var root = TestRepositoryContext.Root;
        var settingsPath = Path.Combine(root, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml");
        var tokensPath = Path.Combine(root, "src", "GameSaveCenter.Playnite", "Themes", "DesignTokens.xaml");
        var settings = XDocument.Load(settingsPath);
        var tokens = XDocument.Load(tokensPath);

        var columnWidth = tokens.Descendants(Presentation + "GridLength")
            .Single(element => (string?)element.Attribute(Xaml + "Key") == "GscSettingsFieldColumnWidth");
        Assert.Equal("112", columnWidth.Value.Trim());

        var labelStyle = tokens.Descendants(Presentation + "Style")
            .Single(element => (string?)element.Attribute(Xaml + "Key") == "GscSettingsFieldLabel");
        Assert.Equal("TextBlock", (string?)labelStyle.Attribute("TargetType"));
        AssertSetter(labelStyle, "FontFamily", "{DynamicResource GscUiFontFamily}");
        AssertSetter(labelStyle, "FontSize", "{DynamicResource GscCaptionFontSize}");
        AssertSetter(labelStyle, "FontWeight", "Medium");
        AssertSetter(labelStyle, "Foreground", "{DynamicResource GscSecondaryTextBrush}");
        AssertSetter(labelStyle, "TextWrapping", "Wrap");
        AssertSetter(labelStyle, "VerticalAlignment", "Center");

        var expectedLabels = new[] { "Worker", "Ludusavi", "存档目录", "Rclone", "云端目标", "媒体目录", "本地镜像", "镜像目录" };
        var expectedBindings = new Dictionary<string, string>
        {
            ["Worker"] = "WorkerExecutable",
            ["Ludusavi"] = "LudusaviExecutable",
            ["存档目录"] = "LudusaviBackupDirectory",
            ["Rclone"] = "RcloneExecutable",
            ["云端目标"] = "RcloneDestination",
            ["媒体目录"] = "MediaArchiveDirectory",
            ["镜像目录"] = "LocalMirrorPath"
        };

        var rows = settings.Descendants(Presentation + "Grid")
            .Select(grid => new
            {
                Grid = grid,
                Label = grid.Elements(Presentation + "TextBlock")
                    .FirstOrDefault(element => expectedLabels.Contains((string?)element.Attribute("Text")))
            })
            .Where(row => row.Label is not null)
            .ToArray();

        Assert.Equal(expectedLabels, rows.Select(row => (string?)row.Label!.Attribute("Text")));
        foreach (var row in rows)
        {
            Assert.Equal("{StaticResource GscSettingsFieldLabel}", (string?)row.Label!.Attribute("Style"));
            var definitions = row.Grid.Elements()
                .Single(element => element.Name.LocalName == "Grid.ColumnDefinitions")
                .Elements(Presentation + "ColumnDefinition")
                .ToArray();
            Assert.Equal(2, definitions.Length);
            Assert.Equal("{StaticResource GscSettingsFieldColumnWidth}", (string?)definitions[0].Attribute("Width"));
            Assert.Equal("*", (string?)definitions[1].Attribute("Width"));

            var label = (string)row.Label.Attribute("Text")!;
            if (label == "本地镜像")
            {
                var toggle = row.Grid.Elements(Presentation + "CheckBox").Single();
                Assert.Equal("{Binding EnableLocalMirror}", (string?)toggle.Attribute("IsChecked"));
                continue;
            }

            var input = row.Grid.Elements(Presentation + "TextBox").Single();
            Assert.Equal("{StaticResource GscWpfUiPathTextBox}", (string?)input.Attribute("Style"));
            Assert.StartsWith("{Binding " + expectedBindings[label] + ",", (string?)input.Attribute("Text"));
            var normalization = input.Attributes().Single(attribute => attribute.Name.LocalName.EndsWith(".Kind"));
            Assert.Equal(label == "云端目标" ? "RemoteTarget" : "Path", normalization.Value);
        }
    }

    private static void AssertSetter(XElement style, string property, string value)
    {
        var setter = style.Elements(Presentation + "Setter")
            .Single(element => (string?)element.Attribute("Property") == property);
        Assert.Equal(value, (string?)setter.Attribute("Value"));
    }
}
