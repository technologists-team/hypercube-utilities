using System.Runtime.CompilerServices;
using JetBrains.Annotations;

namespace Hypercube.Utilities;

/// <summary>
/// Checks enum arguments that require a declared value.
/// </summary>
[PublicAPI]
public static class EnumGuard
{
    /// <summary>
    /// Throws when the enum type has no member with the supplied value.
    /// </summary>
    public static void ThrowIfUndefined<T>(T value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
        where T : struct, Enum
    {
        if (!Enum.IsDefined(value))
            throw new ArgumentOutOfRangeException(paramName, value, "Expected a declared enum value.");
    }
}
