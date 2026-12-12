#if DEBUG
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Ferrydpi.App.ViewModels;
using Ferrydpi.Core.Settings;

namespace Ferrydpi.App.Services;

/// <summary>
/// Debug-only visual check: "Ferrydpi.exe --snap &lt;dir&gt;" renders every page in light and dark
/// theme to PNG files and exits. Settings are restored afterwards.
/// </summary>
internal static class SnapshotRunner
{
    public static async Task RunAsync(Window window, ShellViewModel shell, SettingsStore settings, ThemeManager theme, Ferrydpi.Core.Updates.UpdateChecker updates, string dir)
    {
        Directory.CreateDirectory(dir);
        var original = settings.Current;
        Motion.Motion.OverrideEnabled(false);
        try
        {
            foreach (var light in new[] { true, false })
            {
                foreach (var dot in new[] { null, "Accent", "Success", "Error" })
                {
                    using var icon = Tray.IconRenderer.Render(light, dot);
                    using var bmp = icon.ToBitmap();
                    bmp.Save(Path.Combine(dir, $"tray-{(light ? "light" : "dark")}-{dot ?? "none"}.png"));
                }
            }

            foreach (var t in new[] { ThemePreference.Light, ThemePreference.Dark })
            {
                settings.Update(s => s.Theme = t);
                theme.Apply();
                shell.ShowFirstRun = true;
                shell.FirstRun.Step = 0;
                await Save(window, Path.Combine(dir, $"{t}-0-firstrun.png"));
                shell.FirstRun.Step = 2;
                await Save(window, Path.Combine(dir, $"{t}-0-firstrun3.png"));
                shell.ShowFirstRun = false;
                foreach (var page in Enum.GetValues<Page>())
                {
                    shell.Navigate(page);
                    await Save(window, Path.Combine(dir, $"{t}-{(int)page + 1}-{page}.png"));
                    if (page == Page.Profiles)
                    {
                        shell.Profiles.NewProfileCommand.Execute(null);
                        shell.Profiles.EditName = "Oyunum";
                        shell.Profiles.EditHosts = "example.com\n*.games.example.org\nnot a domain\nexample.com";
                        shell.Profiles.EditIpsets = "203.0.113.0/24";
                        await Save(window, Path.Combine(dir, $"{t}-{(int)page + 1}-{page}-editor.png"));
                        shell.Profiles.CancelEditCommand.Execute(null);
                    }

                    if (page == Page.Finder)
                    {
                        settings.Update(s => s.AdvancedMode = true);
                        await Save(window, Path.Combine(dir, $"{t}-{(int)page + 1}-{page}-advanced-top.png"));
                        if (FindScroll(window) is { } fs)
                        {
                            fs.ScrollToEnd();
                            await Save(window, Path.Combine(dir, $"{t}-{(int)page + 1}-{page}-advanced.png"));
                            fs.ScrollToHome();
                        }

                        settings.Update(s => s.AdvancedMode = original.AdvancedMode);
                    }

                    if (page == Page.Settings && FindScroll(window) is { } scroll)
                    {
                        scroll.ScrollToVerticalOffset(scroll.ScrollableHeight / 2);
                        await Save(window, Path.Combine(dir, $"{t}-{(int)page + 1}-{page}-mid.png"));
                        scroll.ScrollToEnd();
                        await Save(window, Path.Combine(dir, $"{t}-{(int)page + 1}-{page}-end.png"));
                        scroll.ScrollToHome();
                    }
                }

                // Update notice: banner on Home, dot next to About.
                var offer = new Ferrydpi.Core.Updates.UpdateManifest { Version = "9.9.9", Notes = { ["tr"] = "Önizleme", ["en"] = "Preview" } };
                updates.ShowForPreview(new Ferrydpi.Core.Updates.UpdateCheckResult(Ferrydpi.Core.Updates.UpdateCheckOutcome.Available, offer));
                shell.Navigate(Page.Finder);
                shell.Navigate(Page.Home);
                await Save(window, Path.Combine(dir, $"{t}-9-update-banner.png"));
                updates.ShowForPreview(new Ferrydpi.Core.Updates.UpdateCheckResult(Ferrydpi.Core.Updates.UpdateCheckOutcome.UpToDate));

                shell.Navigate(Page.Home);
            }

            theme.HighContrastOverride = true;
            theme.Apply();
            foreach (var page in new[] { Page.Home, Page.Finder, Page.Settings })
            {
                shell.Navigate(page);
                await Save(window, Path.Combine(dir, $"HighContrast-{page}.png"));
            }

            theme.HighContrastOverride = null;
            theme.Apply();
            shell.Navigate(Page.Home);

            // Real start without elevation: expect the "administrator rights" error flow.
            await shell.Home.PrimaryCommand.ExecuteAsync(null);
            await Save(window, Path.Combine(dir, "Dark-6-HomeAfterStart.png"));
            shell.Navigate(Page.Finder);
            await Save(window, Path.Combine(dir, "Dark-7-FinderAfterStart.png"));
        }
        finally
        {
            settings.Update(s =>
            {
                s.Theme = original.Theme;
                s.FirstRunCompleted = original.FirstRunCompleted;
                s.AdvancedMode = original.AdvancedMode;
            });
            Application.Current.Shutdown(0);
        }
    }

    /// <summary>The visible page's scroll viewer (the last one in the tree is the page content).</summary>
    private static System.Windows.Controls.ScrollViewer? FindScroll(DependencyObject root)
    {
        System.Windows.Controls.ScrollViewer? found = null;
        var stack = new Stack<DependencyObject>([root]);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            if (node is System.Windows.Controls.ScrollViewer { IsVisible: true, ScrollableHeight: > 0 } sv) found = sv;
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++) stack.Push(VisualTreeHelper.GetChild(node, i));
        }

        return found;
    }

    private static async Task Save(Window window, string path)
    {
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        await Task.Delay(400);
        var dpi = VisualTreeHelper.GetDpi(window);
        var element = (FrameworkElement)window.Content;
        var bmp = new RenderTargetBitmap(
            (int)(element.ActualWidth * dpi.DpiScaleX), (int)(element.ActualHeight * dpi.DpiScaleY),
            dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        var bg = new DrawingVisual();
        using (var dc = bg.RenderOpen())
        {
            dc.DrawRectangle((Brush)window.FindResource("Brush.Background"), null, new Rect(0, 0, element.ActualWidth, element.ActualHeight));
        }

        bmp.Render(bg);
        bmp.Render(element);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        await using var file = File.Create(path);
        encoder.Save(file);
    }
}
#endif
