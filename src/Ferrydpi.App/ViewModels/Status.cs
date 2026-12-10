using System.Windows;
using System.Windows.Media;

namespace Ferrydpi.App.ViewModels;

public enum StatusKind { Unknown, Ok, Partial, Fail, Info }

/// <summary>A status line rendered as icon + text + role color (never color alone).</summary>
public sealed record StatusItem(StatusKind Kind, string Text)
{
    public Geometry Icon => Res.Icon(Kind switch
    {
        StatusKind.Ok => "CircleCheck",
        StatusKind.Partial => "Alert",
        StatusKind.Fail => "CircleX",
        StatusKind.Info => "Info",
        _ => "CircleDashed",
    });

    public Brush Brush => Res.Brush(Kind switch
    {
        StatusKind.Ok => "Success",
        StatusKind.Partial => "Warning",
        StatusKind.Fail => "Error",
        StatusKind.Info => "Info",
        _ => "TextSecondary",
    });
}

/// <summary>Theme resource lookups for view models (re-read after a theme switch).</summary>
public static class Res
{
    public static Geometry Icon(string name) => (Geometry)Application.Current.FindResource("Icon." + name);

    public static Brush Brush(string role) => (Brush)Application.Current.FindResource("Brush." + role);
}
