using System.Windows;
using CoreOptimizer.App.Services;

namespace CoreOptimizer.App.Views;

public partial class HomogeneousCpuNoticeDialog : Window
{
    public bool DontShowAgain => DontShowAgainCheckBox.IsChecked == true;

    public HomogeneousCpuNoticeDialog(string cpuName)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => ThemeService.ApplyTitleBarTheme(this);
        MessageTextBlock.Text = LocalizationService.Format("NoticeHomogeneousBody", cpuName);
    }

    private void OnOkClicked(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }
}
