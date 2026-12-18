namespace Docket.Desktop.Presentation;

/// <summary>Cancelled when the application exits, so work that is still running (a save, a list load) stops instead of racing a closing database.</summary>
public sealed class AppShutdown : IDisposable
{
    private readonly CancellationTokenSource _source = new();

    public AppShutdown() => Token = _source.Token; // a token stays usable after the source is disposed; asking the source would throw

    public CancellationToken Token { get; }

    public void Cancel()
    {
        try
        {
            _source.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Already shut down.
        }
    }

    public void Dispose() => _source.Dispose();
}
