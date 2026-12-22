using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Diagnostics.ToolHelp;
using static Windows.Win32.System.Threading.THREAD_ACCESS_RIGHTS;

namespace TouchChan.Services;

/// <summary>Owns exactly one suspend count on each game thread, including threads created during the first pass.</summary>
internal sealed class GameSuspension : IDisposable
{
    private readonly Dictionary<uint, SafeFileHandle> _threads = [];

    private GameSuspension() { }

    internal static GameSuspension? TryFreeze(nint window, uint pid)
    {
        if (pid == 0 || pid == Environment.ProcessId || WindowsApi.ProcessId(window) != pid) return null;

        var suspension = new GameSuspension();
        bool complete = false;
        try
        {
            // New threads may appear between taking the snapshot and suspending their creator.
            for (int pass = 0; pass < 3; pass++)
            {
                int before = suspension._threads.Count;
                if (!suspension.FreezePass(pid)) return null;
                if (suspension._threads.Count == before) break;
            }

            complete = suspension._threads.Count > 0 && WindowsApi.ProcessId(window) == pid;
            return complete ? suspension : null;
        }
        finally
        {
            if (!complete) suspension.Dispose();
        }
    }

    private bool FreezePass(uint pid)
    {
        using var snapshot = PInvoke.CreateToolhelp32Snapshot_SafeHandle(CREATE_TOOLHELP_SNAPSHOT_FLAGS.TH32CS_SNAPTHREAD, 0);
        var entry = new THREADENTRY32 { dwSize = (uint)Marshal.SizeOf<THREADENTRY32>() };
        if (snapshot.IsInvalid || !PInvoke.Thread32First(snapshot, ref entry)) return false;
        do
        {
            uint id = entry.th32ThreadID;
            if (entry.th32OwnerProcessID != pid || _threads.ContainsKey(id)) continue;

            var thread = PInvoke.OpenThread_SafeHandle(THREAD_SUSPEND_RESUME | THREAD_QUERY_LIMITED_INFORMATION, false, id);
            if (thread.IsInvalid)
            {
                var error = (WIN32_ERROR)Marshal.GetLastPInvokeError();
                thread.Dispose();
                if (error == WIN32_ERROR.ERROR_INVALID_PARAMETER) continue; // Exited after the snapshot.
                return false;
            }

            // A thread ID may have been recycled. Never suspend a thread belonging to another process.
            if (PInvoke.GetProcessIdOfThread(thread) != pid || PInvoke.SuspendThread(thread) == uint.MaxValue)
            {
                thread.Dispose();
                return false;
            }
            _threads.Add(id, thread);
        }
        while (PInvoke.Thread32Next(snapshot, ref entry));
        return (WIN32_ERROR)Marshal.GetLastPInvokeError() == WIN32_ERROR.ERROR_NO_MORE_FILES;
    }

    public void Dispose()
    {
        foreach (var thread in _threads.Values)
        {
            PInvoke.ResumeThread(thread);
            thread.Dispose();
        }
        _threads.Clear();
    }
}
