using JetBrains.Annotations;

namespace Hypercube.Utilities.Jobs;

/// <summary>
/// Describes one range of a batch in stable submission order.
/// </summary>
[PublicAPI]
public readonly record struct ChunkJob(int Index, int Offset, int Count);
