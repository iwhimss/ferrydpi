using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Ferrydpi.App.Services;
using Ferrydpi.App.ViewModels;
using M = Ferrydpi.App.Motion.Motion;

namespace Ferrydpi.App;

public partial class ShellWindow : Window
{
    private const int WmNcHitTest = 0x0084;
    private const int WmNcLButtonDown = 0x00A1;
    private const int WmNcLButtonUp = 0x00A2;
    private const int WmNcMouseMove = 0x00A0;
    private const int WmNcMouseLeave = 0x02A2;
    private const int HtMaxButton = 9;

    private readonly ShellViewModel _vm;
    private DialogRequest? _shownDialog;

    public ShellWindow(ShellViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        vm.PropertyChanged += OnVmChanged;
        vm.Dialogs.PropertyChanged += OnDialogChanged;
        StateChanged += (_, _) => OnStateChanged();
        SourceInitialized += (_, _) => HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(WndProc);
        Loaded += (_, _) => MovePill(animate: false);
        PreviewKeyDown += OnPreviewKeyDown;
    }

    /// <summary>Raised when the user closes the window; the app decides between tray and exit.</summary>
    public event EventHandler<CancelEventArgs>? CloseRequested;

    public void BringToFront()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        CloseRequested?.Invoke(this, e);
        base.OnClosing(e);
    }

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellViewModel.Current)) MovePill(animate: true);
    }

    /// <summary>depthStack: the selection pill springs to the new tab (380 ms).</summary>
    private void MovePill(bool animate)
    {
        var y = (int)_vm.Current * 48.0;
        NavPillMove.BeginAnimation(TranslateTransform.YProperty, M.To(y, animate ? 380 : 0, M.Spring));
    }

    private async void OnDialogChanged(object? sender, PropertyChangedEventArgs e)
    {
        var next = _vm.Dialogs.Current;
        if (next is not null)
        {
            _shownDialog = next;
            DialogLayer.DataContext = next;
            DialogLayer.Visibility = Visibility.Visible;
            M.PanelOpen(DialogPanel, Scrim);
            await Dispatcher.InvokeAsync(() => DialogConfirm.Focus(), System.Windows.Threading.DispatcherPriority.Input);
        }
        else if (_shownDialog is not null)
        {
            _shownDialog = null;
            await M.PanelClose(DialogPanel, Scrim);
            if (_vm.Dialogs.Current is null) DialogLayer.Visibility = Visibility.Collapsed;
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _vm.Dialogs.Current is { } dialog)
        {
            dialog.CancelCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnStateChanged()
    {
        // A maximized chrome window overhangs the screen by the resize border; pad it back in.
        Root.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
        MaxButton.SetResourceReference(Controls.Ui.IconProperty, WindowState == WindowState.Maximized ? "Icon.Restore" : "Icon.Maximize");
    }

    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximize(object sender, RoutedEventArgs e) => ToggleMaximize();

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private void ToggleMaximize() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    /// <summary>Reports the maximize button as HTMAXBUTTON so Windows 11 shows Snap Layouts on hover.</summary>
    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case WmNcHitTest when OverMaxButton(lParam):
                handled = true;
                return HtMaxButton;
            case WmNcLButtonDown when wParam == HtMaxButton:
                handled = true;
                break;
            case WmNcLButtonUp when wParam == HtMaxButton:
                handled = true;
                ToggleMaximize();
                break;
            case WmNcMouseMove:
                MaxButton.Background = wParam == HtMaxButton ? (Brush)FindResource("Brush.Hover") : Brushes.Transparent;
                break;
            case WmNcMouseLeave:
                MaxButton.Background = Brushes.Transparent;
                break;
        }

        return IntPtr.Zero;
    }

    private bool OverMaxButton(IntPtr lParam)
    {
        if (!MaxButton.IsVisible) return false;
        var x = (short)((long)lParam & 0xFFFF);
        var y = (short)(((long)lParam >> 16) & 0xFFFF);
        try
        {
            var p = MaxButton.PointFromScreen(new Point(x, y));
            return p.X >= 0 && p.Y >= 0 && p.X < MaxButton.ActualWidth && p.Y < MaxButton.ActualHeight;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
