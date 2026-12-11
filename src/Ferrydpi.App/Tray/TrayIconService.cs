using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ferrydpi.App.Localization;
using Ferrydpi.App.ViewModels;
using Ferrydpi.Core.Control;
using System.Windows.Automation;
using H.NotifyIcon;
using H.NotifyIcon.Core;
using Microsoft.Win32;

namespace Ferrydpi.App.Tray;

/// <summary>
/// The notification-area icon: a ferry silhouette in the taskbar's own contrast colour with a
/// status dot, a tooltip, and a small menu. Icons are drawn at runtime from the Lucide ship
/// geometry and the theme tokens, so there are no extra image files to keep in sync.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private readonly IConnection _controller;
    private readonly ShellViewModel _shell;
    private readonly TaskbarIcon _icon;
    private readonly MenuItem _toggleItem;
    private readonly MenuItem _openItem;
    private readonly MenuItem _searchItem;
    private readonly MenuItem _exitItem;
    private readonly List<object> _profileItems = new();
    private System.Drawing.Icon? _current;

    public TrayIconService(IConnection controller, ShellViewModel shell)
    {
        _controller = controller;
        _shell = shell;

        _toggleItem = Item(string.Empty, "Play", (_, _) => _ = _shell.Home.PrimaryCommand.ExecuteAsync(null));
        var menu = new ContextMenu { Style = (Style)Application.Current.FindResource("Tray.Menu") };
        _openItem = Item(Loc.Get("Tray_Open"), "Maximize", (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty));
        _searchItem = Item(Loc.Get("Tray_Search"), "Radar", (_, _) => SearchRequested?.Invoke(this, EventArgs.Empty));
        _exitItem = Item(Loc.Get("Tray_Exit"), "Close", (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add(_toggleItem);
        menu.Items.Add(_openItem);
        menu.Items.Add(_searchItem);
        menu.Items.Add(new Separator { Style = (Style)Application.Current.FindResource("Tray.Separator") });
        menu.Items.Add(_exitItem);
        menu.Opened += (_, _) =>
        {
            UpdateMenu();
            UpdateProfileItems(menu);
        };

        _icon = new TaskbarIcon
        {
            ContextMenu = menu,
            MenuActivation = PopupActivationMode.RightClick,
            NoLeftClickDelay = true,
        };
        _icon.TrayLeftMouseUp += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
        _icon.TrayBalloonTipClicked += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);

        controller.StatusChanged += (_, _) => HomeViewModel.OnUi(Update);
        Loc.Instance.LanguageChanged += (_, _) => HomeViewModel.OnUi(Relabel);
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        Update();
        _icon.ForceCreate(enablesEfficiencyMode: false);
    }

    public event EventHandler? OpenRequested;

    public event EventHandler? SearchRequested;

    public event EventHandler? ExitRequested;

    /// <summary>Shows a Windows notification; clicking it opens the window.</summary>
    public void Notify(string title, string body, bool isError = false)
    {
        _icon.ShowNotification(title, body, isError ? NotificationIcon.Error : NotificationIcon.Info);
    }

    public void Dispose()
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        _icon.Dispose();
        _current?.Dispose();
    }

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color) HomeViewModel.OnUi(Update);
    }

    private void Relabel()
    {
        _openItem.Header = Loc.Get("Tray_Open");
        _searchItem.Header = Loc.Get("Tray_Search");
        _exitItem.Header = Loc.Get("Tray_Exit");
        Update();
    }

    private void Update()
    {
        var status = _controller.Status;
        var (stateText, dot) = status.State switch
        {
            ConnectionState.Connected => (Loc.Get("Home_Connected") + " (Discord)", "Success"),
            ConnectionState.Searching => (Loc.Get("Home_Searching"), "Accent"),
            ConnectionState.Starting => (Loc.Get("Home_Starting"), "Accent"),
            ConnectionState.Error => (Loc.Get("Home_Error"), "Error"),
            _ => (Loc.Get("Home_Stopped"), (string?)null),
        };

        // Shell_NotifyIcon truncates tooltips at 127 characters.
        var tip = $"Ferrydpi — {stateText}";
        _icon.ToolTipText = tip.Length > 127 ? tip[..127] : tip;

        var next = IconRenderer.Render(TaskbarIsLight(), dot);
        _icon.Icon = next;
        _current?.Dispose();
        _current = next;
        UpdateMenu();
    }

    private void UpdateMenu()
    {
        var state = _controller.Status.State;
        var (key, icon) = state switch
        {
            ConnectionState.Searching => ("Home_Cancel", "Close"),
            ConnectionState.Connected or ConnectionState.Starting => ("Home_Stop", "Stop"),
            _ => ("Home_Start", "Play"),
        };
        _toggleItem.Header = Loc.Get(key);
        Controls.Ui.SetIcon(_toggleItem, (Geometry)Application.Current.FindResource("Icon." + icon));
    }

    /// <summary>One line per profile (check icon when on) between "Find strategy" and "Exit"; clicking turns it on or off.</summary>
    private void UpdateProfileItems(ContextMenu menu)
    {
        foreach (var old in _profileItems) menu.Items.Remove(old);
        _profileItems.Clear();
        var cards = _shell.Profiles.Cards.Where(c => !c.IsRemoving).ToList();
        if (cards.Count < 2) return;
        var index = menu.Items.IndexOf(_searchItem) + 1;
        var separator = new Separator { Style = (Style)Application.Current.FindResource("Tray.Separator") };
        menu.Items.Insert(index++, separator);
        _profileItems.Add(separator);
        foreach (var card in cards)
        {
            var item = Item(card.Name, card.IsEnabled ? "Check" : "CircleDashed", (_, _) => card.IsEnabled = !card.IsEnabled);
            AutomationProperties.SetName(item, $"{card.Name}: {(card.IsEnabled ? Loc.Get("Profiles_On") : Loc.Get("Profiles_Off"))}");
            menu.Items.Insert(index++, item);
            _profileItems.Add(item);
        }
    }

    private static MenuItem Item(string header, string icon, RoutedEventHandler onClick)
    {
        var item = new MenuItem { Header = header, Style = (Style)Application.Current.FindResource("Tray.MenuItem") };
        Controls.Ui.SetIcon(item, (Geometry)Application.Current.FindResource("Icon." + icon));
        item.Click += onClick;
        return item;
    }

    /// <summary>The taskbar follows "Windows mode", which can differ from the app mode.</summary>
    private static bool TaskbarIsLight()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("SystemUsesLightTheme") is int v && v == 1;
    }
}

/// <summary>Draws the tray icon into a multi-size .ico in memory.</summary>
internal static class IconRenderer
{
    private static readonly int[] Sizes = [16, 20, 24, 32, 48];

    public static System.Drawing.Icon Render(bool lightTaskbar, string? dotRole)
    {
        // Silhouette and dot colours come from the token set that matches the taskbar, not the app theme.
        var tokens = new ResourceDictionary { Source = new Uri($"pack://application:,,,/Theme/Tokens.{(lightTaskbar ? "Light" : "Dark")}.xaml") };
        var ink = new SolidColorBrush((Color)tokens["Color.Text"]);
        var dot = dotRole is null ? null : new SolidColorBrush((Color)tokens["Color." + dotRole]);
        var ship = (Geometry)Application.Current.FindResource("Icon.Ship");

        var images = Sizes.Select(size => Png(size, ship, ink, dot)).ToList();
        using var ico = new MemoryStream();
        using (var w = new BinaryWriter(ico, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write((short)0);
            w.Write((short)1);
            w.Write((short)images.Count);
            var offset = 6 + (16 * images.Count);
            for (var i = 0; i < images.Count; i++)
            {
                w.Write((byte)(Sizes[i] >= 256 ? 0 : Sizes[i]));
                w.Write((byte)(Sizes[i] >= 256 ? 0 : Sizes[i]));
                w.Write((byte)0);
                w.Write((byte)0);
                w.Write((short)1);
                w.Write((short)32);
                w.Write(images[i].Length);
                w.Write(offset);
                offset += images[i].Length;
            }

            foreach (var image in images) w.Write(image);
        }

        ico.Position = 0;
        var small = GetSystemMetrics(49); // SM_CXSMICON, already scaled for the current DPI.
        return new System.Drawing.Icon(ico, small, small);
    }

    private static byte[] Png(int size, Geometry ship, Brush ink, Brush? dot)
    {
        var scale = size / 24.0;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var r = size * 0.2;
            var centre = new Point(size - r, size - r);
            if (dot is not null)
            {
                // Cut a gap around the dot so it reads as a badge, not part of the hull.
                dc.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude,
                    new RectangleGeometry(new Rect(0, 0, size, size)), new EllipseGeometry(centre, r + (size / 16.0), r + (size / 16.0))));
            }

            dc.PushTransform(new ScaleTransform(scale, scale));
            dc.DrawGeometry(null, new Pen(ink, size <= 20 ? 2.4 : 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, ship);
            dc.Pop();
            if (dot is not null)
            {
                dc.Pop();
                dc.DrawEllipse(dot, null, centre, r, r);
            }
        }

        var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
}
