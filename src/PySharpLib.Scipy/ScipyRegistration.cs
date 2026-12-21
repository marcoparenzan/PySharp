// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

using PySharpLib.Importing;

namespace PySharpLib.Scipy;

/// <summary>Registers the <c>scipy</c> subset: integrate, optimize, linalg and signal, all written in Python over numpy.</summary>
public static class ScipyRegistration
{
    public static void Register(Importer importer)
    {
        importer.RegisterSourceModule("scipy", Source("scipy.py"), isPackage: true);
        importer.RegisterSourceModule("scipy.integrate", Source("integrate.py"));
        importer.RegisterSourceModule("scipy.optimize", Source("optimize.py"));
        importer.RegisterSourceModule("scipy.linalg", Source("linalg.py"));
        importer.RegisterSourceModule("scipy.signal", Source("signal.py"), isPackage: true);
        importer.RegisterSourceModule("scipy.signal.windows", Source("windows.py"));
    }

    private static string Source(string name)
    {
        using var stream = typeof(ScipyRegistration).Assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
