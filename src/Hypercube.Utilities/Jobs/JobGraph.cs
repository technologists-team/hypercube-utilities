using JetBrains.Annotations;

namespace Hypercube.Utilities.Jobs;

/// <summary>
/// Builds and validates a dependency graph before executing any work. Each wave
/// completes before its dependents start. A failed wave cancels all remaining waves.
/// </summary>
[PublicAPI]
public sealed class JobGraph
{
    private readonly List<Node> _jobs = [];
    private readonly List<AccessMask> _effects = [];
    private readonly List<HashSet<int>> _dependencies = [];
    
    private Wave[]? _plan;
    private int _running;

    /// <summary>
    /// Registers work and returns a graph-local dependency handle.
    /// </summary>
    public JobHandle Add(Action action) =>
        Add(action, AccessMask.Unknown);

    /// <summary>
    /// Orders conflicting jobs by insertion while retaining explicit dependencies.
    /// </summary>
    public JobHandle Add(Action action, AccessMask effects)
    {
        ArgumentNullException.ThrowIfNull(action);
        return AddRanges(static () => 1, _ => action(), effects);
    }

    /// <summary>
    /// Gets the current range count once on the caller before dispatching the wave.
    /// </summary>
    public JobHandle AddRanges(Func<int> count, Action<int> execute, AccessMask effects)
    {
        ArgumentNullException.ThrowIfNull(count);
        ArgumentNullException.ThrowIfNull(execute);
        
        EnsureBuilding();
        
        ArgumentNullException.ThrowIfNull(effects);
        
        var handle = new JobHandle(this, _jobs.Count);
        
        HashSet<int> prerequisites = [];
        
        for (var index = 0; index < _effects.Count; index++)
        {
            if (effects.ConflictsWith(_effects[index]))
                prerequisites.Add(index);
        }

        _effects.Add(effects);
        _jobs.Add(new Node(count, execute, effects.IsUnknown));
        _dependencies.Add(prerequisites);
        
        return handle;
    }

    /// <summary>
    /// Requires the prerequisite to finish successfully before the consumer starts.
    /// </summary>
    public void DependsOn(JobHandle consumer, JobHandle prerequisite)
    {
        EnsureBuilding();
        
        if (consumer.Graph != this || prerequisite.Graph != this)
            throw new ArgumentException("Both handles must belong to this graph.");

        _dependencies[consumer.Index].Add(prerequisite.Index);
    }

    /// <summary>
    /// Seals the graph and joins all started work. A sealed graph can be replayed.
    /// </summary>
    public void Run(JobScheduler scheduler)
    {
        ArgumentNullException.ThrowIfNull(scheduler);
        
        if (Interlocked.Exchange(ref _running, 1) != 0)
            throw new InvalidOperationException("The graph is already running.");

        try
        {
            _plan ??= Build();
            
            foreach (var wave in _plan)
                wave.Run(scheduler);
        }
        finally
        {
            Volatile.Write(ref _running, 0);
        }
    }

    /// <summary>Validates dependencies before the first simulation step.</summary>
    public void Seal()
    {
        if (Volatile.Read(ref _running) != 0)
            throw new InvalidOperationException("The graph is already running.");

        _plan ??= Build();
    }

    private void EnsureBuilding()
    {
        if (_plan is not null || Volatile.Read(ref _running) != 0)
            throw new InvalidOperationException("The graph has been sealed.");
    }

    private Wave[] Build()
    {
        var remaining = new int[_jobs.Count];
        var successors = new List<int>?[_jobs.Count];
        
        List<int> ready = [];
        
        for (var i = 0; i < _jobs.Count; i++)
        {
            remaining[i] = _dependencies[i].Count;
            
            if (remaining[i] == 0)
                ready.Add(i);

            foreach (var dependency in _dependencies[i])
                (successors[dependency] ??= []).Add(i);
        }

        List<Wave> waves = [];
        var planned = 0;
        
        while (ready.Count != 0)
        {
            var actions = new Node[ready.Count];
            
            List<int> next = [];
            for (var i = 0; i < ready.Count; i++)
            {
                var index = ready[i];
                
                actions[i] = _jobs[index];
                
                if (successors[index] is not { } children)
                    continue;

                next.AddRange(children.Where(child => --remaining[child] == 0));
            }

            planned += actions.Length;
            
            waves.Add(new Wave(actions));
            ready = next;
        }

        return planned != _jobs.Count ? throw new InvalidOperationException("A job dependency cycle prevents execution.") : waves.ToArray();
    }

    private readonly record struct Node(Func<int> Count, Action<int> Execute, bool OnCaller);

    private sealed class Wave
    {
        private readonly Node[] _nodes;
        private readonly int[] _ends;
        private readonly Action<int> _execute;

        public Wave(Node[] nodes)
        {
            _nodes = nodes;
            _ends = new int[nodes.Length];
            _execute = nodes.Length == 1 && nodes[0].OnCaller ? ExecuteSerial : Execute;
        }

        public void Run(JobScheduler scheduler)
        {
            var total = 0;
            for (var i = 0; i < _nodes.Length; i++)
            {
                var count = _nodes[i].Count();
                
                ArgumentOutOfRangeException.ThrowIfNegative(count);
                
                total = checked(total + count);
                _ends[i] = total;
            }

            if (total != 0)
                scheduler.Run(_nodes[0].OnCaller ? 1 : total, _execute, measureWait: true);
        }

        // An unknown node conflicts with every other node. A single scheduled item stays on the caller.
        private void ExecuteSerial(int _)
        {
            for (var i = 0; i < _ends[0]; i++)
                _nodes[0].Execute(i);
        }

        private void Execute(int index)
        {
            // Upper bound skips empty nodes with identical end offsets.
            var first = 0;
            var last = _ends.Length;
            
            while (first < last)
            {
                var middle = first + (last - first) / 2;
                if (_ends[middle] <= index)
                {
                    first = middle + 1;
                    continue;
                }

                last = middle;
            }

            _nodes[first].Execute(first == 0 ? index : index - _ends[first - 1]);
        }
    }
}
