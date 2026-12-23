// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

namespace PySharp.Tests.M6_Stdlib;

/// <summary>float.__round__ (course notebook NB8 calls <c>p.__round__(3)</c> on a probability).</summary>
public class FloatRoundDunderTests
{
    private static string Run(string body) => Py.Run(body).TrimEnd('\n');

    [Fact]
    public void Round_dunder_with_and_without_digits_matches_cpython()
        => Assert.Equal("0.123 2 4 True 1234.6", Run("""
            x = 0.12345
            print(x.__round__(3), (2.5).__round__(), (3.5).__round__(), type((2.5).__round__()) is int, (1234.56).__round__(1))
            """));
}
