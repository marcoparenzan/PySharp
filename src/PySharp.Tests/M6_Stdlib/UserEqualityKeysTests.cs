// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

namespace PySharp.Tests.M6_Stdlib;

/// <summary>dict keys, set members and tuple elements follow the class's own __eq__/__hash__ (a frozen dataclass, a user class, a pandas
/// Timestamp); before, every instance was compared by identity (course notebook NB5 groups by (asset, Timestamp)).</summary>
public class UserEqualityKeysTests
{
    private static string Run(string body) => Py.Run(body).TrimEnd('\n');

    [Fact]
    public void User_class_with_eq_and_hash_is_one_dict_key_when_equal()
        => Assert.Equal("1 2 True", Run("""
            class P:
                def __init__(self, x): self.x = x
                def __eq__(self, o): return isinstance(o, P) and self.x == o.x
                def __hash__(self): return hash(self.x)
            d = {P(1): "a"}
            d[P(1)] = "b"
            d[P(2)] = "c"
            print(len({P(1), P(1)}), len(d), d[P(1)] == "b")
            """));

    [Fact]
    public void Tuples_of_equal_instances_are_equal_keys()
        => Assert.Equal("1 True", Run("""
            class P:
                def __init__(self, x): self.x = x
                def __eq__(self, o): return self.x == o.x
                def __hash__(self): return hash(self.x)
            d = {("a", P(1)): 1}
            d[("a", P(1))] = 2
            print(len(d), (("a", P(1)) in d))
            """));

    [Fact]
    public void Frozen_dataclass_instances_hash_by_value()
        => Assert.Equal("1 7 2", Run("""
            from dataclasses import dataclass
            @dataclass(frozen=True)
            class K:
                a: int
                b: str = "x"
            d = {K(1): 5}
            d[K(1)] = 7
            d[K(2)] = 8
            print(len({K(1), K(1)}), d[K(1)], len(d))
            """));

    [Fact]
    public void Explicit_hash_none_makes_the_instance_unhashable()
        => Assert.Equal("TypeError", Run("""
            class U:
                __hash__ = None
            try:
                {U(): 1}
            except TypeError:
                print("TypeError")
            """));

    [Fact]
    public void Pandas_timestamps_are_equal_dict_keys()
        => Assert.Equal("1 2", Run("""
            import pandas as pd
            a = pd.Timestamp("2025-07-10 06:00:00", tz="UTC")
            b = pd.Timestamp("2025-07-10 06:10:00", tz="UTC").floor("1h")
            d = {("L1", a): 1}
            d[("L1", b)] = 2
            print(len(d), d[("L1", a)])
            """));

    [Fact]
    public void Plain_classes_without_eq_still_compare_by_identity()
        => Assert.Equal("2", Run("""
            class Q:
                pass
            print(len({Q(), Q()}))
            """));
}
