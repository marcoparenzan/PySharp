namespace PySharpLib.Modules;

/// <summary>The cmath module, written in Python over math.</summary>
public static class CMathModule
{
    public const string Source = """
        "Mathematical functions for complex numbers."
        import math

        pi, e, tau, inf, nan = math.pi, math.e, math.tau, math.inf, math.nan
        infj, nanj = complex(0, math.inf), complex(0, math.nan)


        def phase(z):
            z = complex(z)
            return math.atan2(z.imag, z.real)


        def polar(z):
            return abs(complex(z)), phase(z)


        def rect(r, phi):
            return complex(r * math.cos(phi), r * math.sin(phi))


        def exp(z):
            z = complex(z)
            return rect(math.exp(z.real), z.imag)


        def log(z, base=None):
            value = complex(math.log(abs(complex(z))), phase(z))
            return value if base is None else value / log(base)


        def log10(z):
            return log(z) / math.log(10)


        def sqrt(z):
            z = complex(z)
            r = abs(z)
            if r == 0:
                return complex(0, z.imag)
            u = math.sqrt((r + abs(z.real)) / 2)
            v = abs(z.imag) / (2 * u)
            if z.real >= 0:
                return complex(u, math.copysign(v, z.imag))
            return complex(v, math.copysign(u, z.imag))


        def sin(z):
            z = complex(z)
            return complex(math.sin(z.real) * math.cosh(z.imag), math.cos(z.real) * math.sinh(z.imag))


        def cos(z):
            z = complex(z)
            return complex(math.cos(z.real) * math.cosh(z.imag), -math.sin(z.real) * math.sinh(z.imag))


        def tan(z):
            return sin(z) / cos(z)


        def sinh(z):
            return (exp(z) - exp(-complex(z))) / 2


        def cosh(z):
            return (exp(z) + exp(-complex(z))) / 2


        def tanh(z):
            return sinh(z) / cosh(z)


        def asin(z):
            z = complex(z)
            return -1j * log(1j * z + sqrt(1 - z * z))


        def acos(z):
            return math.pi / 2 - asin(z)


        def atan(z):
            z = complex(z)
            return 0.5j * (log(1 - 1j * z) - log(1 + 1j * z))


        def isfinite(z):
            z = complex(z)
            return math.isfinite(z.real) and math.isfinite(z.imag)


        def isinf(z):
            z = complex(z)
            return math.isinf(z.real) or math.isinf(z.imag)


        def isnan(z):
            z = complex(z)
            return math.isnan(z.real) or math.isnan(z.imag)


        def isclose(a, b, rel_tol=1e-09, abs_tol=0.0):
            a, b = complex(a), complex(b)
            return a == b or abs(a - b) <= max(rel_tol * max(abs(a), abs(b)), abs_tol)
        """;
}
