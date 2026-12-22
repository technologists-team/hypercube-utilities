using JetBrains.Annotations;

namespace Hypercube.Utilities.Jobs;

/// <summary>
/// Identifies a job in one graph.
/// </summary>
[PublicAPI]
public readonly struct JobHandle(JobGraph graph, int index)
{
    public readonly JobGraph? Graph = graph;
    public readonly int Index = index;
}
