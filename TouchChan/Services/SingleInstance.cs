using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using R3;
using Windows.Win32;

namespace TouchChan.Services;

/// <summary>One launcher per desktop session. An empty line requests the library, otherwise the line is an absolute game path.</summary>
internal sealed class SingleInstance : IDisposable
{
    private readonly Mutex _instance;
    private readonly string _pipe;
    internal bool IsPrimary { get; }

    internal SingleInstance(string name)
    {
        using var process = Process.GetCurrentProcess();
        _pipe = $"{name}.{process.SessionId}";
        _instance = new Mutex(false, @"Local\" + _pipe, out var first);
        IsPrimary = first;
    }

    internal void Forward(string? path)
    {
        using var client = new NamedPipeClientStream(".", _pipe, PipeDirection.Out, PipeOptions.CurrentUserOnly);
        client.Connect(4000);
        // The process started by Explorer may grant the existing launcher foreground permission.
        if (PInvoke.GetNamedPipeServerProcessId(client.SafePipeHandle, out var pid))
            PInvoke.AllowSetForegroundWindow(pid);
        using var writer = new StreamWriter(client);
        writer.WriteLine(path);
    }

    internal Observable<string?> ActivationRequested => Observable.Create<string?>(async (observer, token) =>
    {
        using var server = new NamedPipeServerStream(_pipe, PipeDirection.In, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        while (!token.IsCancellationRequested)
        {
            await server.WaitForConnectionAsync(token).ConfigureAwait(false);
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromSeconds(4));
                using var reader = new StreamReader(server, leaveOpen: true);
                if (await reader.ReadLineAsync(timeout.Token).ConfigureAwait(false) is { } line)
                    observer.OnNext(line.Length == 0 ? null : line);
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
            catch (IOException ex) { Debug.WriteLine(ex); }
            finally { server.Disconnect(); }
        }
    });

    public void Dispose() => _instance.Dispose();
}
