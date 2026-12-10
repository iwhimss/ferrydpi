using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ferrydpi.App.Services;

/// <summary>An in-window dialog request; the shell renders it with panelOpen.</summary>
public sealed partial class DialogRequest : ObservableObject
{
    private readonly TaskCompletionSource<bool> _result = new();

    public required string Title { get; init; }

    public required string Body { get; init; }

    public IReadOnlyList<string> Items { get; init; } = [];

    public required string ConfirmText { get; init; }

    public string? CancelText { get; init; }

    public bool IsDanger { get; init; }

    public Task<bool> Result => _result.Task;

    [RelayCommand]
    private void Confirm() => _result.TrySetResult(true);

    [RelayCommand]
    private void Cancel() => _result.TrySetResult(false);
}

/// <summary>Shows one dialog at a time inside the shell window.</summary>
public sealed partial class DialogService : ObservableObject
{
    [ObservableProperty]
    private DialogRequest? _current;

    public async Task<bool> ShowAsync(DialogRequest request)
    {
        while (Current is { } busy) await busy.Result;
        Current = request;
        try
        {
            return await request.Result;
        }
        finally
        {
            Current = null;
        }
    }
}
