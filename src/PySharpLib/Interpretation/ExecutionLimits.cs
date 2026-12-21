// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

using System.Diagnostics;
using PySharpLib.Runtime;

namespace PySharpLib.Interpretation;

/// <summary>What a host can deny to the scripts it runs. Both limits are off by default: PySharp behaves as before.</summary>
public sealed partial class Interp
{
    /// <summary>
    /// When false, scripts cannot reach the computer: they import only the modules in <see cref="AllowedModules"/> (and .py
    /// files found in the folders the host listed in <c>Importer.SearchPaths</c>, whatever the script does to
    /// <c>sys.path</c>), <c>open</c> and the file and network functions of the add-on modules are refused, and .NET objects
    /// given by the host cannot hand out reflection types.
    /// This is not process isolation: it does not limit memory, and what a host object does with its own methods is the
    /// host's responsibility.
    /// </summary>
    public bool AllowHostAccess { get; set; } = true;

    /// <summary>
    /// The modules a script may import when <see cref="AllowHostAccess"/> is false; a name also allows its submodules.
    /// Starts with modules that only compute. Adding a module grants what that module does.
    /// </summary>
    public HashSet<string> AllowedModules { get; } = new(DefaultAllowedModules, StringComparer.Ordinal);

    private static readonly string[] DefaultAllowedModules =
    [
        "__future__", "abc", "array", "base64", "binascii", "bisect", "builtins", "calendar", "cmath", "collections", "colorsys",
        "contextlib", "contextvars", "copy", "dataclasses", "datetime", "decimal", "enum", "errno", "fnmatch", "functools",
        "hashlib", "heapq", "hmac", "html", "io", "ipaddress", "itertools", "json", "keyword", "math", "numbers", "numpy",
        "operator", "queue", "random", "re", "secrets", "shlex", "string", "struct", "textwrap", "time", "typing",
        "unicodedata", "uuid", "warnings", "weakref",
    ];

    internal bool IsModuleAllowed(string name)
    {
        if (AllowHostAccess) return true;
        for (var n = name; ; )
        {
            if (AllowedModules.Contains(n)) return true;
            int dot = n.LastIndexOf('.');
            if (dot < 0) return false;
            n = n[..dot];
        }
    }

    /// <summary>Raises <c>PermissionError</c> when the host denies access to the computer.</summary>
    public void DemandHostAccess(string function)
    {
        if (!AllowHostAccess)
            throw PyErr.Raise(PyErr.PermissionErrorClass, $"{function}: not allowed by the host of this script");
    }

    /// <summary>
    /// Longest time one call from the host may run (<see cref="RunModule"/>, a function call). Null: no limit.
    /// Checked between statements, calls and comprehension steps, so one long operation on a whole array is not interrupted.
    /// </summary>
    public TimeSpan? CallTimeLimit { get; set; }

    private int _entries;
    private long _deadline; // Stopwatch timestamp; 0 = no limit running
    private bool _restrictedBefore;

    /// <summary>Starts the clock at the outermost call; nested calls share it. Pair with <see cref="LeaveCall"/>.</summary>
    private void EnterCall()
    {
        if (Interlocked.Increment(ref _entries) != 1) return;
        _deadline = CallTimeLimit is { } limit ? Stopwatch.GetTimestamp() + (long)(limit.TotalSeconds * Stopwatch.Frequency) : 0;
        _restrictedBefore = ClrMarshal.Restricted.Value;
        ClrMarshal.Restricted.Value = !AllowHostAccess;
        ClrMarshal.RegexTimeout.Value = CallTimeLimit;
    }

    private void LeaveCall()
    {
        if (Interlocked.Decrement(ref _entries) != 0) return;
        _deadline = 0;
        ClrMarshal.Restricted.Value = _restrictedBefore;
    }

    internal void CheckDeadline()
    {
        if (_deadline != 0 && Stopwatch.GetTimestamp() > _deadline)
            throw new PyTimeLimitException(CallTimeLimit ?? TimeSpan.Zero);
    }

    /// <summary>
    /// A .NET exception that is not the interpreter's own control flow: the script gets it as a Python exception, and so
    /// does the host. The time limit and cancellation stay what they are.
    /// </summary>
    internal static bool IsUnexpected(Exception e) => e is not (PyRaise or PyTimeLimitException or BreakSignal
        or ContinueSignal or ReturnSignal or OperationCanceledException or PySyntaxError);

    private const long MaxBoundedBits = 1_000_000;

    /// <summary>Under a limit, refuses an integer so large that the one operation that makes it could run for minutes.</summary>
    internal void DemandSmallInteger(long bits)
    {
        if ((_deadline != 0 || !AllowHostAccess) && (bits > MaxBoundedBits || bits < 0))
            throw PyErr.Raise(PyErr.MemoryErrorClass, "integer too large for a script with limits");
    }

    /// <summary>The time left to the running call, or null when there is no limit.</summary>
    internal TimeSpan? TimeLeft => _deadline == 0 ? null
        : TimeSpan.FromSeconds(Math.Max(0, _deadline - Stopwatch.GetTimestamp()) / (double)Stopwatch.Frequency);
}

/// <summary>
/// A call ran longer than <see cref="Interp.CallTimeLimit"/>. It is not a Python exception, so the script's own
/// <c>try</c>/<c>except</c> cannot swallow it.
/// </summary>
public sealed class PyTimeLimitException : Exception
{
    public TimeSpan Limit { get; }

    public PyTimeLimitException(TimeSpan limit) : base($"The script ran longer than the {limit.TotalSeconds:0.###} s allowed for one call.")
        => Limit = limit;
}
