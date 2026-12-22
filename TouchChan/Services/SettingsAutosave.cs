using System.IO;
using R3;
using TouchChan.Models;

namespace TouchChan.Services;

/// <summary>Coalesce edits on the UI thread. Hiding or closing the library flushes the pending edit.</summary>
internal sealed class SettingsAutosave : IDisposable
{
    private readonly IDisposable _subscription;
    private readonly Action _save;
    private bool _pending;

    internal SettingsAutosave(string file, Observable<Unit> changes, Func<AppSettings> snapshot,
        SynchronizationContext ui, Action<Exception> onError)
    {
        _save = () =>
        {
            try { snapshot().Save(file); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { onError(ex); }
        };

        _subscription = changes.Do(_ => _pending = true)
            .Debounce(TimeSpan.FromMilliseconds(350))
            .ObserveOn(ui)
            .Subscribe(_ => Flush());
    }

    internal void Flush()
    {
        if (!_pending) return;
        _pending = false;
        _save();
    }

    public void Dispose()
    {
        _subscription.Dispose();
        Flush();
    }
}
