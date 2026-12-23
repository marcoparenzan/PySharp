// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

namespace PySharp.Tests.M6_Stdlib;

/// <summary>dataclasses: field(default_factory=...), field(init=False), replace, asdict/astuple (nested).
/// Added for the Utopia Forge course notebooks (ScienceSharp docs/COURSE-NOTEBOOKS-TODO.md, item 1.1).</summary>
public class DataclassesTests
{
    private static string Run(string body) => Py.Run(body).TrimEnd('\n');

    [Fact]
    public void Default_factory_builds_a_fresh_value_for_each_instance()
        => Assert.Equal("[1] [] True", Run("""
            from dataclasses import dataclass, field
            @dataclass
            class A:
                xs: list = field(default_factory=list)
            a = A(); b = A()
            a.xs.append(1)
            print(a.xs, b.xs, a.xs is not b.xs)
            """));

    [Fact]
    public void Field_init_false_is_not_an_argument_and_can_be_set_later()
        => Assert.Equal("3 7", Run("""
            from dataclasses import dataclass, field
            @dataclass
            class M:
                n: int
                model: object = field(init=False)
            m = M(3)
            m.model = 7
            print(m.n, m.model)
            """));

    [Fact]
    public void Replace_builds_a_new_frozen_instance_and_keeps_the_other_fields()
        => Assert.Equal("A(x=1, y=9) A(x=1, y=2) True", Run("""
            from dataclasses import dataclass, replace
            @dataclass(frozen=True)
            class A:
                x: int
                y: int = 2
            a = A(1)
            b = replace(a, y=9)
            print(b, a, b is not a)
            """));

    [Fact]
    public void Replace_runs_post_init_and_rejects_unknown_fields()
        => Assert.Equal("5 TypeError", Run("""
            from dataclasses import dataclass, replace
            @dataclass
            class A:
                x: int
                def __post_init__(self):
                    self.total = self.x + 1
            b = replace(A(4), x=4)
            try:
                replace(b, z=1)
                err = "none"
            except TypeError:
                err = "TypeError"
            print(b.total, err)
            """));

    [Fact]
    public void Asdict_and_astuple_recurse_into_nested_dataclasses_and_containers()
        => Assert.Equal("{'a': 1, 'inner': {'v': [1, 2]}, 'items': [{'v': [3]}]} (1, (2,))", Run("""
            from dataclasses import dataclass, asdict, astuple
            @dataclass
            class In:
                v: list
            @dataclass
            class Out:
                a: int
                inner: In
                items: list
            @dataclass
            class P:
                a: int
                b: tuple
            print(asdict(Out(1, In([1, 2]), [In([3])])), astuple(P(1, (2,))))
            """));
}
