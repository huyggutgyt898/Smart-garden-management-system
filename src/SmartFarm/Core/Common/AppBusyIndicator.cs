using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace SmartFarm.Core.Common;

public static class AppBusyIndicator
{
    private static readonly object Sync = new();
    private static readonly SortedDictionary<long, string> ActiveOperations = new();
    private static long nextOperationId;

    public static event EventHandler<AppBusyChangedEventArgs>? Changed;

    public static bool IsBusy
    {
        get
        {
            lock (Sync)
                return ActiveOperations.Count > 0;
        }
    }

    public static BusyOperation Begin(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            throw new ArgumentException("A busy operation message is required.", nameof(message));

        long id;
        AppBusyChangedEventArgs state;
        lock (Sync)
        {
            id = ++nextOperationId;
            ActiveOperations.Add(id, message);
            state = CurrentState();
        }

        Changed?.Invoke(null, state);
        return new BusyOperation(id);
    }

    internal static void Update(long id, string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            throw new ArgumentException("A busy operation message is required.", nameof(message));

        AppBusyChangedEventArgs? state = null;
        lock (Sync)
        {
            if (ActiveOperations.ContainsKey(id))
            {
                ActiveOperations[id] = message;
                state = CurrentState();
            }
        }

        if (state is not null)
            Changed?.Invoke(null, state);
    }

    internal static void End(long id)
    {
        AppBusyChangedEventArgs state;
        lock (Sync)
        {
            ActiveOperations.Remove(id);
            state = CurrentState();
        }

        Changed?.Invoke(null, state);
    }

    private static AppBusyChangedEventArgs CurrentState() =>
        new(ActiveOperations.Count > 0, ActiveOperations.Count > 0 ? ActiveOperations.Last().Value : string.Empty);
}

public sealed class BusyOperation : IDisposable
{
    private readonly long id;
    private int disposed;

    internal BusyOperation(long id) => this.id = id;

    public void Report(string message)
    {
        if (Volatile.Read(ref disposed) == 0)
            AppBusyIndicator.Update(id, message);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 0)
            AppBusyIndicator.End(id);
    }
}

public sealed class AppBusyChangedEventArgs : EventArgs
{
    public bool IsBusy { get; }
    public string Message { get; }

    internal AppBusyChangedEventArgs(bool isBusy, string message)
    {
        IsBusy = isBusy;
        Message = message;
    }
}
