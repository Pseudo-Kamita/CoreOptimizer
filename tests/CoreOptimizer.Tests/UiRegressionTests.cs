using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace CoreOptimizer.Tests;

public sealed class UiRegressionTests
{
    private static readonly XNamespace WpfNs = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace XamlNs = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "CoreOptimizer.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate CoreOptimizer.sln from test base directory.");
    }

    [Fact]
    public void ImplicitTextBlockStyleDoesNotOverrideForegroundAndButtonsPropagateIt()
    {
        string root = FindRepoRoot();
        var themeDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "Resources", "Theme.xaml"));

        XElement implicitTextBlock = themeDoc.Descendants(WpfNs + "Style")
            .Single(s => s.Attribute(XamlNs + "Key") is null && (string?)s.Attribute("TargetType") == "TextBlock");

        bool hasForegroundSetter = implicitTextBlock.Elements(WpfNs + "Setter")
            .Any(setter => string.Equals((string?)setter.Attribute("Property"), "Foreground", StringComparison.Ordinal));
        Assert.False(hasForegroundSetter, "Implicit TextBlock style must not hardcode Foreground so button/pill Foreground inheritance works.");

        foreach (string styleKey in new[] { "BaseButtonStyle", "PrimaryButtonStyle", "ApplyChangeButtonStyle", "DangerButtonStyle", "NavTabStyle", "OptionPillStyle", "BylineBadgeButtonStyle" })
        {
            XElement style = themeDoc.Descendants(WpfNs + "Style")
                .Single(s => (string?)s.Attribute(XamlNs + "Key") == styleKey);
            XElement presenter = style.Descendants(WpfNs + "ContentPresenter").First();
            Assert.Equal("{TemplateBinding Foreground}", (string?)presenter.Attribute("TextElement.Foreground"));
        }

        foreach (string windowRelPath in new[]
        {
            Path.Combine("src", "CoreOptimizer.App", "MainWindow.xaml"),
            Path.Combine("src", "CoreOptimizer.App", "Views", "AdvancedCoreDialog.xaml"),
            Path.Combine("src", "CoreOptimizer.App", "Views", "HomogeneousCpuNoticeDialog.xaml"),
        })
        {
            var winDoc = XDocument.Load(Path.Combine(root, windowRelPath));
            Assert.Equal("{DynamicResource BrushTextPrimary}", (string?)winDoc.Root?.Attribute("Foreground"));
        }
    }

    [Fact]
    public void AdaptiveTextBoxAvoidsDoublePaddingOnOuterBorder()
    {
        string root = FindRepoRoot();
        var themeDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "Resources", "Theme.xaml"));

        XElement textBoxStyle = themeDoc.Descendants(WpfNs + "Style")
            .Single(s => (string?)s.Attribute(XamlNs + "Key") == "AdaptiveTextBoxStyle");

        XElement? verticalAlignSetter = textBoxStyle.Elements(WpfNs + "Setter")
            .FirstOrDefault(s => (string?)s.Attribute("Property") == "VerticalContentAlignment");
        Assert.Equal("Center", (string?)verticalAlignSetter?.Attribute("Value"));

        XElement outerBorder = textBoxStyle.Descendants(WpfNs + "Border")
            .Single(b => (string?)b.Attribute(XamlNs + "Name") == "Bd");
        Assert.Null(outerBorder.Attribute("Padding"));

        XElement contentHost = textBoxStyle.Descendants(WpfNs + "ScrollViewer")
            .Single(sv => (string?)sv.Attribute(XamlNs + "Name") == "PART_ContentHost");
        Assert.Equal("0", (string?)contentHost.Attribute("Margin"));
        Assert.Equal("Center", (string?)contentHost.Attribute("VerticalAlignment"));
    }

    [Fact]
    public void ComboBoxesUseLabeledOptionTemplateInsteadOfDisplayMemberPath()
    {
        string root = FindRepoRoot();
        var themeDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "Resources", "Theme.xaml"));
        var mainDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "MainWindow.xaml"));

        XElement comboItemStyle = themeDoc.Descendants(WpfNs + "Style")
            .Single(s => (string?)s.Attribute(XamlNs + "Key") == "AdaptiveComboBoxItemStyle");
        Assert.Contains(
            comboItemStyle.Elements(WpfNs + "Setter"),
            s => (string?)s.Attribute("Property") == "FocusVisualStyle" && (string?)s.Attribute("Value") == "{x:Null}");

        XElement comboStyle = themeDoc.Descendants(WpfNs + "Style")
            .Single(s => (string?)s.Attribute(XamlNs + "Key") == "AdaptiveComboBoxStyle");
        XElement comboPresenter = comboStyle.Descendants(WpfNs + "ContentPresenter").First();
        Assert.Equal("{TemplateBinding SelectionBoxItemTemplate}", (string?)comboPresenter.Attribute("ContentTemplate"));
        Assert.Equal("{TemplateBinding ItemTemplateSelector}", (string?)comboPresenter.Attribute("ContentTemplateSelector"));

        XElement? template = mainDoc.Descendants(WpfNs + "DataTemplate")
            .FirstOrDefault(dt => (string?)dt.Attribute(XamlNs + "Key") == "LabeledOptionTemplate");
        Assert.NotNull(template);

        var comboBoxes = mainDoc.Descendants(WpfNs + "ComboBox").ToList();
        Assert.Equal(3, comboBoxes.Count);
        foreach (XElement combo in comboBoxes)
        {
            Assert.Null(combo.Attribute("DisplayMemberPath"));
            Assert.Equal("{StaticResource LabeledOptionTemplate}", (string?)combo.Attribute("ItemTemplate"));
        }

        string itemViewModelsText = File.ReadAllText(Path.Combine(root, "src", "CoreOptimizer.App", "ViewModels", "ItemViewModels.cs"));
        Assert.Equal(2, itemViewModelsText.Split("public override string ToString() => Label;", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    public void LightThemeUsesSofterAccentBlueWithWhiteForeground()
    {
        string root = FindRepoRoot();
        var lightDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "Resources", "Colors.Light.xaml"));

        var brushes = lightDoc.Descendants(WpfNs + "SolidColorBrush")
            .ToDictionary(b => (string)b.Attribute(XamlNs + "Key")!, b => (string)b.Attribute("Color")!);

        Assert.Equal("#2B74D8", brushes["BrushAccent"]);
        Assert.Equal("#1E5FC2", brushes["BrushAccentHover"]);
        Assert.Equal("#FFFFFF", brushes["BrushAccentForeground"]);
        Assert.Equal("#1D5BB8", brushes["BrushAccentText"]);
    }

    [Fact]
    public void SettingsAndDeveloperScrollViewersAddRightMarginWhenScrollbarVisible()
    {
        string root = FindRepoRoot();
        var themeDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "Resources", "Theme.xaml"));
        var mainDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "MainWindow.xaml"));

        XElement scrollStyle = themeDoc.Descendants(WpfNs + "Style")
            .Single(s => (string?)s.Attribute(XamlNs + "Key") == "AdaptiveScrollViewerStyle");
        XElement visibleTrigger = scrollStyle.Descendants(WpfNs + "Trigger")
            .Single(t => (string?)t.Attribute("Property") == "ComputedVerticalScrollBarVisibility" && (string?)t.Attribute("Value") == "Visible");
        Assert.Contains(
            visibleTrigger.Elements(WpfNs + "Setter"),
            s => (string?)s.Attribute("Property") == "Padding" && (string?)s.Attribute("Value") == "0,0,12,0");

        var tabScrollViewers = mainDoc.Descendants(WpfNs + "ScrollViewer")
            .Where(sv =>
            {
                string vis = (string?)sv.Attribute("Visibility") ?? string.Empty;
                return vis.Contains("ConverterParameter=2", StringComparison.Ordinal) ||
                       vis.Contains("ConverterParameter=3", StringComparison.Ordinal);
            })
            .ToList();

        Assert.Equal(2, tabScrollViewers.Count);
        foreach (XElement sv in tabScrollViewers)
        {
            Assert.Equal("{StaticResource AdaptiveScrollViewerStyle}", (string?)sv.Attribute("Style"));
        }
    }

    [Fact]
    public void HeaderUsesLargerTypographyAndStacksCpuPillBelowBrandRow()
    {
        string root = FindRepoRoot();
        var themeDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "Resources", "Theme.xaml"));
        var mainDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "MainWindow.xaml"));
        XNamespace sysNs = "clr-namespace:System;assembly=mscorlib";

        XElement brandSize = themeDoc.Descendants(sysNs + "Double")
            .Single(d => (string?)d.Attribute(XamlNs + "Key") == "FontSizeBrand");
        Assert.Equal("24.0", brandSize.Value);

        string themeServiceText = File.ReadAllText(Path.Combine(root, "src", "CoreOptimizer.App", "Services", "ThemeService.cs"));
        Assert.Contains("res[\"FontSizeBrand\"]", themeServiceText, StringComparison.Ordinal);

        Assert.Equal("True", (string?)mainDoc.Root?.Attribute("UseLayoutRounding"));

        XElement brandPanel = mainDoc.Descendants(WpfNs + "StackPanel")
            .Single(sp => (string?)sp.Attribute(XamlNs + "Name") == "HeaderBrandPanel");
        var brandChildren = brandPanel.Elements().ToList();
        Assert.Equal(2, brandChildren.Count);
        Assert.Equal("HeaderTitleRow", (string?)brandChildren[0].Attribute(XamlNs + "Name"));
        Assert.Equal("HeaderCpuPill", (string?)brandChildren[1].Attribute(XamlNs + "Name"));

        XElement appTitleText = brandChildren[0].Descendants(WpfNs + "TextBlock")
            .Single(tb => (string?)tb.Attribute("Text") == "{DynamicResource AppTitle}");
        Assert.Equal("{DynamicResource FontSizeBrand}", (string?)appTitleText.Attribute("FontSize"));

        XElement adminText = mainDoc.Descendants(WpfNs + "TextBlock")
            .Single(tb => (string?)tb.Attribute("Text") == "{Binding AdminButtonText}");
        Assert.Equal("{DynamicResource FontSizeMd}", (string?)adminText.Attribute("FontSize"));

        var langPills = mainDoc.Descendants(WpfNs + "RadioButton")
            .Where(rb => (string?)rb.Attribute("GroupName") == "HeaderLang")
            .ToList();
        Assert.Equal(2, langPills.Count);
        foreach (XElement pill in langPills)
        {
            Assert.Equal("{DynamicResource FontSizeMd}", (string?)pill.Attribute("FontSize"));
        }
    }

    [Fact]
    public void AboutAndDesignPrincipleSectionsRenderHyphenatedBulletLines()
    {
        string root = FindRepoRoot();
        XNamespace sysNs = "clr-namespace:System;assembly=mscorlib";

        foreach (string langFile in new[] { "Strings.ko.xaml", "Strings.en.xaml" })
        {
            var dict = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "Resources", langFile));
            var strings = dict.Descendants(sysNs + "String")
                .ToDictionary(el => (string)el.Attribute(XamlNs + "Key")!, el => el);

            Assert.Equal("preserve", (string?)strings["NoticeHomogeneousBody"].Attribute(XNamespace.Xml + "space"));
            Assert.Equal("preserve", (string?)strings["SettingsAboutBody"].Attribute(XNamespace.Xml + "space"));
            Assert.True(strings.ContainsKey("SettingsAboutHeader"));
            for (int i = 1; i <= 4; i++)
            {
                Assert.True(strings.ContainsKey($"SettingsAboutBullet{i}"));
            }
        }

        var mainDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "MainWindow.xaml"));
        XElement? bulletTemplate = mainDoc.Descendants(WpfNs + "ControlTemplate")
            .FirstOrDefault(ct => (string?)ct.Attribute(XamlNs + "Key") == "AboutBulletListTemplate");
        Assert.NotNull(bulletTemplate);

        var bulletHosts = mainDoc.Descendants(WpfNs + "ContentControl")
            .Where(cc => (string?)cc.Attribute("Template") == "{StaticResource AboutBulletListTemplate}")
            .ToList();
        Assert.Equal(2, bulletHosts.Count);
    }

    [Fact]
    public void SettingsDimsAdminDescriptionAlignsHeaderAndExposesHistoryWindowControls()
    {
        string root = FindRepoRoot();
        var themeDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "Resources", "Theme.xaml"));
        var mainDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "MainWindow.xaml"));
        XNamespace sysNs = "clr-namespace:System;assembly=mscorlib";
        XNamespace ctrlNs = "clr-namespace:CoreOptimizer.App.Controls";

        XElement checkBoxStyle = themeDoc.Descendants(WpfNs + "Style")
            .Single(s => (string?)s.Attribute(XamlNs + "Key") == "AdaptiveCheckBoxStyle");
        Assert.Contains(
            checkBoxStyle.Elements(WpfNs + "Setter"),
            s => (string?)s.Attribute("Property") == "FocusVisualStyle" && (string?)s.Attribute("Value") == "{x:Null}");

        XElement scrollStyle = themeDoc.Descendants(WpfNs + "Style")
            .Single(s => (string?)s.Attribute(XamlNs + "Key") == "AdaptiveScrollViewerStyle");
        Assert.Contains(
            scrollStyle.Elements(WpfNs + "Setter"),
            s => (string?)s.Attribute("Property") == "Focusable" && (string?)s.Attribute("Value") == "False");

        XElement adminDesc = mainDoc.Descendants(WpfNs + "TextBlock")
            .Single(tb => (string?)tb.Attribute(XamlNs + "Name") == "AutostartAdminDescText");
        Assert.Equal("{Binding AutostartEnabled}", (string?)adminDesc.Attribute("IsEnabled"));
        XElement disabledTrigger = adminDesc.Descendants(WpfNs + "Trigger")
            .Single(t => (string?)t.Attribute("Property") == "IsEnabled" && (string?)t.Attribute("Value") == "False");
        Assert.Contains(
            disabledTrigger.Elements(WpfNs + "Setter"),
            s => (string?)s.Attribute("Property") == "Opacity" && (string?)s.Attribute("Value") == "0.45");

        XElement titleRow = mainDoc.Descendants(WpfNs + "StackPanel")
            .Single(sp => (string?)sp.Attribute(XamlNs + "Name") == "HeaderTitleRow");
        XElement subtitle = titleRow.Descendants(WpfNs + "TextBlock")
            .Single(tb => (string?)tb.Attribute("Text") == "{DynamicResource AppSubtitle}");
        Assert.Equal("Center", (string?)subtitle.Attribute("VerticalAlignment"));
        Assert.Equal("10,0,0,0", (string?)subtitle.Attribute("Margin"));

        var sparklines = mainDoc.Descendants(ctrlNs + "CoreSparklineControl").ToList();
        Assert.Equal(2, sparklines.Count);
        Assert.Equal("{Binding MonitorHistorySeconds}", (string?)sparklines[0].Attribute("Capacity"));
        Assert.Equal(
            "{Binding DataContext.MonitorHistorySeconds, RelativeSource={RelativeSource AncestorType=Window}}",
            (string?)sparklines[1].Attribute("Capacity"));

        var historyRadios = mainDoc.Descendants(WpfNs + "RadioButton")
            .Where(rb => (string?)rb.Attribute("GroupName") == "MonitorHistoryGroup")
            .ToList();
        Assert.Equal(3, historyRadios.Count);
        Assert.Equal("{Binding IsMonitorHistory30, Mode=TwoWay}", (string?)historyRadios[0].Attribute("IsChecked"));
        Assert.Equal("{Binding IsMonitorHistory45, Mode=TwoWay}", (string?)historyRadios[1].Attribute("IsChecked"));
        Assert.Equal("{Binding IsMonitorHistory60, Mode=TwoWay}", (string?)historyRadios[2].Attribute("IsChecked"));

        var ko = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "Resources", "Strings.ko.xaml"))
            .Descendants(sysNs + "String")
            .ToDictionary(el => (string)el.Attribute(XamlNs + "Key")!, el => el.Value);
        var en = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "Resources", "Strings.en.xaml"))
            .Descendants(sysNs + "String")
            .ToDictionary(el => (string)el.Attribute(XamlNs + "Key")!, el => el.Value);

        Assert.Equal("리프레시 주기", ko["SettingsPollingSection"]);
        Assert.Equal("Refresh Rate", en["SettingsPollingSection"]);
        Assert.Equal("절전 (2000ms)", ko["SettingsPollingLight"]);
        Assert.Equal("Power Saving (2000ms)", en["SettingsPollingLight"]);
        Assert.DoesNotContain("45", ko["MonitorOverviewTitle"], StringComparison.Ordinal);
        Assert.DoesNotContain("45", ko["MonitorThreadsHeader"], StringComparison.Ordinal);
        Assert.DoesNotContain("45", en["MonitorOverviewTitle"], StringComparison.Ordinal);
        Assert.DoesNotContain("45", en["MonitorThreadsHeader"], StringComparison.Ordinal);
    }

    [Fact]
    public void DeveloperInfoUsesRealRepositoryAndHidesEmptyWebsiteRow()
    {
        string root = FindRepoRoot();
        string devInfoText = File.ReadAllText(Path.Combine(root, "src", "CoreOptimizer.App", "DeveloperInfo.cs"));
        Assert.Contains("https://github.com/Pseudo-Kamita/CoreOptimizer", devInfoText, StringComparison.Ordinal);
        Assert.Contains("dlim0903@outlook.com", devInfoText, StringComparison.Ordinal);

        var mainDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "MainWindow.xaml"));
        XElement websiteValue = mainDoc.Descendants(WpfNs + "TextBlock")
            .Single(tb => (string?)tb.Attribute("Text") == "{Binding WebsiteUrl}");
        XElement websiteCard = websiteValue.Ancestors(WpfNs + "Border").First();
        Assert.Equal("{Binding HasWebsiteUrl, Converter={StaticResource BoolToVis}}", (string?)websiteCard.Attribute("Visibility"));
    }

    [Fact]
    public void MultiCcdMonitorAndAdvancedDialogGroupControlsExist()
    {
        string root = FindRepoRoot();
        var mainDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "MainWindow.xaml"));
        var advDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "Views", "AdvancedCoreDialog.xaml"));

        var mainTexts = mainDoc.Descendants(WpfNs + "TextBlock")
            .Select(tb => (string?)tb.Attribute("Text"))
            .Where(t => !string.IsNullOrEmpty(t))
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains("{DynamicResource MonitorCcd0Avg}", mainTexts);
        Assert.Contains("{DynamicResource MonitorCcd1Avg}", mainTexts);
        Assert.Contains("{Binding Ccd0AvgDisplay}", mainTexts);
        Assert.Contains("{Binding Ccd1AvgDisplay}", mainTexts);

        var borderNames = advDoc.Descendants(WpfNs + "Border")
            .Select(b => (string?)b.Attribute(XamlNs + "Name"))
            .Where(n => !string.IsNullOrEmpty(n))
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains("Ccd0GroupBorder", borderNames);
        Assert.Contains("Ccd1GroupBorder", borderNames);
    }

    [Fact]
    public void CheckMarkIsCenteredAndByWookBadgeOpensDeveloperInfo()
    {
        string root = FindRepoRoot();
        var themeDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "Resources", "Theme.xaml"));
        var mainDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "MainWindow.xaml"));

        XElement checkBoxStyle = themeDoc.Descendants(WpfNs + "Style")
            .Single(s => (string?)s.Attribute(XamlNs + "Key") == "AdaptiveCheckBoxStyle");
        XElement checkBoxBorder = checkBoxStyle.Descendants(WpfNs + "Border")
            .Single(b => (string?)b.Attribute(XamlNs + "Name") == "Box");
        Assert.Equal("18", (string?)checkBoxBorder.Attribute("Width"));
        Assert.Equal("18", (string?)checkBoxBorder.Attribute("Height"));

        XElement checkMarkPath = checkBoxStyle.Descendants(WpfNs + "Path")
            .Single(p => (string?)p.Attribute(XamlNs + "Name") == "CheckMark");
        Assert.Equal("Center", (string?)checkMarkPath.Attribute("HorizontalAlignment"));
        Assert.Equal("Center", (string?)checkMarkPath.Attribute("VerticalAlignment"));
        Assert.Equal("None", (string?)checkMarkPath.Attribute("Stretch"));
        Assert.Equal("Round", (string?)checkMarkPath.Attribute("StrokeLineJoin"));

        XElement titleRow = mainDoc.Descendants(WpfNs + "StackPanel")
            .Single(sp => (string?)sp.Attribute(XamlNs + "Name") == "HeaderTitleRow");
        XElement byWookButton = titleRow.Descendants(WpfNs + "RadioButton")
            .Single(rb => (string?)rb.Attribute(XamlNs + "Name") == "ByWookDevButton");
        Assert.Equal("MainNav", (string?)byWookButton.Attribute("GroupName"));
        Assert.Equal("3", (string?)byWookButton.Attribute("Tag"));
        Assert.Equal("{StaticResource BylineBadgeButtonStyle}", (string?)byWookButton.Attribute("Style"));
        Assert.Equal("{DynamicResource TooltipDeveloperInfo}", (string?)byWookButton.Attribute("ToolTip"));

        Assert.DoesNotContain(
            mainDoc.Descendants(WpfNs + "RadioButton"),
            rb => (string?)rb.Attribute(XamlNs + "Name") == "TabDeveloperRadio");

        var navTabNames = mainDoc.Descendants(WpfNs + "RadioButton")
            .Where(rb => (string?)rb.Attribute("Style") == "{StaticResource NavTabStyle}")
            .Select(rb => (string?)rb.Attribute(XamlNs + "Name"))
            .ToList();
        Assert.Equal(new[] { "TabProgramsRadio", "TabMonitorRadio", "TabSettingsRadio" }, navTabNames);

        string devInfoText = File.ReadAllText(Path.Combine(root, "src", "CoreOptimizer.App", "DeveloperInfo.cs"));
        Assert.Contains("Version = \"v1.0.4\"", devInfoText, StringComparison.Ordinal);

        string appCsproj = File.ReadAllText(Path.Combine(root, "src", "CoreOptimizer.App", "CoreOptimizer.App.csproj"));
        Assert.Contains("<Version>1.0.4</Version>", appCsproj, StringComparison.Ordinal);

        string coreCsproj = File.ReadAllText(Path.Combine(root, "src", "CoreOptimizer.Core", "CoreOptimizer.Core.csproj"));
        Assert.Contains("<Version>1.0.4</Version>", coreCsproj, StringComparison.Ordinal);

        string manifest = File.ReadAllText(Path.Combine(root, "src", "CoreOptimizer.App", "app.manifest"));
        Assert.Contains("version=\"1.0.4.0\"", manifest, StringComparison.Ordinal);
    }

    [Fact]
    public void SettingsPlacesManualUpdateCheckCardAboveUiScale()
    {
        string root = FindRepoRoot();
        string xamlPath = Path.Combine(root, "src", "CoreOptimizer.App", "MainWindow.xaml");
        var doc = System.Xml.Linq.XDocument.Load(xamlPath);
        System.Xml.Linq.XNamespace xNs = "http://schemas.microsoft.com/winfx/2006/xaml";

        var settingsScrollViewer = doc.Descendants()
            .FirstOrDefault(e => e.Name.LocalName == "ScrollViewer"
                && (e.Attribute("Visibility")?.Value.Contains("ConverterParameter=2", StringComparison.Ordinal) ?? false));
        Assert.NotNull(settingsScrollViewer);

        var settingsStack = settingsScrollViewer!.Elements().FirstOrDefault(e => e.Name.LocalName == "StackPanel");
        Assert.NotNull(settingsStack);

        var settingsCards = settingsStack!.Elements().Where(e => e.Name.LocalName == "Border").ToList();
        Assert.NotEmpty(settingsCards);

        int updateIndex = settingsCards.FindIndex(c => (string?)c.Attribute(xNs + "Name") == "SettingsUpdateCard");
        int scaleIndex = settingsCards.FindIndex(c => (string?)c.Attribute(xNs + "Name") == "SettingsScaleCard");
        Assert.True(updateIndex >= 0, "SettingsUpdateCard not found in Settings tab.");
        Assert.True(scaleIndex >= 0, "SettingsScaleCard not found in Settings tab.");
        Assert.Equal(updateIndex + 1, scaleIndex);

        string xamlText = File.ReadAllText(xamlPath);
        Assert.Contains("x:Name=\"CheckUpdatesButton\"", xamlText, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"UpdateStatusTextBlock\"", xamlText, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"DownloadLatestButton\"", xamlText, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"OpenLatestReleaseButton\"", xamlText, StringComparison.Ordinal);

        // Enforce strict opt-in guarantee: update check is never invoked automatically in ViewModel.
        string vmText = File.ReadAllText(Path.Combine(root, "src", "CoreOptimizer.App", "ViewModels", "MainViewModel.cs"));
        Assert.Single(vmText.Split("CheckForUpdatesAsync", StringSplitOptions.None)
            .Skip(1)
            .ToArray());
        Assert.Single(vmText.Split("CheckLatestReleaseAsync", StringSplitOptions.None)
            .Skip(1)
            .ToArray());
    }

    [Fact]
    public void SavedApplyButtonUsesMutedDisabledStyleAndRowsEllipsizeLongNames()
    {
        string root = FindRepoRoot();
        XNamespace sysNs = "clr-namespace:System;assembly=mscorlib";

        foreach (string colorFile in new[] { "Colors.Light.xaml", "Colors.Dark.xaml" })
        {
            var colorDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "Resources", colorFile));
            var keys = colorDoc.Descendants(WpfNs + "SolidColorBrush")
                .Select(b => (string)b.Attribute(XamlNs + "Key")!)
                .ToHashSet(StringComparer.Ordinal);
            Assert.Contains("BrushPrimaryDisabledBg", keys);
            Assert.Contains("BrushPrimaryDisabledBorder", keys);
            Assert.Contains("BrushPrimaryDisabledFg", keys);
        }

        var themeDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "Resources", "Theme.xaml"));
        XElement applyStyle = themeDoc.Descendants(WpfNs + "Style")
            .Single(s => (string?)s.Attribute(XamlNs + "Key") == "ApplyChangeButtonStyle");

        XElement hoverMultiTrigger = applyStyle.Descendants(WpfNs + "MultiTrigger").Single();
        var conditions = hoverMultiTrigger.Elements(WpfNs + "MultiTrigger.Conditions")
            .Elements(WpfNs + "Condition")
            .Select(c => ((string?)c.Attribute("Property"), (string?)c.Attribute("Value")))
            .ToHashSet();
        Assert.Contains(("IsEnabled", "True"), conditions);
        Assert.Contains(("IsMouseOver", "True"), conditions);

        XElement disabledTrigger = applyStyle.Descendants(WpfNs + "Trigger")
            .Single(t => (string?)t.Attribute("Property") == "IsEnabled" && (string?)t.Attribute("Value") == "False");
        var disabledSetters = disabledTrigger.Elements(WpfNs + "Setter")
            .Select(s => ((string?)s.Attribute("Property"), (string?)s.Attribute("Value")))
            .ToHashSet();
        Assert.Contains(("Background", "{DynamicResource BrushPrimaryDisabledBg}"), disabledSetters);
        Assert.Contains(("BorderBrush", "{DynamicResource BrushPrimaryDisabledBorder}"), disabledSetters);
        Assert.Contains(("Foreground", "{DynamicResource BrushPrimaryDisabledFg}"), disabledSetters);
        Assert.Contains(("Cursor", "Arrow"), disabledSetters);

        var mainDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "MainWindow.xaml"));
        Assert.Equal("1080", (string?)mainDoc.Root?.Attribute("Width"));
        Assert.Equal("1000", (string?)mainDoc.Root?.Attribute("MinWidth"));
        Assert.Equal("680", (string?)mainDoc.Root?.Attribute("MinHeight"));

        XElement savedApplyBtn = mainDoc.Descendants(WpfNs + "Button")
            .Single(b => (string?)b.Attribute(XamlNs + "Name") == "SavedApplyButton");
        Assert.Equal("{StaticResource ApplyChangeButtonStyle}", (string?)savedApplyBtn.Attribute("Style"));
        Assert.Equal("{DynamicResource BtnApply}", (string?)savedApplyBtn.Attribute("Content"));
        Assert.Equal("{Binding IsDirty}", (string?)savedApplyBtn.Attribute("IsEnabled"));

        var listBoxes = mainDoc.Descendants(WpfNs + "ListBox").ToList();
        Assert.Equal(2, listBoxes.Count);
        foreach (XElement lb in listBoxes)
        {
            Assert.Contains(
                lb.Descendants(WpfNs + "TextBlock"),
                tb => (string?)tb.Attribute("TextTrimming") == "CharacterEllipsis");
        }

        var ko = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "Resources", "Strings.ko.xaml"))
            .Descendants(sysNs + "String")
            .ToDictionary(el => (string)el.Attribute(XamlNs + "Key")!, el => el.Value);
        var en = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "Resources", "Strings.en.xaml"))
            .Descendants(sysNs + "String")
            .ToDictionary(el => (string)el.Attribute(XamlNs + "Key")!, el => el.Value);
        Assert.Equal("변경", ko["BtnApply"]);
        Assert.Equal("Apply", en["BtnApply"]);
    }

    [Fact]
    public void ListBoxAndThemeControlsOverrideAeroDefaultForeground()
    {
        string root = FindRepoRoot();
        var mainDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "MainWindow.xaml"));
        var themeDoc = XDocument.Load(Path.Combine(root, "src", "CoreOptimizer.App", "Resources", "Theme.xaml"));

        XElement cleanListBoxStyle = mainDoc.Descendants(WpfNs + "Style")
            .Single(s => (string?)s.Attribute(XamlNs + "Key") == "CleanListBoxStyle");
        Assert.Contains(
            cleanListBoxStyle.Elements(WpfNs + "Setter"),
            s => (string?)s.Attribute("Property") == "Foreground" && (string?)s.Attribute("Value") == "{DynamicResource BrushTextPrimary}");

        XElement itemContainerStyle = cleanListBoxStyle.Descendants(WpfNs + "Style")
            .Single(s => (string?)s.Attribute("TargetType") == "ListBoxItem");
        Assert.Contains(
            itemContainerStyle.Elements(WpfNs + "Setter"),
            s => (string?)s.Attribute("Property") == "Foreground" && (string?)s.Attribute("Value") == "{DynamicResource BrushTextPrimary}");

        XElement listItemPresenter = itemContainerStyle.Descendants(WpfNs + "ContentPresenter").First();
        Assert.Equal("{TemplateBinding Foreground}", (string?)listItemPresenter.Attribute("TextElement.Foreground"));

        foreach (string targetType in new[] { "Expander", "ListBox", "ListBoxItem", "ItemsControl" })
        {
            XElement implicitStyle = themeDoc.Descendants(WpfNs + "Style")
                .Single(s => s.Attribute(XamlNs + "Key") is null && (string?)s.Attribute("TargetType") == targetType);
            Assert.Contains(
                implicitStyle.Elements(WpfNs + "Setter"),
                s => (string?)s.Attribute("Property") == "Foreground" && (string?)s.Attribute("Value") == "{DynamicResource BrushTextPrimary}");
        }

        foreach (string comboStyleKey in new[] { "AdaptiveComboBoxItemStyle", "AdaptiveComboBoxStyle" })
        {
            XElement style = themeDoc.Descendants(WpfNs + "Style")
                .Single(s => (string?)s.Attribute(XamlNs + "Key") == comboStyleKey);
            XElement presenter = style.Descendants(WpfNs + "ContentPresenter").First();
            Assert.Equal("{TemplateBinding Foreground}", (string?)presenter.Attribute("TextElement.Foreground"));
        }
    }
}
