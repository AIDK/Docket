using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Docket.Desktop.Interop;

/// <summary>
/// Makes sure only one Docket works on a data folder: two would race on the same database and each send every notification.
/// The first instance holds a named mutex and listens for a named event; a second one raises that event ("show your window")
/// and exits. A different data folder (for example the screenshot script's temporary one) is a different instance.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showEvent;
    private RegisteredWaitHandle? _registration;
    private bool _owned;

    private SingleInstance(Mutex mutex, EventWaitHandle showEvent, bool owned)
    {
        _mutex = mutex;
        _showEvent = showEvent;
        _owned = owned;
    }

    /// <summary>True when this process is the first. Call on the UI thread (the mutex is released there on exit).</summary>
    public bool IsFirst => _owned;

    public static SingleInstance Acquire(string dataFolder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataFolder);
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(dataFolder).TrimEnd('\\', '/').ToUpperInvariant())))[..16];

        // "Local\" scopes the names to this Windows session, so another signed-in user is never blocked.
        var mutex = new Mutex(initiallyOwned: true, $@"Local\Docket.Instance.{key}", out var createdNew);
        var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\Docket.Show.{key}");
        return new SingleInstance(mutex, showEvent, createdNew);
    }

    /// <summary>Asks the first instance to show its window.</summary>
    public void SignalFirstInstance() => _showEvent.Set();

    /// <summary>Calls <paramref name="onShowRequested"/> (on a pool thread) each time a later instance asks.</summary>
    public void ListenForShowRequests(Action onShowRequested)
    {
        _registration = ThreadPool.RegisterWaitForSingleObject(_showEvent, (_, _) => onShowRequested(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    public void Dispose()
    {
        _registration?.Unregister(null);
        if (_owned)
        {
            _owned = false;
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // Released from another thread; the process is ending and Windows frees it.
            }
        }

        _mutex.Dispose();
        _showEvent.Dispose();
    }
}
