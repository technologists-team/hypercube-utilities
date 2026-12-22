using System.Diagnostics;
using JetBrains.Annotations;

namespace Hypercube.Utilities.Jobs;

/// <summary>
/// Scheduler totals since world initialization. The limit includes the submitting thread.
/// </summary>
[PublicAPI]
public readonly record struct JobStatistics(int Limit, long Batches, long Failures, long Scheduled, long JoinTicks)
{
    public TimeSpan MeasuredWait => TimeSpan.FromSeconds((double) JoinTicks / Stopwatch.Frequency);
}
