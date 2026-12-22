namespace Hypercube.Utilities.Unions.Extensions;

public class UnionUnsupportedCastException(object union, UnionTypeCode code)
    : InvalidCastException($"The current union {union.GetType().Name} does not support conversion to {code}");
