// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

namespace PySharp.Tests.M6_Stdlib;

/// <summary>collections.Counter behaves like CPython's (course notebook NB8 uses most_common).</summary>
public class CounterTests
{
    private static string Run(string body) => Py.Run(body).TrimEnd('\n');

    [Fact]
    public void Counts_missing_keys_zero_and_ranks_by_count_keeping_ties_in_first_seen_order()
        => Assert.Equal("[('a', 3), ('b', 3), ('c', 1)] 0 7 True 3", Run("""
            from collections import Counter
            c = Counter("abaabcb")
            print(c.most_common(), c["zz"], c.total(), isinstance(c, dict), c["a"])
            """));

    [Fact]
    public void Most_common_n_update_subtract_and_repr()
        => Assert.Equal("[('x', 2)] Counter({'x': 3, 'y': 1}) Counter({'x': 1}) 2", Run("""
            from collections import Counter
            c = Counter(["x", "y", "x"])
            top = c.most_common(1)
            c.update({"x": 1})
            d = c - Counter(x=2, y=1)
            print(top, c, d, sum(1 for _ in Counter("ab").elements()))
            """));

    [Fact]
    public void Counter_from_generator_and_empty_repr()
        => Assert.Equal("Counter() a 2", Run("""
            from collections import Counter
            print(Counter(), Counter(l for v in [{"a", "b"}, {"a"}] for l in v).most_common(1)[0][0], Counter(l for v in [{"a", "b"}, {"a"}] for l in v)["a"])
            """));
}
