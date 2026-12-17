// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

using System.Runtime.CompilerServices;

namespace PySharpLib.Runtime;

/// <summary>
/// For the walkers that recurse over data or syntax of any depth: a stack overflow ends the host process and cannot be
/// caught, so they raise <c>RecursionError</c> while there is still stack left.
/// </summary>
internal static class StackGuard
{
    public static void Check()
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw PyErr.Raise(PyErr.RecursionErrorClass, "maximum recursion depth exceeded");
    }
}
