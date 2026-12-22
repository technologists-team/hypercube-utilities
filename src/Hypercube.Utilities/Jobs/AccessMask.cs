using JetBrains.Annotations;

namespace Hypercube.Utilities.Jobs;

/// <summary>
/// Immutable effects of a job. An incomplete declaration must use Unknown.
/// </summary>
[PublicAPI]
public sealed class AccessMask
{
    private readonly ResourceAccess[] _entries;

    public static AccessMask Unknown { get; } = new();

    /// <summary>
    /// Unknown effects must stay on the calling thread, including ranges of a single node.
    /// </summary>
    public bool IsUnknown => _entries.Length == 0;

    public AccessMask(params ReadOnlySpan<ResourceAccess> entries)
    {
        foreach (var entry in entries)
            ArgumentNullException.ThrowIfNull(entry.Resource);

        _entries = [.. entries];
    }

    /// <summary>
    /// Returns true when two jobs must execute in separate waves.
    /// </summary>
    public bool ConflictsWith(AccessMask other)
    {
        ArgumentNullException.ThrowIfNull(other);
        
        if (IsUnknown || other.IsUnknown)
            return true;

        return _entries.Any(a =>
            other._entries.Any(b =>
                (a.Writes || b.Writes) &&
                ReferenceEquals(a.Resource, b.Resource) &&
                a.Start < b.End && b.Start < a.End));
    }
}
