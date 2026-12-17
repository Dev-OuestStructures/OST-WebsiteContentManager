namespace WebsiteContentManager.Desktop.Services;

/// <summary>
/// Lance une action après une courte pause, sur le fil de l'appelant : chaque
/// nouvel appel annule le précédent (recherche pendant la frappe).
/// </summary>
internal sealed class Debouncer(TimeSpan delay) : IDisposable
{
    private CancellationTokenSource? pending;

    public void Run(Action action)
    {
        Cancel();
        pending = new CancellationTokenSource();
        var token = pending.Token;
        _ = Task.Delay(delay, token).ContinueWith(
            _ => action(),
            token,
            TaskContinuationOptions.OnlyOnRanToCompletion,
            TaskScheduler.FromCurrentSynchronizationContext());
    }

    /// <summary>L'action en attente ne sera pas lancée.</summary>
    public void Cancel()
    {
        pending?.Cancel();
        pending?.Dispose();
        pending = null;
    }

    public void Dispose() => Cancel();
}
