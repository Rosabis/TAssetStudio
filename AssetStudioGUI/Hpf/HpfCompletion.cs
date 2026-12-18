#if NET10_0_OR_GREATER
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace AssetStudioGUI;

internal static class HpfCompletion
{
    internal delegate void Progress(int total, int current, string message);
    // Native code may still hold the callback after returning or after the UI times out.
    private static Progress pending;

    internal static async Task Run(Func<Progress, int> start, TimeSpan timeout)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Progress callback = (total, current, _) =>
        {
            if (total < 0 || current < 0 || current > total || done.Task.IsCompleted) return;
            if (current == total) { done.TrySetResult(); return; }
            try { AssetStudio.Progress.Report(current, total); }
            catch (Exception) { /* UI may already be closed. Never throw into HpfSys. */ }
        };
        if (Interlocked.CompareExchange(ref pending, callback, null) != null)
            throw new InvalidOperationException("An HPF extraction is still running.");
        try
        {
            int code = start(callback);
            if (code < 0) throw new IOException($"HpfSys returned {code}.");
        }
        catch { Interlocked.CompareExchange(ref pending, null, callback); throw; }
        try { await done.Task.WaitAsync(timeout).ConfigureAwait(false); }
        finally
        {
            if (done.Task.IsCompleted) Interlocked.CompareExchange(ref pending, null, callback);
            else _ = done.Task.ContinueWith(_ => Interlocked.CompareExchange(ref pending, null, callback), TaskScheduler.Default);
        }
    }
}
#endif
