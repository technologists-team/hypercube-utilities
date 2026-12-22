using JetBrains.Annotations;

namespace Hypercube.Utilities.Jobs;

/// <summary>
/// A shared resource identified by reference and an optional half-open row range.
/// Use the same token for aliases, including parent objects, services and nested collections.
/// </summary>
[PublicAPI]
public readonly struct ResourceAccess
{
    public object Resource { get; }
    public bool Writes { get; }
    public int Start { get; }
    public long End { get; }

    private ResourceAccess(object resource, bool writes, int start, int? count)
    {
        ArgumentNullException.ThrowIfNull(resource);
        
        if (resource.GetType().IsValueType)
            throw new ArgumentException("Use a stable reference as the resource identity.", nameof(resource));

        ArgumentOutOfRangeException.ThrowIfNegative(start);
        
        if (count is { } length)
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length, nameof(count));
        
        Resource = resource;
        Writes = writes;
        Start = start;
        
        End = count.HasValue ? (long) start + count.Value : (long) int.MaxValue + 1;
    }

    /// <summary>
    /// Declares a read over the resource or a proven row range.
    /// </summary>
    public static ResourceAccess Read(object resource, int start = 0, int? count = null) =>
        new(resource, false, start, count);

    /// <summary>
    /// Declares a write over the resource or a proven row range.
    /// </summary>
    public static ResourceAccess Write(object resource, int start = 0, int? count = null) =>
        new(resource, true, start, count);
}
