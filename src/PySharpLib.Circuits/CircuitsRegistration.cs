// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

using PySharpLib.Importing;

namespace PySharpLib.Circuits;

/// <summary>Registers the <c>circuits</c> module (schematics and circuit analysis), written in Python over MathemaSharp.Circuits and PlotSharp.</summary>
public static class CircuitsRegistration
{
    public static void Register(Importer importer)
    {
        using var stream = typeof(CircuitsRegistration).Assembly.GetManifestResourceStream("circuits.py")!;
        using var reader = new StreamReader(stream);
        importer.RegisterSourceModule("circuits", reader.ReadToEnd());
    }
}
