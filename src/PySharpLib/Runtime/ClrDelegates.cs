// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;
using PySharpLib.Interpretation;

namespace PySharpLib.Runtime;

/// <summary>
/// A Python callable where .NET expects a delegate: the delegate passes its arguments to the callable, on the
/// interpreter that converted it, and converts what comes back to its return type. An exception raised in Python goes
/// through the .NET code as it is and reaches the script again.
/// The delegate runs on whatever thread calls it; .NET code that calls it from several threads at once runs the
/// interpreter concurrently, as Python threads do, without a global lock.
/// </summary>
internal static class ClrDelegates
{
    private static readonly ConcurrentDictionary<Type, Func<Func<object[], object>, Delegate>> Factories = new();
    private static readonly MethodInfo InvokePython = typeof(ClrDelegates).GetMethod(nameof(Invoke), BindingFlags.NonPublic | BindingFlags.Static)!;

    public static bool IsCallable(object value) => value switch
    {
        PyFunction or PyBoundMethod or PyBuiltinFunction or PyStaticMethod or PyClass => true,
        PyInstance instance => instance.Class.TryLookup("__call__", out _),
        _ => false,
    };

    /// <summary>False when the delegate type cannot be made, or the function cannot take its arguments.</summary>
    public static bool TryCreate(object callable, Type delegateType, out Delegate? result)
    {
        result = null;
        if (Interp.Active is not { } interp || delegateType.IsAbstract || delegateType.ContainsGenericParameters
            || delegateType.GetMethod("Invoke") is not { } invoke) return false;
        var parameters = invoke.GetParameters();
        if (parameters.Any(p => p.ParameterType.IsByRef || p.ParameterType.IsByRefLike || p.ParameterType.IsPointer)
            || invoke.ReturnType.IsByRef || invoke.ReturnType.IsByRefLike || !Takes(callable, parameters.Length)) return false;
        result = Factories.GetOrAdd(delegateType, Compile)(arguments => interp.Call(callable, arguments));
        return true;
    }

    // Overloads that differ only in how many arguments their delegate takes are told apart by the function's own list.
    private static bool Takes(object callable, int count)
    {
        var (function, given) = callable switch
        {
            PyFunction f => (f, count),
            PyBoundMethod { Function: PyFunction f } => (f, count + 1),
            _ => (null, 0),
        };
        if (function is null) return true;
        // An async or generator function does not give its result when called.
        if (function.IsAsync || function.IsGenerator) return false;
        var list = function.Params;
        if (list.KwOnly.Any(p => !function.Defaults.ContainsKey(p.Name))) return false;
        int required = list.Positional.Count(p => !function.Defaults.ContainsKey(p.Name));
        return given >= required && (list.StarArgs is { Length: > 0 } || given <= list.Positional.Count);
    }

    private static Func<Func<object[], object>, Delegate> Compile(Type delegateType)
    {
        var invoke = delegateType.GetMethod("Invoke")!;
        var call = Expression.Parameter(typeof(Func<object[], object>));
        var parameters = invoke.GetParameters().Select(p => Expression.Parameter(p.ParameterType)).ToArray();
        var arguments = Expression.NewArrayInit(typeof(object), parameters.Select(p => Expression.Convert(p, typeof(object))));
        Expression body = invoke.ReturnType == typeof(void)
            ? Expression.Block(typeof(void), Expression.Invoke(call, Expression.Call(typeof(ClrDelegates), nameof(ToPython), null, arguments)))
            : Expression.Call(InvokePython.MakeGenericMethod(invoke.ReturnType), call, arguments);
        var factory = Expression.Lambda<Func<Func<object[], object>, Delegate>>(Expression.Lambda(delegateType, body, parameters), call);
        return factory.Compile();
    }

    private static object[] ToPython(object?[] arguments) => Array.ConvertAll(arguments, ClrMarshal.ToPython);

    private static T Invoke<T>(Func<object[], object> call, object?[] arguments)
    {
        var value = call(ToPython(arguments));
        // A tuple is taken where a list is, as an array or a list.
        var given = value is PyTuple tuple && typeof(T) != typeof(object) && !typeof(T).IsInstanceOfType(value)
            ? new PyList(tuple.Items.ToList()) : value;
        return ClrMarshal.TryToClr(given, typeof(T), out var result)
            ? (T)result!
            : throw PyErr.TypeError($"a function called by .NET returned {PyOps.TypeName(value)}, where {typeof(T).Name} is expected");
    }
}
