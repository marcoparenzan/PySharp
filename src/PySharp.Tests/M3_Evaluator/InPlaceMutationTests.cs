// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

using PySharpLib;

namespace PySharp.Tests.M3_Evaluator;

/// <summary>Augmented assignment and deletion change a mutable object in place, so every other reference to it sees the change.
/// pika 1.5 keeps its receive buffer in a bytearray and relies on exactly this.</summary>
public class InPlaceMutationTests
{
    private static string Run(string code)
    {
        var writer = new StringWriter();
        new PyEngine(writer).Run(code);
        return writer.ToString().Replace("\r\n", "\n");
    }

    [Theory]
    [InlineData("b += b'cd'", "bytearray(b'abcd') True\n")]
    [InlineData("b += bytearray(b'c')", "bytearray(b'abc') True\n")]
    [InlineData("b += b", "bytearray(b'abab') True\n")]
    [InlineData("b *= 2", "bytearray(b'abab') True\n")]
    [InlineData("b *= 0", "bytearray(b'') True\n")]
    [InlineData("del b[:1]", "bytearray(b'b') True\n")]
    [InlineData("del b[-1]", "bytearray(b'a') True\n")]
    [InlineData("b[:1] = b'xy'", "bytearray(b'xyb') True\n")]
    public void Bytearray(string statement, string expected)
        => Assert.Equal(expected, Run($"b = bytearray(b'ab')\nalias = b\n{statement}\nprint(alias, alias is b)"));

    [Fact]
    public void List_repetition_is_in_place()
        => Assert.Equal("[1, 1] True\n", Run("a = [1]\nalias = a\na *= 2\nprint(alias, alias is a)"));
}
