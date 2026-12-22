using System.Runtime.CompilerServices;
using JetBrains.Annotations;

namespace Hypercube.Utilities.Extensions;

[PublicAPI]
public static class BoolExtension
{
    extension(bool value)
    {
        public int Int
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => value ? 1 : 0;
        }
    }
}