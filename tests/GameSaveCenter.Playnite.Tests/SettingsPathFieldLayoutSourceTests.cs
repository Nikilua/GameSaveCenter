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
    public void SettingsPathRowsStackDemoAlignedLabelsAboveFullWidthInputsAndPreserveSemantics()
    {
        var root = TestRepositoryContext.Root;
        var settingsPath = Path.Combine(root, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml");
        var tokensPath = Path.Combine(root, "src", "GameSaveCenter.Playnite", "Themes", "DesignTokens.xaml");
        var settings = XDocument.Load(settingsPath);
        var tokens = XDocument.Load(tokensPath);

        Assert.DoesNotContain(tokens.Descendants().Attributes(Xaml + "Key"), attribute => attribute.Value == "GscSettingsFieldColumnWidth");

        var labelStyle = tokens.Descendants(Presentation + "Style")
            .Single(element => (string?)element.Attribute(Xaml + "Key") == "GscSettingsFieldLabel");
        Assert.Equal("TextBlock", (string?)labelStyle.Attribute("TargetType"));
        AssertSetter(labelStyle, "FontFamily", "{DynamicResource GscUiFontFamily}");
        AssertSetter(labelStyle, "FontSize", "{DynamicResource GscCaptionFontSize}");
        AssertSetter(labelStyle, "FontWeight", "Medium");
        AssertSetter(labelStyle, "Foreground", "{DynamicResource GscSecondaryTextBrush}");
        AssertSetter(labelStyle, "TextWrapping", "Wrap");
        AssertSetter(labelStyle, "Margin", "0,0,0,5");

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

        var rows = settings.Descendants(Presentation + "StackPanel")
            .Select(panel => new
            {
                Panel = panel,
                Label = panel.Elements(Presentation + "TextBlock")
                    .FirstOrDefault(element => expectedLabels.Contains((string?)element.Attribute("Text")))
            })
            .Where(row => row.Label is not null)
            .ToArray();

        Assert.Equal(expectedLabels, rows.Select(row => (string?)row.Label!.Attribute("Text")));
        foreach (var row in rows)
        {
            Assert.Equal("{StaticResource GscSettingsFieldLabel}", (string?)row.Label!.Attribute("Style"));

            var label = (string)row.Label.Attribute("Text")!;
            if (label == "本地镜像")
            {
                Assert.Equal(2, row.Panel.Elements().Count());
                var toggle = row.Panel.Elements(Presentation + "CheckBox").Single();
                Assert.Equal("{Binding EnableLocalMirror}", (string?)toggle.Attribute("IsChecked"));
                continue;
            }

            Assert.Equal(2, row.Panel.Elements().Count());
            var input = row.Panel.Elements(Presentation + "TextBox").Single();
            Assert.Equal("{StaticResource GscWpfUiPathTextBox}", (string?)input.Attribute("Style"));
            Assert.StartsWith("{Binding " + expectedBindings[label] + ",", (string?)input.Attribute("Text"));
            Assert.Null(input.Attribute("Grid.Column"));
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
