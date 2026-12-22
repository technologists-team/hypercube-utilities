using Hypercube.Utilities.Extensions;
using JetBrains.Annotations;

namespace Hypercube.Utilities.Helpers;

[PublicAPI]
public static class HashCodeHelper
{
    public static int HashFromSpan<T>(ReadOnlySpan<T> span) where T : unmanaged
    {
        var context = new HashCode();
        context.AddSpan(span);
        return context.ToHashCode();
    }
    
    public static int HashFromSpan<T>(Span<T> span) where T : unmanaged
    {
        var context = new HashCode();
        context.AddSpan(span);
        return context.ToHashCode();
    }
}