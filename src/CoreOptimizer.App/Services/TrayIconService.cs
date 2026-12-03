using System.IO;
using System.Windows;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace CoreOptimizer.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly WinForms.NotifyIcon _notifyIcon;
    private readonly WinForms.ContextMenuStrip _menu;
    private readonly WinForms.ToolStripMenuItem _openItem;
    private readonly WinForms.ToolStripMenuItem _rulesCountItem;
    private readonly WinForms.ToolStripMenuItem _exitItem;
    private readonly Drawing.Icon? _ownedIcon;
    private int _activeRuleCount;

    public event Action? OpenRequested;
    public event Action? ExitRequested;

    public TrayIconService()
    {
        _menu = new WinForms.ContextMenuStrip();
        _openItem = new WinForms.ToolStripMenuItem();
        _openItem.Font = new Drawing.Font(_openItem.Font, Drawing.FontStyle.Bold);
        _openItem.Click += (_, _) => OpenRequested?.Invoke();

        _rulesCountItem = new WinForms.ToolStripMenuItem { Enabled = false };
        _exitItem = new WinForms.ToolStripMenuItem();
        _exitItem.Click += (_, _) => ExitRequested?.Invoke();

        _menu.Items.Add(_openItem);
        _menu.Items.Add(_rulesCountItem);
        _menu.Items.Add(new WinForms.ToolStripSeparator());
        _menu.Items.Add(_exitItem);

        _ownedIcon = LoadAppIcon();
        _notifyIcon = new WinForms.NotifyIcon
        {
            Icon = _ownedIcon ?? Drawing.SystemIcons.Application,
            Text = DeveloperInfo.AppDisplayName,
            ContextMenuStrip = _menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => OpenRequested?.Invoke();

        LocalizationService.LanguageChanged += RefreshText;
        RefreshText();
    }

    public void UpdateActiveRuleCount(int count)
    {
        _activeRuleCount = count;
        RefreshText();
    }

    public void RefreshText()
    {
        _openItem.Text = LocalizationService.Get("TrayOpen");
        _rulesCountItem.Text = LocalizationService.Format("TrayActiveRules", _activeRuleCount);
        _exitItem.Text = LocalizationService.Get("TrayExit");
        _notifyIcon.Text = $"{DeveloperInfo.AppDisplayName} ({LocalizationService.Format("TrayActiveRules", _activeRuleCount)})";
    }

    private static Drawing.Icon? LoadAppIcon()
    {
        try
        {
            var streamInfo = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/Assets/app.ico"));
            if (streamInfo?.Stream is Stream s)
            {
                using (s)
                {
                    return new Drawing.Icon(s);
                }
            }
        }
        catch
        {
            // Fallback handled by caller
        }
        return null;
    }

    public void Dispose()
    {
        LocalizationService.LanguageChanged -= RefreshText;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _ownedIcon?.Dispose();
    }
}
