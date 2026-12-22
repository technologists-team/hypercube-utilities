using System.Runtime.CompilerServices;
using Hypercube.Utilities.Extensions;

namespace Hypercube.Utilities.Unions.Extensions;

public static class UnionTypeExtension
{
    extension(Type type)
    {
        public UnionTypeCode UnionTypeCode
        {       
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (UnionTypeCode) type.TypeCode;
        }
    }
}
