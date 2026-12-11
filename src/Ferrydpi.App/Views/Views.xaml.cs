using System.Collections.Specialized;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Ferrydpi.App.ViewModels;

namespace Ferrydpi.App.Views;

public partial class HomeView : UserControl
{
    public HomeView() => InitializeComponent();
}

public partial class FinderView : UserControl
{
    public FinderView() => InitializeComponent();
}

public partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();
}

public partial class ProfilesView : UserControl
{
    public ProfilesView() => InitializeComponent();
}

public partial class HelpView : UserControl
{
    public HelpView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is ViewModels.HelpViewModel vm) vm.TopicRequested += (_, topic) => Dispatcher.BeginInvoke(() => ScrollTo(topic), System.Windows.Threading.DispatcherPriority.Loaded);
        };
    }

    private void ScrollTo(ViewModels.HelpTopic topic)
    {
        TopicList.UpdateLayout();
        if (TopicList.ItemContainerGenerator.ContainerFromItem(topic) is System.Windows.FrameworkElement el)
        {
            var y = el.TransformToAncestor(Scroll).Transform(new System.Windows.Point(0, 0)).Y;
            Scroll.ScrollToVerticalOffset(Scroll.VerticalOffset + y - 16);
        }
    }
}

public partial class AboutView : UserControl
{
    public AboutView() => InitializeComponent();
}

public partial class FirstRunView : UserControl
{
    public FirstRunView() => InitializeComponent();
}

public partial class LogsView : UserControl
{
    // Rows already highlighted; recycled containers must not replay slideHighlight.
    private static readonly ConditionalWeakTable<LogRow, object> Played = new();
    private ScrollViewer? _scroll;
    private bool _follow = true;

    public LogsView()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            _scroll ??= FindScroll(List);
            if (_scroll is not null)
            {
                _scroll.ScrollChanged += (_, e) =>
                {
                    // Follow new rows only while the user is at the bottom.
                    if (e.ExtentHeightChange == 0) _follow = _scroll.VerticalOffset >= _scroll.ScrollableHeight - 4;
                };
            }

            ScrollToEnd();
        };
        ((INotifyCollectionChanged)List.Items).CollectionChanged += (_, e) =>
        {
            if (e.Action == NotifyCollectionChangedAction.Add && _follow) ScrollToEnd();
        };
    }

    private void ScrollToEnd() => _scroll?.ScrollToEnd();

    private void OnRowLoaded(object sender, RoutedEventArgs e)
    {
        var border = (Border)sender;
        border.Background = Brushes.Transparent;
        if (border.DataContext is LogRow { IsLive: true } row && !Played.TryGetValue(row, out _))
        {
            Played.Add(row, new object());
            Motion.Motion.SlideHighlight(border);
        }
    }

    private static ScrollViewer? FindScroll(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is ScrollViewer sv) return sv;
            if (FindScroll(child) is { } found) return found;
        }

        return null;
    }
}
