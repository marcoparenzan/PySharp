// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

using System.Numerics;
using NDSharp;
using NDSharp.Frame;
using NDSharp.Random;
using PySharpLib.Numpy;
using PySharpLib.Runtime;

namespace PySharpLib.Pandas;

/// <summary><c>DataFrame.sample</c> / <c>Series.sample</c>: the row positions pandas would pick. An integer
/// <c>random_state</c> reproduces pandas exactly (pandas draws them with <c>numpy.random.RandomState(seed).choice</c>:
/// a legacy permutation without replacement, masked integers with replacement); a numpy <c>Generator</c> uses its own
/// <c>choice</c>. <c>weights=</c> and <c>axis=1</c> are not supported and say so.</summary>
internal static class PdSample
{
    public static int[] Positions(Args p, int length)
    {
        // parameters: n, frac, replace, weights, random_state, axis, ignore_index
        if (p.Has(3)) throw PyErr.NotImplementedError("sample(weights=...) is not supported by PySharp's pandas");
        if (p.Has(5) && !(p[5] is BigInteger b && b.IsZero) && !(p[5] is string s && s is "index" or "rows"))
            throw PyErr.NotImplementedError("sample(axis=1) is not supported by PySharp's pandas");
        if (p.Has(6) && p.Bool(6, false)) throw PyErr.NotImplementedError("sample(ignore_index=True) is not supported by PySharp's pandas");
        if (p.Has(0) && p.Has(1)) throw PyErr.ValueError("Please enter a value for `frac` OR `n`, not both");
        bool replace = p.Bool(2, false);
        int n;
        if (p.Has(1))
        {
            double frac = p.Double(1, 0.0);
            if (frac > 1 && !replace) throw PyErr.ValueError("Replace has to be set to `True` when upsampling the population `frac` > 1.");
            if (frac < 0) throw PyErr.ValueError("A negative number of rows requested. Please provide `frac` >= 0.");
            n = (int)Math.Round(frac * length, MidpointRounding.ToEven);
        }
        else n = p.Has(0) ? p.Int(0, 1) : 1;
        if (n < 0) throw PyErr.ValueError("A negative number of rows requested. Please provide positive value.");
        if (!replace && n > length) throw PyErr.ValueError("Cannot take a larger sample than population when 'replace=False'");

        var rs = p[4];
        if (rs is PyInstance { Native: NDSharp.Random.Generator g })
            return g.ChooseIndices(length, n, replace).Select(x => (int)x).ToArray();
        LegacyRandomState legacy;
        if (rs is null or PyNone)
            legacy = new LegacyRandomState((uint)System.Security.Cryptography.RandomNumberGenerator.GetInt32(int.MaxValue));
        else if (rs is BigInteger or bool)
        {
            BigInteger seed = rs is bool flag ? (flag ? BigInteger.One : BigInteger.Zero) : (BigInteger)rs;
            if (seed < 0 || seed > uint.MaxValue) throw PyErr.ValueError("Seed must be between 0 and 2**32 - 1");
            legacy = new LegacyRandomState((uint)seed);
        }
        else throw PyErr.ValueError("random_state must be an integer, a numpy Generator, or None");

        if (!replace) return legacy.Permutation(length).Take(n).ToArray();
        if (length == 0) throw PyErr.ValueError("a must be greater than 0 unless no samples are taken");
        var res = new int[n];
        for (int i = 0; i < n; i++) res[i] = (int)legacy.RandomInterval((uint)(length - 1));
        return res;
    }
}
