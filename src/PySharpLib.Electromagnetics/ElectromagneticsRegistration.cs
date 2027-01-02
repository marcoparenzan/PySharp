// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

using PySharpLib.Importing;

namespace PySharpLib.Electromagnetics;

/// <summary>Registers the <c>electromagnetics</c> module, written in Python over MathemaSharp.Electromagnetics.</summary>
public static class ElectromagneticsRegistration
{
    public static void Register(Importer importer)
    {
        using var stream = typeof(ElectromagneticsRegistration).Assembly.GetManifestResourceStream("electromagnetics.py")!;
        using var reader = new StreamReader(stream);
        importer.RegisterSourceModule("electromagnetics", reader.ReadToEnd());
    }
}
