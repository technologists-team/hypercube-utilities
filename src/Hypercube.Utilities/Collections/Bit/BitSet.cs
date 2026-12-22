using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using JetBrains.Annotations;

namespace Hypercube.Utilities.Collections.Bit;

/// <summary>
/// A bit set that supports an arbitrary number of bits beyond 64.
/// </summary>
[PublicAPI]
[DebuggerDisplay("{ToString()}")]
public sealed class BitSet : IEquatable<BitSet>, IBitSet
{
    public static BitSet Empty => new(1);
    
    private const int Shift = 6; // log2(64)
    private const int BitsPerElement = 1 << Shift; // 64
    private const int OffsetMask = BitsPerElement - 1; // 63
    private const int MinSizeValue = 1;
    
    /// <summary>
    /// Gets the number of bits in the bitset.
    /// </summary>
    public readonly int Size;
    
    private readonly ulong[] _bits;
    private int _setCount;
    
    public int Length => _bits.Length;
    public bool IsZero => _setCount == 0;
    
    /// <summary>
    /// Initializes a new instance of the <see cref="BitSet"/> class with the specified number of bits.
    /// </summary>
    /// <param name="size">The total number of bits.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown if size is less than 1.</exception>
    public BitSet(int size)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(size, MinSizeValue);

        Size = size;
        _bits = new ulong[GetBucketCount(size)];
    }
    
    /// <summary>Finds the first shared bit at or after start, or -1 when there is none.</summary>
    public int NextIntersection(BitSet other, int start)
    {
        ArgumentNullException.ThrowIfNull(other);
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        var end = Math.Min(Length, other.Length);
        var mask = ulong.MaxValue << (start & OffsetMask);
        for (var word = start >> Shift; word < end; word++)
        {
            var shared = _bits[word] & other._bits[word] & mask;
            if (shared != 0)
                return (word << Shift) + BitOperations.TrailingZeroCount(shared);

            mask = ulong.MaxValue;
        }

        return -1;
    }

    /// <summary>
    /// Sets the bit at the specified index to 1.
    /// </summary>
    /// <param name="index">The bit index to set.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Set(int index)
    {
        ValidateIndex(index);

        var bucketIndex = index >> Shift;
        ref var bucket = ref _bits[bucketIndex];

        var before = bucket;
        bucket |= BitMask(index);

        if (bucket != before)
            _setCount++;
    }

    /// <summary>
    /// Clears the bit at the specified index (sets it to 0).
    /// </summary>
    /// <param name="index">The bit index to clear.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Reset(int index)
    {
        ValidateIndex(index);

        var bucketIndex = index >> Shift;
        ref var bucket = ref _bits[bucketIndex];

        var before = bucket;
        bucket &= ~BitMask(index);

        if (bucket != before)
            _setCount--;
    }

    /// <summary>
    /// Checks if the bit at the specified index is set (1).
    /// </summary>
    /// <param name="index">The bit index to check.</param>
    /// <returns>True if the bit is set, otherwise false.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Has(int index)
    {
        ValidateIndex(index);
        return (_bits[index >> Shift] & BitMask(index)) != 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Clear()
    {
        Array.Clear(_bits);
        _setCount = 0;
    }

    private BitSet NormalizeResult()
    {
        var remainder = Size & OffsetMask;
        if (remainder != 0)
            _bits[^1] &= (1UL << remainder) - 1;

        var count = 0;
        foreach (var word in _bits)
            count += BitOperations.PopCount(word);

        _setCount = count;
        return this;
    }

    /// <summary>
    /// Throws an exception if the index is out of bounds.
    /// Uses unsigned comparison for performance optimization.
    /// </summary>
    /// <param name="index">The bit index to validate.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown if the index is out of range.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ValidateIndex(int index)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)Size, nameof(index));
    }
    
    /// <summary>
    /// Checks if two BitSet objects are equal (bitwise comparison).
    /// </summary>
    /// <param name="other">Another BitSet to compare with.</param>
    /// <returns>True if both bitsets have the same size and identical bits.</returns>
    public bool Equals(BitSet? other)
    {
        if (other is null || Size != other.Size)
            return false;

        for (var i = 0; i < _bits.Length; i++)
        {
            if (_bits[i] != other._bits[i])
                return false;
        }

        return true;
    }

    /// <summary>
    /// Overrides the default Equals method for object comparison.
    /// </summary>
    public override bool Equals(object? obj)
    {
        return obj is BitSet other && Equals(other);
    }

    /// <summary>
    /// Computes a hash code for the BitSet.
    /// </summary>
    public override int GetHashCode()
    {
        unchecked
        {
            var hash = Size;
            foreach (var value in _bits)
                hash = (hash * 31) ^ value.GetHashCode();
            
            return hash;
        }
    }
    
    /// <summary>
    /// Returns a string representation of the bitset, with the highest index on the left.
    /// </summary>
    /// <returns>A string of 1s and 0s representing the bitset.</returns>
    public override string ToString()
    {
        var builder = new StringBuilder(Size);
        for (var i = Size - 1; i >= 0; i--)
            builder.Append(Has(i) ? '1' : '0');
        return builder.ToString();
    }
    
    /// <summary>
    /// Applies a given bitwise operation between two bitsets.
    /// </summary>
    /// <param name="a">The first bitset.</param>
    /// <param name="b">The second bitset.</param>
    /// <param name="operation">The bitwise operation to apply.</param>
    /// <returns>A new bitset resulting from the operation.</returns>
    /// <exception cref="ArgumentException">Thrown if the sizes do not match.</exception>
    public static BitSet ApplyOperator(BitSet a, BitSet b, Func<ulong, ulong, ulong> operation)
    {
        if (a.Size != b.Size)
            throw new ArgumentException("BitSets must have the same size.");

        var result = new BitSet(a.Size);
        
        // Write the result without validation directly
        for (var i = 0; i < a._bits.Length; i++)
            result._bits[i] = operation(a._bits[i], b._bits[i]);

        return result.NormalizeResult();
    }
    
    public bool All(BitSet other)
    {
        // (this & ~other) == 0
        
        var a = _bits;
        var b = other._bits;

        var minLength = a.Length < b.Length ? a.Length : b.Length;
        var i = 0;

        if (Vector.IsHardwareAccelerated)
        {
            var simd = Vector<ulong>.Count;
            var simdEnd = minLength - (minLength % simd);

            for (; i < simdEnd; i += simd)
            {
                var va = new Vector<ulong>(a, i);
                var vb = new Vector<ulong>(b, i);

                if (!Vector.EqualsAll(va & ~vb, Vector<ulong>.Zero))
                    return false;
            }
        }

        for (; i < minLength; i++)
        {
            if ((a[i] & ~b[i]) != 0)
                return false;
        }
        
        for (var j = minLength; j < a.Length; j++)
        {
            if (a[j] != 0)
                return false;
        }

        return true;
    }
    
    public bool AnyOrEmpty(BitSet other) => Any(other) || IsZero;

    public bool Any(BitSet other)
    {
        // (this & other) != 0
        
        var a = _bits;
        var b = other._bits;

        var minLength = a.Length < b.Length ? a.Length : b.Length;
        var i = 0;

        if (Vector.IsHardwareAccelerated)
        {
            var simd = Vector<ulong>.Count;
            var simdEnd = minLength - (minLength % simd);

            for (; i < simdEnd; i += simd)
            {
                var va = new Vector<ulong>(a, i);
                var vb = new Vector<ulong>(b, i);

                if (!Vector.EqualsAll(va & vb, Vector<ulong>.Zero))
                    return true;
            }
        }

        for (; i < minLength; i++)
        {
            if ((a[i] & b[i]) != 0)
                return true;
        }

        return false;
    }
    
    public bool None(BitSet other)
    {
        // (this & other) == 0
        
        var a = _bits;
        var b = other._bits;

        var minLength = a.Length < b.Length ? a.Length : b.Length;
        var i = 0;

        if (Vector.IsHardwareAccelerated)
        {
            var simd = Vector<ulong>.Count;
            var simdEnd = minLength - (minLength % simd);

            for (; i < simdEnd; i += simd)
            {
                var va = new Vector<ulong>(a, i);
                var vb = new Vector<ulong>(b, i);

                if (!Vector.EqualsAll(va & vb, Vector<ulong>.Zero))
                    return false;
            }
        }

        for (; i < minLength; i++)
        {
            if ((a[i] & b[i]) != 0)
                return false;
        }

        return true;
    }
    
    /// <summary>
    /// Overloads the equality operator (==) to compare two <see cref="BitSet"/> objects.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator ==(BitSet a, BitSet b)
    {
        return a.Equals(b);
    }

    /// <summary>
    /// Overloads the inequality operator (!=) to compare two <see cref="BitSet"/> objects.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator !=(BitSet a, BitSet b)
    {
        return !a.Equals(b);
    }

    /// <summary>
    /// Performs a bitwise OR operation between two bitsets.
    /// </summary>
    public static BitSet operator |(BitSet a, BitSet b)
    {
        if (a.Size != b.Size)
            throw new ArgumentException("BitSets must have the same size.");

        var result = new BitSet(a.Size);
        var length = a._bits.Length;
        
        var i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            var simdCount = Vector<ulong>.Count;
            var simdEnd = length - length % simdCount;

            for (; i < simdEnd; i += simdCount)
            {
                var va = new Vector<ulong>(a._bits, i);
                var vb = new Vector<ulong>(b._bits, i);
                (va | vb).CopyTo(result._bits, i);
            }
        }

        // scalar tail
        for (; i < length; i++)
            result._bits[i] = a._bits[i] | b._bits[i];

        return result.NormalizeResult();
    }

    /// <summary>
    /// Performs a bitwise AND operation between two bitsets.
    /// </summary>
    public static BitSet operator &(BitSet a, BitSet b)
    {
        if (a.Size != b.Size)
            throw new ArgumentException("BitSets must have the same size.");

        var result = new BitSet(a.Size);
        var length = a._bits.Length;
        var i = 0;

        if (Vector.IsHardwareAccelerated)
        {
            var simdCount = Vector<ulong>.Count;
            var simdEnd = length - length % simdCount;

            for (; i < simdEnd; i += simdCount)
            {
                var va = new Vector<ulong>(a._bits, i);
                var vb = new Vector<ulong>(b._bits, i);
                (va & vb).CopyTo(result._bits, i);
            }
        }

        for (; i < length; i++)
            result._bits[i] = a._bits[i] & b._bits[i];

        return result.NormalizeResult();
    }


    /// <summary>
    /// Performs a bitwise XOR operation between two bitsets.
    /// </summary>
    public static BitSet operator ^(BitSet a, BitSet b)
    {
        if (a.Size != b.Size)
            throw new ArgumentException("BitSets must have the same size.");

        var result = new BitSet(a.Size);
        var length = a._bits.Length;
        var i = 0;

        if (Vector.IsHardwareAccelerated)
        {
            var simdCount = Vector<ulong>.Count;
            var simdEnd = length - length % simdCount;

            for (; i < simdEnd; i += simdCount)
            {
                var va = new Vector<ulong>(a._bits, i);
                var vb = new Vector<ulong>(b._bits, i);
                (va ^ vb).CopyTo(result._bits, i);
            }
        }

        for (; i < length; i++)
            result._bits[i] = a._bits[i] ^ b._bits[i];

        return result.NormalizeResult();
    }

    /// <summary>
    /// Performs a bitwise NOT operation (flipping all bits).
    /// </summary>
    public static BitSet operator ~(BitSet a)
    {
        var result = new BitSet(a.Size);
        var length = a._bits.Length;
        var i = 0;

        if (Vector.IsHardwareAccelerated)
        {
            int simdCount = Vector<ulong>.Count;
            int simdEnd = length - (length % simdCount);

            for (; i < simdEnd; i += simdCount)
            {
                var va = new Vector<ulong>(a._bits, i);
                (~va).CopyTo(result._bits, i);
            }
        }

        for (; i < length; i++)
            result._bits[i] = ~a._bits[i];

        return result.NormalizeResult();
    }
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong BitMask(int index) => 1ul << (index & OffsetMask);
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int GetBucketCount(int size) => ((size - 1) >> Shift) + 1;
}