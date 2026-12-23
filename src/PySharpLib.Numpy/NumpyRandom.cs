// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

using System.Numerics;
using NDSharp;
using NDSharp.Random;
using PySharpLib.Interpretation;
using PySharpLib.Runtime;

namespace PySharpLib.Numpy;

/// <summary><c>numpy.random</c>: <c>default_rng</c>/<c>Generator</c> (PCG64, see NumpyGenerator.cs) and the legacy
/// global functions and <c>RandomState</c> on the MT19937 core of <see cref="LegacyRandomState"/>, which draw exactly
/// the values numpy draws for an integer seed (checked against numpy 2.5.3 in the Oracle snippets).
/// Not covered by the legacy stream: seeding with an array, <c>choice(p=..., replace=False)</c>, and the other legacy
/// distributions (exponential, poisson, ...); those are absent or raise.</summary>
internal static partial class NumpyRandom
{
    private static LegacyRandomState _state = new(EntropySeed());

    private static uint EntropySeed() => (uint)System.Random.Shared.NextInt64(0, 1L << 32);

    private static LegacyRandomState StateFromSeed(object? seed)
    {
        if (seed is null or PyNone) return new LegacyRandomState(EntropySeed());
        var b = seed is bool bo ? (bo ? BigInteger.One : BigInteger.Zero) : seed is BigInteger bi ? bi
            : throw PyErr.NotImplementedError("seeding the legacy generator with an array is not implemented");
        if (b < 0 || b > uint.MaxValue) throw PyErr.ValueError("Seed must be between 0 and 2**32 - 1");
        return new LegacyRandomState((uint)b);
    }

    private delegate object LegacyFn(Interp i, LegacyRandomState st, object[] a, Dictionary<string, object>? kw);

    public static PyModule Create()
    {
        var m = new PyModule("numpy.random");
        void Def(string name, BuiltinFn fn) => m.Dict[name] = Native.Fn(name, fn);

        m.Dict["Generator"] = GeneratorClass;
        Def("default_rng", (_, a, kw) =>
        {
            var p = new Args("default_rng", null!, a, kw, "seed");
            if (p[0] is PyInstance { Native: NDSharp.Random.Generator } existing) return existing;
            return new PyInstance(GeneratorClass) { Native = NDSharp.Random.Generator.DefaultRng(Entropy(p[0])) };
        });

        Def("seed", (_, a, _) =>
        {
            _state = StateFromSeed(a.Length > 0 ? a[0] : null);
            return PyNone.Instance;
        });
        foreach (var (name, fn) in LegacyFunctions())
        {
            var f = fn;
            Def(name, (i, a, kw) => f(i, _state, a, kw));
        }
        m.Dict["random_sample"] = m.Dict["random"];
        m.Dict["ranf"] = m.Dict["random"];
        m.Dict["sample"] = m.Dict["random"];
        m.Dict["RandomState"] = RandomStateClass;
        return m;
    }

    public static readonly PyClass RandomStateClass = BuildRandomStateClass();

    private static PyClass BuildRandomStateClass()
    {
        var cls = new PyClass("RandomState", new List<PyClass>());
        cls.Dict["__init__"] = Native.Fn("RandomState.__init__", (i, a, kw) =>
        {
            var p = new Args("RandomState", i, a.Skip(1).ToArray(), kw, "seed");
            ((PyInstance)a[0]).Native = StateFromSeed(p[0]);
            return PyNone.Instance;
        });
        cls.Dict["seed"] = Native.Fn("RandomState.seed", (i, a, kw) =>
        {
            ((PyInstance)a[0]).Native = StateFromSeed(a.Length > 1 ? a[1] : null);
            return PyNone.Instance;
        });
        foreach (var (name, fn) in LegacyFunctions())
        {
            var f = fn;
            cls.Dict[name] = Native.Fn("RandomState." + name, (i, a, kw) => f(i, (LegacyRandomState)((PyInstance)a[0]).Native!, a.Skip(1).ToArray(), kw));
        }
        cls.Dict["random_sample"] = cls.Dict["random"];
        cls.Dict["ranf"] = cls.Dict["random"];
        cls.Dict["sample"] = cls.Dict["random"];
        return cls;
    }

    private static NDArray Filled(int[] shape, Func<double> next)
    {
        var buf = new double[NDArray.SizeOf(shape)];
        for (int j = 0; j < buf.Length; j++) buf[j] = next();
        return NDArray.FromArray(buf, shape);
    }

    private static object DrawDoubles(int[]? shape, Func<double> next)
        => shape is null ? next() : Conv.Wrap(Filled(shape, next));

    private static long[] RandInts(LegacyRandomState st, long low, long high, int count)
    {
        ulong rng = (ulong)(high - 1 - low);
        var buf = new long[count];
        for (int j = 0; j < count; j++) buf[j] = low + (long)st.RandomBounded(rng);
        return buf;
    }

    private static IEnumerable<(string, LegacyFn)> LegacyFunctions()
    {
        yield return ("rand", (i, st, a, kw) => DrawDoubles(a.Length == 0 ? null : a.Select(x => Conv.ToInt(x, "shape")).ToArray(), st.NextDouble));
        yield return ("randn", (i, st, a, kw) => DrawDoubles(a.Length == 0 ? null : a.Select(x => Conv.ToInt(x, "shape")).ToArray(), st.NextGaussian));
        yield return ("random", (i, st, a, kw) =>
        {
            var p = new Args("random", i, a, kw, "size");
            return DrawDoubles(p.Has(0) ? Conv.ToShape(p[0]!) : null, st.NextDouble);
        });
        yield return ("standard_normal", (i, st, a, kw) =>
        {
            var p = new Args("standard_normal", i, a, kw, "size");
            return DrawDoubles(p.Has(0) ? Conv.ToShape(p[0]!) : null, st.NextGaussian);
        });
        yield return ("uniform", (i, st, a, kw) =>
        {
            var p = new Args("uniform", i, a, kw, "low", "high", "size");
            double lo = p.Double(0, 0.0), hi = p.Double(1, 1.0), range = hi - lo;
            return DrawDoubles(p.Has(2) ? Conv.ToShape(p[2]!) : null, () => lo + range * st.NextDouble());
        });
        yield return ("normal", (i, st, a, kw) =>
        {
            var p = new Args("normal", i, a, kw, "loc", "scale", "size");
            double loc = p.Double(0, 0.0), scale = p.Double(1, 1.0);
            return DrawDoubles(p.Has(2) ? Conv.ToShape(p[2]!) : null, () => loc + scale * st.NextGaussian());
        });
        yield return ("randint", (i, st, a, kw) =>
        {
            var p = new Args("randint", i, a, kw, "low", "high", "size", "dtype");
            long low = 0, high;
            if (p.Has(1)) { low = (long)PyOps.AsBigInt(p[0]!, "low"); high = (long)PyOps.AsBigInt(p[1]!, "high"); }
            else high = (long)PyOps.AsBigInt(p.Required(0), "low");
            // numpy's legacy randint defaults to the C long: 32-bit on Windows.
            var dt = p.DType(3) ?? (OperatingSystem.IsWindows() ? DType.Int32 : DType.Int64);
            if (dt != DType.Int32 && dt != DType.Int64 && dt != DType.UInt32 && dt != DType.UInt64)
                throw PyErr.NotImplementedError("randint with a dtype narrower than 32 bits is not implemented (numpy draws it from a different stream)");
            long maxHigh = dt == DType.Int32 ? 1L << 31 : dt == DType.UInt32 ? 1L << 32 : long.MaxValue;
            long minLow = dt == DType.Int32 ? -(1L << 31) : dt == DType.Int64 ? long.MinValue : 0;
            if (low < minLow) throw PyErr.ValueError("low is out of bounds for " + dt);
            if (high > maxHigh) throw PyErr.ValueError("high is out of bounds for " + dt);
            if (low >= high) throw PyErr.ValueError("low >= high");
            if (!p.Has(2)) return new BigInteger(RandInts(st, low, high, 1)[0]);
            var shape = Conv.ToShape(p[2]!);
            return Conv.Wrap(NDArray.FromArray(RandInts(st, low, high, NDArray.SizeOf(shape)), shape).AsType(dt));
        });
        yield return ("choice", (i, st, a, kw) =>
        {
            var p = new Args("choice", i, a, kw, "a", "size", "replace", "p");
            NDArray pool = p.Required(0) is BigInteger n ? np.Arange(0L, (long)n) : p.ND(0);
            if (pool.Ndim != 1) throw PyErr.ValueError("a must be 1-dimensional");
            bool replace = p.Bool(2, true);
            int[]? shape = p.Has(1) ? Conv.ToShape(p[1]!) : null;
            int count = shape is null ? 1 : NDArray.SizeOf(shape);
            long[] idx;
            if (p.Has(3))
            {
                if (!replace) throw PyErr.NotImplementedError("choice(p=..., replace=False) is not implemented");
                var probs = p.ND(3).ToArray<double>();
                if (probs.Length != pool.Size) throw PyErr.ValueError("'a' and 'p' must have same size");
                var cdf = new double[probs.Length];
                double acc = 0;
                for (int j = 0; j < probs.Length; j++) { acc += probs[j]; cdf[j] = acc; }
                for (int j = 0; j < cdf.Length; j++) cdf[j] /= acc;
                idx = new long[count];
                for (int j = 0; j < count; j++)
                {
                    double u = st.NextDouble();
                    int k = 0;                       // searchsorted(side='right')
                    while (k < cdf.Length && cdf[k] <= u) k++;
                    idx[j] = Math.Min(k, cdf.Length - 1);
                }
            }
            else if (replace)
                idx = RandInts(st, 0, pool.Size, count);
            else
            {
                if (count > pool.Size) throw PyErr.ValueError("Cannot take a larger sample than population when 'replace=False'");
                idx = st.Permutation(pool.Size).Take(count).Select(x => (long)x).ToArray();
            }
            if (shape is null) return Conv.Result(pool.Get((int)idx[0]));
            return Conv.Wrap(pool.Get(NDArray.FromArray(idx, count)).Copy().Reshape(shape));
        });
        yield return ("shuffle", (i, st, a, kw) =>
        {
            var x = Conv.ND(a[0]);
            var perm = ShufflePermutation(st, x.Shape[0]);
            var shuffled = x.Get(NDArray.FromArray(perm, perm.Length)).Copy();
            Assign.Copy(x, shuffled, Casting.Unsafe);
            return PyNone.Instance;
        });
        yield return ("permutation", (i, st, a, kw) =>
        {
            var x = a[0] is BigInteger n ? np.Arange(0L, (long)n) : Conv.ND(a[0]).Copy();
            var perm = ShufflePermutation(st, x.Shape[0]);
            return Conv.Wrap(x.Get(NDArray.FromArray(perm, perm.Length)).Copy());
        });
    }

    /// <summary>The source index of each position after numpy's legacy in-place shuffle of n items.</summary>
    private static long[] ShufflePermutation(LegacyRandomState st, int n)
        => st.Permutation(n).Select(x => (long)x).ToArray();

    private static NDArray Reshape(this NDArray a, int[] shape) => np.Reshape(a, shape);
}
