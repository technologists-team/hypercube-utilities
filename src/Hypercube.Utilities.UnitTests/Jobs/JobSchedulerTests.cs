using Hypercube.Utilities.Jobs;

namespace Hypercube.Utilities.UnitTests.Jobs;

[TestFixture]
public sealed class JobSchedulerTests
{
    private static readonly int[] Limits = [1, 2, 4];

    [TestCase(2), TestCase(4)]
    public void HandleDiamondWaitsForConcurrentBranchesAndReplaysAfterFailure(int limit)
    {
        using var scheduler = new JobScheduler(limit);
        using var barrier = new Barrier(2);
        
        var graph = new JobGraph();
        
        var outputs = new int[2];
        
        var seed = 0;
        var published = 0;
        
        var fail = false;
        
        var source = graph.Add(() => seed++, new AccessMask(ResourceAccess.Write(new object())));
        
        var left = Branch(0);
        var right = Branch(1);
        
        var consumer = graph.Add(() => published = outputs.Sum(), new AccessMask(ResourceAccess.Write(new object())));
        
        graph.DependsOn(consumer, left);
        graph.DependsOn(consumer, right);
        
        Assert.Throws<ArgumentException>(() => graph.DependsOn(consumer, default));
        Assert.Throws<ArgumentException>(() => graph.DependsOn(consumer, new JobGraph().Add(() => { })));
        
        graph.Run(scheduler);
        
        Assert.That(published, Is.EqualTo(3));
        
        fail = true;
        
        Assert.Throws<ApplicationException>(() => graph.Run(scheduler));
        
        using (Assert.EnterMultipleScope())
        {
            Assert.That(published, Is.EqualTo(3));
            Assert.That(outputs, Is.EqualTo(new[] { 2, 2 }));
        }

        fail = false;
        
        graph.Run(scheduler);
        
        Assert.That(published, Is.EqualTo(9));
        return;

        JobHandle Branch(int slot)
        {
            var branch = graph.Add(() =>
            {
                if (!barrier.SignalAndWait(TimeSpan.FromSeconds(5)))
                    throw new TimeoutException("Independent branches did not enter the same wave.");
                
                if (fail && slot == 1)
                    throw new ApplicationException();
                
                outputs[slot] = seed * (slot + 1);
            }, new AccessMask(ResourceAccess.Write(outputs, slot, 1)));
            
            graph.DependsOn(branch, source);
            
            return branch;
        }
    }

    [TestCaseSource(nameof(Limits))]
    public void RangeNodesShareAWaveAndPublishOnlyAfterEveryRange(int limit)
    {
        using var scheduler = new JobScheduler(limit);
        var graph = new JobGraph();
        
        var left = new int[17];
        var right = new int[9];
        
        var published = 0;
        
        var independent = new AccessMask(ResourceAccess.Read(new object()));
        
        var state = new TestState();

        graph.AddRanges(
            () => state.Count,
            i => Interlocked.Increment(ref left[i]),
            new AccessMask(ResourceAccess.Write(left))
        );
        
        graph.AddRanges(static () => 0, _ =>
            throw new InvalidOperationException(), independent
        );
       
        graph.AddRanges(() => right.Length, i =>
        {
            if (state.Fail && i == 3)
                throw new ApplicationException();

            Interlocked.Increment(ref right[i]);
        }, new AccessMask(ResourceAccess.Write(right)));
        
        graph.Add(() => published = left.Sum() + right.Sum(), new AccessMask(ResourceAccess.Read(left), ResourceAccess.Read(right)));
        graph.Seal();
        graph.Run(scheduler);
        
        Assert.That(published, Is.EqualTo(9));
        
        state.Count = left.Length;
        
        graph.Run(scheduler);
        
        using (Assert.EnterMultipleScope())
        {
            Assert.That(published, Is.EqualTo(35));
            Assert.That(left, Is.All.EqualTo(1));
            Assert.That(right, Is.All.EqualTo(2));
            Assert.That(scheduler.Statistics.Batches, Is.EqualTo(4));
            Assert.That(scheduler.Statistics.Scheduled, Is.EqualTo(37));
        }
        
        published = 0;
        
        state.Fail = true;
        
        Assert.Throws<ApplicationException>(() => graph.Run(scheduler));
        Assert.That(published, Is.Zero);
    }

    [Test]
    public void UnknownRangesRunInOrderOnTheOwnerAndStopAtFirstFailure()
    {
        using var scheduler = new JobScheduler(4);
        var graph = new JobGraph();
  
        var published = false;
        
        var state = new TestState
        {
            Next = 0,
            Limit = 4
        };

        graph.AddRanges(() => 8, index =>
        {
            Assert.That(index, Is.EqualTo(state.Next));

            if (index == state.Limit)
                throw new ApplicationException();

            state.Next++;
        }, AccessMask.Unknown);
        
        graph.Add(() => published = true, new AccessMask(ResourceAccess.Read(new object())));
        
        Assert.Throws<ApplicationException>(() => graph.Run(scheduler));
        
        using (Assert.EnterMultipleScope())
        {
            Assert.That(state.Next, Is.EqualTo(4));
            Assert.That(published, Is.False);
        }

        state.Next = 0;
        state.Limit = 8;
        
        graph.Run(scheduler);
        
        using (Assert.EnterMultipleScope())
        {
            Assert.That(state.Next, Is.EqualTo(8));
            Assert.That(published, Is.True);
        }
    }

    [Test]
    public void AccessMasksOrderAliasesAndUnknownEffects()
    {
        var rows = new object();
        
        var read = new AccessMask(ResourceAccess.Read(rows));
        var left = new AccessMask(ResourceAccess.Write(rows, 0, 8));
        var right = new AccessMask(ResourceAccess.Write(rows, 8, 8));
        var last = new AccessMask(ResourceAccess.Write(rows, int.MaxValue, 1));
        
        using (Assert.EnterMultipleScope())
        {
            Assert.That(read.ConflictsWith(last), Is.True);
            Assert.That(last.ConflictsWith(new AccessMask(ResourceAccess.Read(rows, 0, int.MaxValue))), Is.False);
            Assert.That(read.ConflictsWith(read), Is.False);
            Assert.That(left.ConflictsWith(right), Is.False);
            Assert.That(read.ConflictsWith(right), Is.True);
            Assert.That(right.ConflictsWith(read), Is.True);
            Assert.That(left.ConflictsWith(new AccessMask(ResourceAccess.Write(rows, 7, 2))), Is.True);
            Assert.That(AccessMask.Unknown.ConflictsWith(read), Is.True);
        }
        
        Assert.Throws<ArgumentException>(() => ResourceAccess.Read(1));
        Assert.Throws<ArgumentNullException>(() =>
        {
            _ = new AccessMask(default(ResourceAccess));
        });

        foreach (var shared in new[] { new Random(0), new List<int>(), new object(), typeof(JobScheduler) })
        {
            var writer = new AccessMask(ResourceAccess.Write(rows, 0, 8), ResourceAccess.Write(shared));
            var reader = new AccessMask(ResourceAccess.Write(rows, 8, 8), ResourceAccess.Read(shared));
            Assert.That(writer.ConflictsWith(reader), Is.True);
        }

        using var scheduler = new JobScheduler(4);
        var graph = new JobGraph();
        
        var count = 0;
        var published = 0;
        
        graph.Add(() => Interlocked.Increment(ref count), left);
        graph.Add(() => Interlocked.Increment(ref count), right);
        graph.Add(() => published = count, read);
        graph.Add(() => count = 0);
        graph.Run(scheduler);
        
        using (Assert.EnterMultipleScope())
        {
            Assert.That(published, Is.EqualTo(2));
            Assert.That(count, Is.Zero);
        }
    }

    [TestCaseSource(nameof(Limits))]
    public void RangesCoverEveryRowOnceAndNestedWorkIsRejected(int limit)
    {
        using var scheduler = new JobScheduler(limit);
        
        foreach (var length in new[] { 0, 1, 15, 16, 17, 33, 255 })
        {
            var visits = new int[length];
            scheduler.RunChunks(length, 16, job =>
            {
                for (var i = job.Offset; i < job.Offset + job.Count; i++)
                    Interlocked.Increment(ref visits[i]);
            });
            
            Assert.That(visits, Is.All.EqualTo(1));
        }
        
        AssertNestedRunIsRejected(scheduler);
        
        Assert.Throws<ApplicationException>(() => scheduler.Run(8, _ => throw new ApplicationException()));
        
        var count = 0;
        
        scheduler.Run(8, _ => Interlocked.Increment(ref count));
        
        Assert.That(count, Is.EqualTo(8));
        
        var stats = scheduler.Statistics;
        
        using (Assert.EnterMultipleScope())
        {
            Assert.That(stats.Limit, Is.EqualTo(limit));
            Assert.That(stats.Failures, Is.EqualTo(2));
            Assert.That(stats.Batches, Is.EqualTo(10));
            Assert.That(stats.Scheduled, Is.EqualTo(1 + 1 + 1 + 2 + 3 + 16 + 1 + 8 + 8));
            Assert.That(scheduler.Statistics, Is.EqualTo(stats));
        }
    }

    [TestCaseSource(nameof(Limits))]
    public void DependencyFailuresAndCyclesPreventPublication(int limit)
    {
        using var scheduler = new JobScheduler(limit);
        var graph = new JobGraph();
        
        var ready = 0;
        var published = 0;
        var state = new TestState();
        
        var a = graph.Add(() => Interlocked.Increment(ref ready));
        var b = graph.Add(() =>
        {
            if (state.Fail)
                throw new ApplicationException();

            Interlocked.Increment(ref ready);
        });
        

        var publish = graph.Add(() => published = ready);
        
        graph.DependsOn(publish, a);
        graph.DependsOn(publish, b);
        
        graph.Run(scheduler);
        
        Assert.That(published, Is.EqualTo(2));
        
        published = 0;
        state.Fail = true;
        
        Assert.Throws<ApplicationException>(() => graph.Run(scheduler));
        Assert.That(published, Is.Zero);

        var cycle = new JobGraph();
        cycle.Add(() => published++);
        
        var x = cycle.Add(() => published++);
        var y = cycle.Add(() => published++);
        
        cycle.DependsOn(x, y);
        cycle.DependsOn(y, x);
        
        Assert.Throws<InvalidOperationException>(() => cycle.Run(scheduler));
        Assert.That(published, Is.Zero);
    }

    [Test]
    public void FailureWaitsForLastReaderBeforeReturning()
    {
        using var scheduler = new JobScheduler(2);
        using var synchronization = new FailureSynchronization();

        Assert.Throws<ApplicationException>(() => scheduler.Run(2, synchronization.Execute));
        Assert.That(synchronization.Finished, Is.True);
    }
    
    private static void AssertNestedRunIsRejected(JobScheduler scheduler)
    {
        Assert.Throws<InvalidOperationException>(
            () => scheduler.Run(1, _ => scheduler.Run(0, static _ => { }))
        );
    }
    
    private sealed class FailureSynchronization : IDisposable
    {
        private readonly ManualResetEventSlim _entered = new();
        private readonly ManualResetEventSlim _failed = new();

        public bool Finished;

        public void Execute(int index)
        {
            if (index == 0)
            {
                _entered.Set();

                if (!_failed.Wait(TimeSpan.FromSeconds(5)))
                    throw new TimeoutException();

                Finished = true;
                return;
            }

            if (!_entered.Wait(TimeSpan.FromSeconds(5)))
                throw new TimeoutException();

            _failed.Set();
            throw new ApplicationException();
        }

        public void Dispose()
        {
            _entered.Dispose();
            _failed.Dispose();
        }
    }
    
    private sealed class TestState
    {
        public int Count;
        public int Next;
        public int Limit;
        public bool Fail;
    }
}
