using Microsoft.AspNetCore.Components;

namespace ArenaMonitor.Components.Shared;

/// <summary>A page that redraws itself every two seconds, reading the runs and machines afresh.</summary>
public abstract class LivePage : ComponentBase, IDisposable
{
    Timer? _timer;

    protected override void OnInitialized() =>
        _timer = new Timer(_ => InvokeAsync(StateHasChanged), null, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(2));

    public void Dispose()
    {
        _timer?.Dispose();
        GC.SuppressFinalize(this);
    }
}
