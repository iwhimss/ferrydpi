using System.Windows;
using Ferrydpi.Core.Lifecycle;
using Microsoft.Extensions.DependencyInjection;

namespace Ferrydpi.App;

/// <summary>Service registration and startup wiring, kept out of App.xaml.cs so phases can extend it.</summary>
internal static class Composition
{
    public static void Register(IServiceCollection services)
    {
        services.AddSingleton<ShellWindow>();
    }

    public static void Start(Application app, IServiceProvider services, SingleInstance singleInstance, string[] args)
    {
        var shell = services.GetRequiredService<ShellWindow>();
        app.MainWindow = shell;
        singleInstance.ActivationRequested += (_, _) => app.Dispatcher.Invoke(shell.BringToFront);
        singleInstance.StartListening();
        shell.Show();
    }

    public static void Stop(IServiceProvider services)
    {
    }
}
