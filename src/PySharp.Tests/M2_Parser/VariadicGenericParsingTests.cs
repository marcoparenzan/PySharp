// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

namespace PySharp.Tests.M2_Parser;

/// <summary>PEP 646: `*` inside a subscript and in the annotation of `*args`.</summary>
public class VariadicGenericParsingTests
{
    private static string Run(string body) => Py.Run(body).TrimEnd('\n');

    [Fact]
    public void A_star_inside_a_subscript_unpacks_into_the_tuple_of_arguments()
        => Assert.Equal("(1, 2, 3)\n(1, 2)\n(0, 1, 2, 3)", Run("""
            class Echo:
                def __getitem__(self, key):
                    return key
            xs = [1, 2]
            print(Echo()[*xs, 3])
            print(Echo()[*xs])
            print(Echo()[0, *xs, 3])
            """));

    [Fact]
    public void A_TypeVarTuple_can_be_used_in_annotations()
        => Assert.Equal("3", Run("""
            from typing import Callable, Generic, TypeVarTuple
            Ts = TypeVarTuple("Ts")

            class Pack(Generic[*Ts]):
                pass

            def run(func: Callable[[int], object], *args: *Ts, extra: tuple[*Ts] = None) -> tuple[*Ts]:
                return len(args)

            print(run(None, 1, 2, 3))
            """));
}
