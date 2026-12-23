using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using FreshYourRAM.Models;
using FreshYourRAM.Native;

namespace FreshYourRAM.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _openItem;
    private readonly ToolStripMenuItem _quickCleanItem;
    private readonly ToolStripMenuItem _deepCleanItem;
    private readonly ToolStripMenuItem _autoCleanMenuItem;
    private readonly ToolStripMenuItem _exitItem;
    private readonly Font _regularFont;
    private readonly Font _boldFont;

    private Icon? _currentIcon;
    private int _lastRenderedPercent = -1;
    private MemorySnapshot? _lastSnapshot;
    private bool _lastAutoCleanEnabled;
    private bool _disposed;

    public event EventHandler? OpenRequested;
    public event EventHandler? QuickCleanRequested;
    public event EventHandler? DeepCleanRequested;
    public event EventHandler? AutoCleanToggleRequested;
    public event EventHandler? ExitRequested;

    public TrayIconService(bool initialAutoCleanEnabled)
    {
        _lastAutoCleanEnabled = initialAutoCleanEnabled;
        _regularFont = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        _boldFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);

        var menu = new ContextMenuStrip
        {
            Renderer = new ToolStripProfessionalRenderer(new DarkTrayColorTable()),
            ShowImageMargin = false,
            BackColor = Color.FromArgb(24, 26, 31),
            ForeColor = Color.FromArgb(236, 238, 242),
            Font = _regularFont
        };

        _openItem = new ToolStripMenuItem(LocalizationService.TrayOpen)
        {
            Font = _boldFont,
            ForeColor = Color.FromArgb(132, 174, 255)
        };
        _openItem.Click += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);

        _quickCleanItem = new ToolStripMenuItem(LocalizationService.TrayQuickClean);
        _quickCleanItem.Click += (_, _) => QuickCleanRequested?.Invoke(this, EventArgs.Empty);

        _deepCleanItem = new ToolStripMenuItem(LocalizationService.TrayDeepClean);
        _deepCleanItem.Click += (_, _) => DeepCleanRequested?.Invoke(this, EventArgs.Empty);

        _autoCleanMenuItem = new ToolStripMenuItem(LocalizationService.TrayAutoClean(initialAutoCleanEnabled));
        _autoCleanMenuItem.Click += (_, _) => AutoCleanToggleRequested?.Invoke(this, EventArgs.Empty);

        _exitItem = new ToolStripMenuItem(LocalizationService.TrayExit)
        {
            ForeColor = Color.FromArgb(220, 86, 103)
        };
        _exitItem.Click += (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty);

        menu.Items.Add(_openItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_quickCleanItem);
        menu.Items.Add(_deepCleanItem);
        menu.Items.Add(_autoCleanMenuItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_exitItem);

        _notifyIcon = new NotifyIcon
        {
            Text = "FreshYourRAM",
            Visible = true,
            ContextMenuStrip = menu
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                OpenRequested?.Invoke(this, EventArgs.Empty);
            }
            else if (e.Button == MouseButtons.Middle)
            {
                QuickCleanRequested?.Invoke(this, EventArgs.Empty);
            }
        };

        UpdateIconAndTooltip(0, "FreshYourRAM");
    }

    public void RefreshLanguage()
    {
        if (_disposed) return;

        _openItem.Text = LocalizationService.TrayOpen;
        _quickCleanItem.Text = LocalizationService.TrayQuickClean;
        _deepCleanItem.Text = LocalizationService.TrayDeepClean;
        _autoCleanMenuItem.Text = LocalizationService.TrayAutoClean(_lastAutoCleanEnabled);
        _exitItem.Text = LocalizationService.TrayExit;

        if (_lastSnapshot is not null)
        {
            UpdateFromSnapshot(_lastSnapshot);
        }
    }

    public void UpdateAutoCleanState(bool enabled)
    {
        if (_disposed) return;
        _lastAutoCleanEnabled = enabled;
        _autoCleanMenuItem.Text = LocalizationService.TrayAutoClean(enabled);
    }

    public void UpdateFromSnapshot(MemorySnapshot snapshot)
    {
        if (_disposed) return;
        _lastSnapshot = snapshot;

        int pct = Math.Clamp((int)Math.Round(snapshot.LoadPercent), 0, 99);
        string tooltip = LocalizationService.FormatTrayTooltip(
            pct,
            MemorySnapshot.FormatGigabytes(snapshot.UsedPhysicalBytes),
            MemorySnapshot.FormatGigabytes(snapshot.TotalPhysicalBytes));

        UpdateIconAndTooltip(pct, tooltip);
    }

    public void ShowBalloon(string title, string message)
    {
        if (_disposed) return;
        try
        {
            _notifyIcon.ShowBalloonTip(2800, title, message, ToolTipIcon.None);
        }
        catch
        {
            // Ignore balloon failures
        }
    }

    private void UpdateIconAndTooltip(int percent, string tooltip)
    {
        _notifyIcon.Text = tooltip;

        if (percent == _lastRenderedPercent && _currentIcon is not null)
        {
            return;
        }

        _lastRenderedPercent = percent;
        var newIcon = RenderPercentIcon(percent);
        var oldIcon = _currentIcon;
        _currentIcon = newIcon;
        _notifyIcon.Icon = newIcon;
        oldIcon?.Dispose();
    }

    private static Icon RenderPercentIcon(int percent)
    {
        Color accent = percent switch
        {
            >= 83 => Color.FromArgb(220, 86, 103), // Muted Crimson
            >= 65 => Color.FromArgb(224, 159, 62), // Warm Ochre
            _ => Color.FromArgb(79, 134, 247)      // Steel Cobalt
        };

        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);

            using var bgBrush = new SolidBrush(Color.FromArgb(245, 22, 24, 30));
            using var borderPen = new Pen(accent, 2.0f);
            using var path = CreateRoundedRect(new RectangleF(1.5f, 1.5f, 29f, 29f), 6.5f);
            g.FillPath(bgBrush, path);
            g.DrawPath(borderPen, path);

            string text = percent.ToString();
            using var font = new Font("Segoe UI", text.Length >= 2 ? 12.5f : 14f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var textBrush = new SolidBrush(Color.FromArgb(242, 244, 248));
            var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            g.DrawString(text, font, textBrush, new RectangleF(0, 0, 32, 27), sf);

            float barWidth = Math.Clamp(percent / 100f * 20f, 2f, 20f);
            using var barBrush = new SolidBrush(accent);
            g.FillRectangle(barBrush, 6f, 24.5f, barWidth, 3f);
        }

        nint hIcon = bmp.GetHicon();
        try
        {
            using var tempIcon = Icon.FromHandle(hIcon);
            return (Icon)tempIcon.Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(hIcon);
        }
    }

    private static GraphicsPath CreateRoundedRect(RectangleF bounds, float radius)
    {
        float d = radius * 2f;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _currentIcon?.Dispose();
        _regularFont.Dispose();
        _boldFont.Dispose();
    }

    private sealed class DarkTrayColorTable : ProfessionalColorTable
    {
        public override Color MenuBorder => Color.FromArgb(44, 48, 58);
        public override Color MenuItemBorder => Color.FromArgb(79, 134, 247);
        public override Color MenuItemSelected => Color.FromArgb(35, 39, 48);
        public override Color ToolStripDropDownBackground => Color.FromArgb(24, 26, 31);
        public override Color SeparatorDark => Color.FromArgb(42, 46, 54);
        public override Color SeparatorLight => Color.FromArgb(42, 46, 54);
    }
}
