// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
namespace PySharp.Tests.M14_Numpy;

public class NumberPartsTests
{
    [Fact]
    public void EveryNumberHasARealAndAnImaginaryPart()
    {
        var output = Py.Run("""
            x = 2.5
            n = 7
            print(x.real, x.imag, x.conjugate())
            print(n.real, n.imag, True.real)
            """);
        Assert.Equal("2.5 0.0 2.5\n7 0 1", output.TrimEnd('\n'));
    }
}
