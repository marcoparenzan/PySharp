// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using PySharpLib.Circuits;
using PySharpLib.Numpy;
using PySharpLib.Scipy;

namespace PySharp.Tests.M24_Science;

public class ScienceModulesTests
{
    private static string Run(string code)
    {
        var output = new StringWriter();
        var engine = Py.NewEngine(output);
        NumpyRegistration.Register(engine.Importer);
        ScipyRegistration.Register(engine.Importer);
        CircuitsRegistration.Register(engine.Importer);
        engine.Run(code);
        return output.ToString().Replace("\r\n", "\n").TrimEnd();
    }

    [Theory]
    [InlineData("z = cmath.exp(1j * math.pi / 2)\nprint(round(z.real, 12), round(z.imag, 12))", "0.0 1.0")]
    [InlineData("print(round(cmath.phase(-1), 6))", "3.141593")]
    [InlineData("z = cmath.sqrt(-4)\nprint(z.real, z.imag)", "0.0 2.0")]
    public void Cmath(string code, string expected)
        => Assert.Equal(expected, Run("import cmath, math\n" + code));

    [Theory]
    [InlineData("print(complex(1j, 0) == 1j, complex(0, 1) ** 2)", "True (-1+0j)")]
    [InlineData("z = 2 ** 1j\nprint(round(abs(z), 12))", "1.0")]
    public void ComplexConstructorAndPower(string code, string expected) => Assert.Equal(expected, Run(code));

    [Theory]
    [InlineData("print(np.repeat([1.0, 2.0], [2, 3]).tolist())", "[1.0, 1.0, 2.0, 2.0, 2.0]")]
    [InlineData("print(np.repeat([1, 2], 2).tolist())", "[1, 1, 2, 2]")]
    [InlineData("print(np.repeat(np.array([[1, 2]]), [1, 2], axis=1).tolist())", "[[1, 2, 2]]")]
    [InlineData("x = np.linalg.solve(np.array([[1j, 0], [0, 2.0]]), np.array([1.0, 4.0]))\nprint(x.tolist())", "[-1j, (2+0j)]")]
    [InlineData("print(np.cumsum(np.array([1, 2, 3])).tolist())", "[1, 3, 6]")]
    [InlineData("print(np.interp(2.5, [1, 2, 3], [10, 20, 30]))", "25.0")]
    public void NumpyAdditions(string code, string expected) => Assert.Equal(expected, Run("import numpy as np\n" + code));

    [Theory]
    [InlineData("from scipy.integrate import solve_ivp\ns = solve_ivp(lambda t, y: [-y[0]], (0, 1), [1.0], rtol=1e-9)\nprint(round(float(s.y[0][-1]), 6))", "0.367879")]
    [InlineData("from scipy.integrate import quad\nprint(round(quad(lambda x: x * x, 0, 3)[0], 6))", "9.0")]
    [InlineData("from scipy.optimize import brentq\nprint(round(brentq(lambda x: x * x - 2, 0, 2), 6))", "1.414214")]
    [InlineData("from scipy.linalg import expm\nprint(round(float(expm(np.array([[0.0, 0.0], [0.0, 1.0]]))[1, 1]), 6))", "2.718282")]
    public void Scipy(string code, string expected) => Assert.Equal(expected, Run("import numpy as np\n" + code));

    [Fact]
    public void CircuitDcSolvesADivider()
        => Assert.Equal("5.0 -0.005", Run("""
            from circuits import circuit_dc
            r = circuit_dc(['V1 in 0 10', 'R1 in out 1k', 'R2 out 0 1k'])
            print(round(r.v['out'], 9), round(r.current['V1'], 9))
            """));

    [Fact]
    public void SchematicIsShownAsSvg()
        => Assert.Equal("True", Run("from circuits import schematic\nprint('<svg' in schematic(['resistor 0,0 2,0 R'])._repr_html_())"));
}
