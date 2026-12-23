// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

namespace PySharp.Tests.M6_Stdlib;

/// <summary>sorted()/list.sort(reverse=True) keep equal elements in their original order, as CPython does.</summary>
public class SortStabilityTests
{
    private static string Run(string body) => Py.Run(body).TrimEnd('\n');

    [Fact]
    public void Sorted_reverse_is_stable()
        => Assert.Equal("[('a', 2), ('b', 1), ('c', 1)]", Run("""
            items = [('a', 2), ('b', 1), ('c', 1)]
            print(sorted(items, key=lambda kv: kv[1], reverse=True))
            """));

    [Fact]
    public void List_sort_reverse_keeps_ties_in_original_order()
        => Assert.Equal("[(3, 'y'), (3, 'z'), (1, 'x')]", Run("""
            xs = [(1, 'x'), (3, 'y'), (3, 'z')]
            xs.sort(key=lambda t: t[0], reverse=True)
            print(xs)
            """));
}
