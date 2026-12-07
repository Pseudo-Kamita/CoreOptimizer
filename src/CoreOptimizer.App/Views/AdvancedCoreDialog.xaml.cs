using System.Windows;
using System.Windows.Controls;
using CoreOptimizer.App.Services;
using CoreOptimizer.App.ViewModels;
using CoreOptimizer.Core.Models;
using WpfButton = System.Windows.Controls.Button;

namespace CoreOptimizer.App.Views;

public partial class AdvancedCoreDialog : Window
{
    private sealed record ComboChoice<T>(T Value, string Label)
    {
        public override string ToString() => Label;
    }

    private readonly CpuTopology _topology;
    private readonly List<SelectableCoreTile> _allTiles = new();

    public CorePreset ResultPreset { get; private set; }
    public ulong ResultCustomMask { get; private set; }
    public EnforcementMode ResultEnforcementMode { get; private set; }
    public OptionalPriority ResultPriority { get; private set; }
    public bool? ResultEnableEcoQoS { get; private set; }

    public AdvancedCoreDialog(
        CpuTopology topology,
        string targetDisplayName,
        CorePreset initialPreset,
        ulong initialCustomMask,
        EnforcementMode initialMode,
        OptionalPriority initialPriority,
        bool? initialEcoQoS)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => ThemeService.ApplyTitleBarTheme(this);
        _topology = topology;

        TargetExeText.Text = targetDisplayName;
        ResultPreset = initialPreset;
        ResultCustomMask = initialPreset == CorePreset.Custom
            ? topology.ResolveMask(CorePreset.Custom, initialCustomMask)
            : topology.ResolveMask(initialPreset);
        ResultEnforcementMode = initialMode;
        ResultPriority = initialPriority;
        ResultEnableEcoQoS = initialEcoQoS;

        BuildCoreTiles(ResultCustomMask);
        BuildQuickPresetButtons();
        BuildOptionCombos(initialMode, initialPriority, initialEcoQoS);
        UpdateSelectionSummary();
    }

    private void BuildCoreTiles(ulong activeMask)
    {
        var pTiles = new List<SelectableCoreTile>();
        var eTiles = new List<SelectableCoreTile>();
        var lpETiles = new List<SelectableCoreTile>();
        var ccd0Tiles = new List<SelectableCoreTile>();
        var ccd1Tiles = new List<SelectableCoreTile>();
        var stdTiles = new List<SelectableCoreTile>();

        foreach (var lp in _topology.LogicalProcessors)
        {
            bool selected = lp.BitMask != 0 && (activeMask & lp.BitMask) != 0;
            var tile = new SelectableCoreTile(lp, selected);
            _allTiles.Add(tile);

            switch (lp.CoreKind)
            {
                case CoreKind.Performance:
                    pTiles.Add(tile);
                    break;
                case CoreKind.Efficiency:
                    eTiles.Add(tile);
                    break;
                case CoreKind.LowPowerEfficiency:
                    lpETiles.Add(tile);
                    break;
                default:
                    if (lp.CcdIndex == 0)
                    {
                        ccd0Tiles.Add(tile);
                    }
                    else if (lp.CcdIndex == 1)
                    {
                        ccd1Tiles.Add(tile);
                    }
                    else
                    {
                        stdTiles.Add(tile);
                    }
                    break;
            }
        }

        PCoreGroupBorder.Visibility = pTiles.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ECoreGroupBorder.Visibility = eTiles.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        LpECoreGroupBorder.Visibility = lpETiles.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Ccd0GroupBorder.Visibility = ccd0Tiles.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Ccd1GroupBorder.Visibility = ccd1Tiles.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        StandardCoreGroupBorder.Visibility = stdTiles.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        if (_topology.IsAmdHybrid)
        {
            PCoreGroupHeaderText.Text = LocalizationService.Get("GroupZenCores");
            ECoreGroupHeaderText.Text = LocalizationService.Get("GroupZenCCores");
        }

        PCoreItemsControl.ItemsSource = pTiles;
        ECoreItemsControl.ItemsSource = eTiles;
        LpECoreItemsControl.ItemsSource = lpETiles;
        Ccd0ItemsControl.ItemsSource = ccd0Tiles;
        Ccd1ItemsControl.ItemsSource = ccd1Tiles;
        StandardCoreItemsControl.ItemsSource = stdTiles;
    }

    private void BuildQuickPresetButtons()
    {
        foreach (var preset in _topology.GetAvailablePresets())
        {
            if (preset is CorePreset.AllCores or CorePreset.Custom)
            {
                continue;
            }

            var btn = new WpfButton
            {
                Content = PresetDisplayHelper.GetPresetLabel(preset, _topology),
                Style = (Style)FindResource("BaseButtonStyle"),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(4, 2, 4, 2),
                Tag = preset
            };
            btn.Click += (_, _) => ApplyPresetSelection(preset);
            QuickPresetPanel.Children.Add(btn);
        }
    }

    private void BuildOptionCombos(
        EnforcementMode initialMode,
        OptionalPriority initialPriority,
        bool? initialEcoQoS)
    {
        var modeItems = new[]
        {
            new ComboChoice<EnforcementMode>(EnforcementMode.HardAffinity, LocalizationService.Get("AdvModeHard")),
            new ComboChoice<EnforcementMode>(EnforcementMode.SoftCpuSets, LocalizationService.Get("AdvModeSoft"))
        };
        ModeComboBox.ItemsSource = modeItems;
        ModeComboBox.SelectedItem = modeItems.FirstOrDefault(x => x.Value == initialMode) ?? modeItems[0];

        var priorityItems = new[]
        {
            new ComboChoice<OptionalPriority>(OptionalPriority.Unchanged, LocalizationService.Get("OptUnchanged")),
            new ComboChoice<OptionalPriority>(OptionalPriority.Idle, LocalizationService.Get("PriorityIdle")),
            new ComboChoice<OptionalPriority>(OptionalPriority.BelowNormal, LocalizationService.Get("PriorityBelowNormal")),
            new ComboChoice<OptionalPriority>(OptionalPriority.Normal, LocalizationService.Get("PriorityNormal")),
            new ComboChoice<OptionalPriority>(OptionalPriority.AboveNormal, LocalizationService.Get("PriorityAboveNormal")),
            new ComboChoice<OptionalPriority>(OptionalPriority.High, LocalizationService.Get("PriorityHigh"))
        };
        PriorityComboBox.ItemsSource = priorityItems;
        PriorityComboBox.SelectedItem = priorityItems.FirstOrDefault(x => x.Value == initialPriority) ?? priorityItems[0];

        var ecoItems = new[]
        {
            new ComboChoice<bool?>(null, LocalizationService.Get("OptUnchanged")),
            new ComboChoice<bool?>(true, LocalizationService.Get("OptEnable")),
            new ComboChoice<bool?>(false, LocalizationService.Get("OptDisable"))
        };
        EcoQoSComboBox.ItemsSource = ecoItems;
        EcoQoSComboBox.SelectedItem = ecoItems.FirstOrDefault(x => x.Value == initialEcoQoS) ?? ecoItems[0];
    }

    private void ApplyPresetSelection(CorePreset preset)
    {
        ulong mask = _topology.ResolveMask(preset);
        foreach (var tile in _allTiles)
        {
            tile.IsSelected = tile.Info.BitMask != 0 && (mask & tile.Info.BitMask) != 0;
        }
        ResultPreset = preset;
        UpdateSelectionSummary();
    }

    private void OnSelectAllClicked(object sender, RoutedEventArgs e) =>
        ApplyPresetSelection(CorePreset.AllCores);

    private void OnClearAllClicked(object sender, RoutedEventArgs e)
    {
        foreach (var tile in _allTiles)
        {
            tile.IsSelected = false;
        }
        ResultPreset = CorePreset.Custom;
        UpdateSelectionSummary();
    }

    private void OnCoreTileClicked(object sender, RoutedEventArgs e)
    {
        ResultPreset = InferMatchingPreset(GetSelectedMask());
        UpdateSelectionSummary();
    }

    private ulong GetSelectedMask()
    {
        ulong mask = 0;
        foreach (var tile in _allTiles)
        {
            if (tile.IsSelected)
            {
                mask |= tile.Info.BitMask;
            }
        }
        return mask;
    }

    private CorePreset InferMatchingPreset(ulong mask)
    {
        foreach (var preset in _topology.GetAvailablePresets())
        {
            if (preset == CorePreset.Custom) continue;
            if (_topology.ResolveMask(preset) == mask)
            {
                return preset;
            }
        }
        return CorePreset.Custom;
    }

    private void UpdateSelectionSummary()
    {
        ulong mask = GetSelectedMask();
        int count = CpuTopology.PopCount(mask);
        string label = LocalizationService.Get("AdvSelectedCoresLabel");

        if (count == 0)
        {
            SelectionSummaryText.Text = $"{label}: 0";
            ValidationErrorText.Visibility = Visibility.Visible;
        }
        else
        {
            ValidationErrorText.Visibility = Visibility.Collapsed;
            string ranges = CpuTopology.FormatMaskAsCoreRanges(mask);
            string presetName = PresetDisplayHelper.GetPresetLabel(InferMatchingPreset(mask), _topology);
            string countText = LocalizationService.Format("CoreCountFormat", count);
            SelectionSummaryText.Text = $"{label}: {presetName} · {countText} ({ranges})";
        }
    }

    private void OnSaveClicked(object sender, RoutedEventArgs e)
    {
        ulong mask = GetSelectedMask();
        if (mask == 0)
        {
            ValidationErrorText.Visibility = Visibility.Visible;
            return;
        }

        ResultPreset = InferMatchingPreset(mask);
        ResultCustomMask = mask;
        ResultEnforcementMode = (ModeComboBox.SelectedItem as ComboChoice<EnforcementMode>)?.Value
            ?? EnforcementMode.HardAffinity;
        ResultPriority = (PriorityComboBox.SelectedItem as ComboChoice<OptionalPriority>)?.Value
            ?? OptionalPriority.Unchanged;
        ResultEnableEcoQoS = (EcoQoSComboBox.SelectedItem as ComboChoice<bool?>)?.Value;

        DialogResult = true;
        Close();
    }
}
