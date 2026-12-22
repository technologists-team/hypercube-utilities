using Hypercube.Utilities.Collections.Bit;

namespace Hypercube.Utilities.UnitTests.Collections;

[TestFixture]
public sealed class BitSetOperationTests
{
    private static readonly int[] Sizes = [1, 2, 63, 64, 65, 127, 128, 129, 255, 256, 257, 511, 512, 513, 1025];

    [Test]
    public void EveryMutationMatchesTheSameSeededSetModel()
    {
        const int size = 1025;
        var random = new Random(7343);
        var a = new BitSet(size);
        var b = new BitSet(size);
        HashSet<int> left = [];
        HashSet<int> right = [];
        TestContext.Progress.WriteLine($"MASK-05 SIMD={System.Numerics.Vector.IsHardwareAccelerated}, words={System.Numerics.Vector<ulong>.Count}");

        foreach (var index in new[] { 0, size / 2, size - 1 })
        {
            Change(a, left, index, 0);
            Change(a, left, index, 0);
            Change(b, right, index, 0);
            Change(a, left, index, 1);
            Change(a, left, index, 1);
            Change(a, left, index, 0);
            Change(a, left, index, 2);
            Change(a, left, index, 2);
            Change(b, right, index, 2);
        }

        for (var step = 0; step < 512; step++)
        {
            var first = random.Next(2) == 0;
            Change(first ? a : b, first ? left : right, random.Next(size),
                step % 101 == 0 ? 2 : random.Next(3) == 0 ? 1 : 0);
        }

        void Change(BitSet mask, HashSet<int> model, int index, int operation)
        {
            switch (operation)
            {
                case 0:
                    mask.Set(index);
                    model.Add(index);
                    break;
                case 1:
                    mask.Reset(index);
                    model.Remove(index);
                    break;
                default:
                    mask.Clear();
                    model.Clear();
                    break;
            }

            Verify(a, b, left, right);
            Verify(b, a, right, left);
        }

        static void Verify(BitSet actual, BitSet other, HashSet<int> expected, HashSet<int> peer)
        {
            for (var bit = 0; bit < size; bit++)
                if (actual.Has(bit) != expected.Contains(bit))
                    Assert.Fail($"Bit {bit} disagrees with the reference set.");

            var overlaps = expected.Overlaps(peer);
            Assert.That(actual.IsZero, Is.EqualTo(expected.Count == 0));
            Assert.That(actual.Equals(other), Is.EqualTo(expected.SetEquals(peer)));
            Assert.That(actual.All(other), Is.EqualTo(expected.IsSubsetOf(peer)));
            Assert.That(actual.Any(other), Is.EqualTo(overlaps));
            Assert.That(actual.None(other), Is.EqualTo(!overlaps));
            Assert.That(actual.AnyOrEmpty(other), Is.EqualTo(expected.Count == 0 || overlaps));
            var start = 0;
            foreach (var bit in expected.Intersect(peer).Order())
            {
                Assert.That(actual.NextIntersection(other, start), Is.EqualTo(bit));
                start = bit + 1;
            }
            Assert.That(actual.NextIntersection(other, start), Is.EqualTo(-1));
        }
    }

    [TestCaseSource(nameof(Sizes))]
    public void OperatorsPreserveLogicalBitsAndPopulation(int size)
    {
        var a = new BitSet(size);
        var b = new BitSet(size);
        var last = size - 1;
        a.Set(last);
        a.Set(last);
        Check(a ^ b, i => i == last);
        Check(a ^ a, _ => false);
        Check(a | b, i => i == last);
        Check(a & b, _ => false);
        Check(~a, i => i != last);
        Check(BitSet.ApplyOperator(a, b, static (x, y) => x ^ y), i => i == last);
        Assert.That(a.Has(last), Is.True);
        Assert.That(b.IsZero, Is.True);
        a.Reset(last);
        a.Reset(last);
        Assert.That(a.IsZero, Is.True);
        a.Set(last);
        a.Clear();
        a.Clear();
        Assert.That(a.AnyOrEmpty(b), Is.True);
        var full = BitSet.ApplyOperator(a, b, static (_, _) => ulong.MaxValue);
        Assert.That((~full).IsZero, Is.True);
        Check(full, _ => true);

        var random = new Random(941);
        var left = new HashSet<int>();
        var right = new HashSet<int>();
        for (var i = 0; i < size; i++)
        {
            if (random.Next(2) == 1)
            {
                left.Add(i);
                a.Set(i);
            }

            if (random.Next(2) == 1)
            {
                right.Add(i);
                b.Set(i);
            }
        }

        Check(a | b, i => left.Contains(i) || right.Contains(i));
        Check(a & b, i => left.Contains(i) && right.Contains(i));
        Check(a ^ b, i => left.Contains(i) != right.Contains(i));
        Check(~a, i => !left.Contains(i));
        Check(~~a, left.Contains);
        Check(BitSet.ApplyOperator(a, b, static (x, y) => ~(x | y)), i => !left.Contains(i) && !right.Contains(i));
        Assert.That(a.All(b), Is.EqualTo(left.IsSubsetOf(right)));
        Assert.That(a.Any(b), Is.EqualTo(left.Overlaps(right)));
        Assert.That(a.None(b), Is.EqualTo(!left.Overlaps(right)));
        Assert.That(a.AnyOrEmpty(b), Is.EqualTo(left.Count == 0 || left.Overlaps(right)));
        Check(a, left.Contains);
        Check(b, right.Contains);

        void Check(BitSet actual, Func<int, bool> contains)
        {
            var expected = new BitSet(size);
            for (var i = 0; i < size; i++)
            {
                if (contains(i))
                    expected.Set(i);
            }

            Assert.That(actual, Is.EqualTo(expected));
            Assert.That(actual.GetHashCode(), Is.EqualTo(expected.GetHashCode()));
            for (var i = 0; i < size; i++)
            {
                if (!expected.Has(i))
                    continue;

                Assert.That(actual.IsZero, Is.False);
                actual.Reset(i);
            }

            Assert.That(actual.IsZero, Is.True);
        }
    }

    [TestCaseSource(nameof(Sizes))]
    public void PredicatesZeroExtendShorterMasksAndOperatorsRequireEqualSizes(int size)
    {
        var a = new BitSet(size);
        var b = new BitSet(size + 1);
        b.Set(size);
        Assert.That(a.All(b), Is.True);
        Assert.That(b.All(a), Is.False);
        Assert.That(b.None(a), Is.True);
        Assert.That(a.Any(b), Is.False);
        Assert.That(b.Any(a), Is.False);
        Assert.That(b.AnyOrEmpty(a), Is.False);
        Assert.Throws<ArgumentException>(() => _ = a ^ b);
        Assert.Throws<ArgumentException>(() => _ = a | b);
        Assert.Throws<ArgumentException>(() => _ = a & b);
        Assert.Throws<ArgumentException>(() => BitSet.ApplyOperator(a, b, static (x, y) => x ^ y));
        foreach (var index in new[] { -1, size })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => a.Set(index));
            Assert.Throws<ArgumentOutOfRangeException>(() => a.Reset(index));
            Assert.Throws<ArgumentOutOfRangeException>(() => a.Has(index));
        }
    }
}
