using System.Diagnostics;
using System.Runtime.ExceptionServices;

using JetBrains.Annotations;

namespace Hypercube.Utilities.Jobs;

/// <summary>
/// Runs one synchronous batch at a time. The submitting thread participates
/// in the worker budget and waits for every reader even on failure.
/// </summary>
[PublicAPI]
public sealed class JobScheduler : IDisposable
{
    private readonly object _gate = new();
    private readonly List<Thread> _workers = [];
    
    private Action<int>? _work;
    
    private ExceptionDispatchInfo? _failure;
    
    private int _count;
    private int _next;
    private int _waiting;
    private uint _generation;
    private bool _disposed;
    private int _busy;
    private long _batches;
    private long _failed;
    private long _scheduled;
    private long _joinTicks;

    /// <summary>
    /// Gets the maximum concurrency including the submitting thread.
    /// </summary>
    public int Limit { get; }

    /// <summary>
    /// Reads cumulative statistics. Join time includes only timed batches.
    /// </summary>
    public JobStatistics Statistics => new(Limit,
        Volatile.Read(ref _batches),
        Volatile.Read(ref _failed),
        Volatile.Read(ref _scheduled),
        Volatile.Read(ref _joinTicks));

    public JobScheduler(int limit)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        Limit = limit;
    }

    /// <summary>
    /// Processes consecutive non-overlapping ranges. No range is issued for an empty input.
    /// </summary>
    public void RunChunks(int count, int batchSize, Action<ChunkJob> action)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);
        ArgumentNullException.ThrowIfNull(action);
        
        var batches = count == 0 ? 0 : (count - 1) / batchSize + 1;
        
        Run(batches, index =>
        {
            var offset = index * batchSize;
            action(new ChunkJob(index, offset, int.Min(count - offset, batchSize)));
        });
    }

    /// <summary>
    /// Executes one action per index and returns the optional join duration in stopwatch ticks.
    /// Nested or concurrent acquisition of this scheduler is rejected.
    /// </summary>
    public long Run(int count, Action<int> work, bool measureWait = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentNullException.ThrowIfNull(work);
        
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            throw new InvalidOperationException("The scheduler is already running a batch.");

        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            
            _batches++;
            _scheduled += count;
            
            try
            {
                var ticks = ExecuteBatch(count, work, measureWait);
                _joinTicks += ticks;
                return ticks;
            }
            catch
            {
                _failed++;
                throw;
            }
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    private long ExecuteBatch(int count, Action<int> work, bool measureWait)
    {
        if (count <= 1 || Limit == 1)
        {
            for (var i = 0; i < count; i++)
                work(i);
            
            return 0;
        }

        EnsureWorkers();
        
        lock (_gate)
        {
            _work = work;
            _count = count;
            _next = -1;
            _waiting = _workers.Count;
            _failure = null;
            _generation++;
            
            Monitor.PulseAll(_gate);
        }

        Execute();
        
        var joinStart = measureWait ? Stopwatch.GetTimestamp() : 0;
        lock (_gate)
        {
            while (_waiting != 0)
                Monitor.Wait(_gate);
            
            _work = null;
            
            var failure = _failure;
            _failure = null;
            
            failure?.Throw();
        }
        
        return measureWait ? Stopwatch.GetTimestamp() - joinStart : 0;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            throw new InvalidOperationException("Cannot dispose an active scheduler.");

        try
        {
            StopWorkers();
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    private void StopWorkers()
    {
        lock (_gate)
        {
            if (_disposed)
                return;
            
            _disposed = true;
            
            Monitor.PulseAll(_gate);
        }

        foreach (var worker in _workers)
            worker.Join();
        
        _workers.Clear();
    }

    private void EnsureWorkers()
    {
        if (_workers.Count != 0)
            return;
        
        try
        {
            _workers.EnsureCapacity(Limit - 1);
            
            for (var i = 1; i < Limit; i++)
            {
                var worker = new Thread(Work) { IsBackground = true, Name = "Hypercube job worker" };
                worker.Start();
                
                _workers.Add(worker);
            }
        }
        catch
        {
            StopWorkers();
            throw;
        }
    }

    private void Work()
    {
        uint generation = 0;
        
        while (true)
        {
            lock (_gate)
            {
                while (!_disposed && _generation == generation)
                    Monitor.Wait(_gate);
                
                if (_disposed)
                    return;
                
                generation = _generation;
            }

            Execute();
            
            lock (_gate)
            {
                if (--_waiting == 0)
                    Monitor.PulseAll(_gate);
            }
        }
    }

    private void Execute()
    {
        try
        {
            while (Volatile.Read(ref _failure) is null)
            {
                var index = Interlocked.Increment(ref _next);
                if ((uint) index >= (uint) _count)
                    return;
                
                _work!(index);
            }
        }
        catch (Exception error)
        {
            Interlocked.CompareExchange(ref _failure, ExceptionDispatchInfo.Capture(error), null);
        }
    }
}
