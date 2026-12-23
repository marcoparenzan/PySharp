// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

namespace PySharp.Tests.M6_Stdlib;

/// <summary>set/frozenset ordering operators are subset/superset tests (course notebooks, item 1.5).</summary>
public class SetOrderingTests
{
    private static string Run(string body) => Py.Run(body).TrimEnd('\n');

    [Fact]
    public void Set_ordering_operators_are_subset_and_superset()
        => Assert.Equal("True True False True False True", Run("""
            a = {"x", "y"}; b = {"x", "y", "z"}
            print(a <= b, a < b, b <= a, b >= a, b < a, a <= a)
            """));

    [Fact]
    public void Set_ordering_works_against_frozenset_and_dict_keys_and_in_a_function()
        => Assert.Equal("True True True", Run("""
            def f(s):
                return {"availability", "oee"} <= s
            print(f({"availability", "oee", "x"}), {1} <= frozenset({1, 2}), {"a"} <= {"a": 1}.keys())
            """));

    [Fact]
    public void Chained_comparison_with_sets()
        => Assert.Equal("True", Run("""
            print({1} <= {1, 2} <= {1, 2, 3})
            """));
}
