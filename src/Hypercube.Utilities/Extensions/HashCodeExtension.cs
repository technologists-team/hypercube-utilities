using System.Runtime.InteropServices;
using JetBrains.Annotations;

namespace Hypercube.Utilities.Extensions;

[PublicAPI]
public static class HashCodeExtension
{
    extension(ref HashCode context)
    {
        public HashCode AddSpan<T>(ReadOnlySpan<T> span) where T : unmanaged
        {
            context.AddBytes(MemoryMarshal.AsBytes(span));
            return context;
        }

        public HashCode AddSpan<T>(Span<T> span) where T : unmanaged
        {
            context.AddBytes(MemoryMarshal.AsBytes(span));
            return context;
        }
    }
}