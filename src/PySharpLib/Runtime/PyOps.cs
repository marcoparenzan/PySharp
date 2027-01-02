// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

using System.Globalization;
using System.Numerics;
using System.Text;
using PySharpLib.Interpretation;

namespace PySharpLib.Runtime;

/// <summary>Python iterator over a C# IEnumerator.</summary>
public sealed class PyIterator
{
    public IEnumerator<object> Enumerator { get; }
    public PyIterator(IEnumerator<object> enumerator) => Enumerator = enumerator;
}

/// <summary>Fundamental operations on Python values.</summary>
public static class PyOps
{
    // ---------------------------------------------------------------- types

    public static string TypeName(object o) => o switch
    {
        PyNone => "NoneType",
        bool => "bool",
        BigInteger => "int",
        double => "float",
        string => "str",
        PyBytes => "bytes",
        PyByteArray => "bytearray",
        PyList => "list",
        PyTuple => "tuple",
        PyDict => "dict",
        PySet => "set",
        PyFrozenSet => "frozenset",
        PyDictKeysView => "dict_keys",
        PyRange => "range",
        PySlice => "slice",
        PyFunction or PyBuiltinFunction => "function",
        PyCode => "code",
        PyBoundMethod => "method",
        // Real CPython: type(classmethod(f)).__name__ == "classmethod" (and staticmethod/property
        // likewise) — previously fell through to the raw C# class name ("PyClassMethod" etc.),
        // breaking isinstance(x, classmethod)/x.__class__ for real pydantic v1's own @validator/
        // @root_validator internals (`is_untouched`, `main.py`: `isinstance(v, (property, type,
        // classmethod, staticmethod))`, used to recognize a validator method isn't a plain field).
        PyClassMethod => "classmethod",
        PyStaticMethod => "staticmethod",
        PyProperty => "property",
        PyClass => "type",
        PyInstance i => i.Class.Name,
        PyModule => "module",
        PyIterator or PyGenerator => "iterator",
        PyCoroutine => "coroutine",
        PyAsyncGenerator => "async_generator",
        PyTask => "Task",
        PyFuture => "Future",
        PyEventLoop => "AbstractEventLoop",
        ClrObject clr => clr.Type.Name,
        ClrType => "type",
        ClrMethod => "builtin_function_or_method",
        PyEllipsis => "ellipsis",
        PyNotImplemented => "NotImplementedType",
        _ => o.GetType().Name,
    };

    // ---------------------------------------------------------------- truthiness

    public static bool Truthy(Interp interp, object o) => o switch
    {
        PyNone => false,
        bool b => b,
        BigInteger i => !i.IsZero,
        double d => d != 0.0,
        string s => s.Length > 0,
        PyBytes b => b.Length > 0,
        PyByteArray b => b.Data.Count > 0,
        PyList l => l.Items.Count > 0,
        PyTuple t => t.Items.Length > 0,
        PyDict d => d.Count > 0,
        PySet s => s.Items.Count > 0,
        PyFrozenSet s => s.Items.Count > 0,
        PyRange r => r.Count > 0,
        PyInstance inst => InstanceTruthy(interp, inst),
        _ => true,
    };

    private static bool InstanceTruthy(Interp interp, PyInstance inst)
    {
        if (interp.TryCallMethod(inst, "__bool__", Array.Empty<object>(), out var r))
            return r is bool b ? b : throw PyErr.TypeError("__bool__ should return bool");
        if (interp.TryCallMethod(inst, "__len__", Array.Empty<object>(), out var len))
            return !AsBigInt(len, "__len__").IsZero;
        return true;
    }

    // ---------------------------------------------------------------- numbers

    public static bool IsNumber(object o) => o is bool or BigInteger or double;

    public static BigInteger AsBigInt(object o, string what) => o switch
    {
        BigInteger i => i,
        bool b => b ? BigInteger.One : BigInteger.Zero,
        PyInstance { Native: IPyNumberLike n } when n.TryAsBigInt(out var nv) => nv,
        // IntEnum members: the value attribute is the underlying integer
        PyInstance inst when inst.Dict.TryGet("value", out var v) && v is BigInteger ev => ev,
        _ => throw PyErr.TypeError($"{what}: expected int, got {TypeName(o)}"),
    };

    public static double AsDouble(object o) => o switch
    {
        double d => d,
        BigInteger i => (double)i,
        bool b => b ? 1.0 : 0.0,
        PyInstance { Native: IPyNumberLike n } when n.TryAsDouble(out var nd) => nd,
        PyInstance inst when inst.Dict.TryGet("value", out var v) && v is BigInteger ev => (double)ev,
        _ => throw PyErr.TypeError($"expected number, got {TypeName(o)}"),
    };

    /// <summary>Sequence index (supports negatives). Raises IndexError if out of range.</summary>
    public static int SeqIndex(object index, int len, string typeName)
    {
        var bi = index is bool b ? (b ? BigInteger.One : BigInteger.Zero)
            : index is PyInstance { Native: IPyNumberLike nl } && nl.TryAsBigInt(out var nlv) ? nlv
            : index as BigInteger? ?? throw PyErr.TypeError(
                $"{typeName} indices must be integers, not {TypeName(index)}");
        var i = (int)bi;
        if (i < 0)
            i += len;
        if (i < 0 || i >= len)
            throw PyErr.IndexError($"{typeName} index out of range");
        return i;
    }

    // ---------------------------------------------------------------- equality and hash

    /// <summary>Python equality for builtin types (instances use identity; __eq__ is handled by Interp.RichCompare).</summary>
    public static bool PyEquals(object a, object b)
    {
        // containers only: they are what nests, and raising the error itself compares strings
        if (a is PyList or PyTuple or PyDict or PySet or PyFrozenSet) StackGuard.Check();
        // The identity fast path is correct for every builtin type EXCEPT `double`: real Python
        // (real CPython included) never short-circuits `==` on identity at the language level —
        // `x = float('nan'); x == x` is really `False`, IEEE 754's NaN-never-equals-itself holding
        // even for the exact same object. Found via NUMPY_PLAN.md Phase 7 (`np.nan != np.nan`
        // printing `False` instead of `True`, traced to this shortcut misfiring only because both
        // sides read the same already-boxed NaN).
        if (ReferenceEquals(a, b) && a is not double)
            return true;
        // A class that defines __eq__ (a dataclass, a pandas Timestamp, a user class) decides equality of its own instances:
        // dict keys, set members and tuple elements compare through it, as in CPython.
        if ((a is PyInstance || b is PyInstance) && TryUserEquals(a, b, out var userEq))
            return userEq;
        // Real CPython: a `str` subclass instance (e.g. real sqlalchemy's own `quoted_name(str)`)
        // hashes/compares by *value*, exactly like a plain str — `d[quoted_name("x")]` and `d["x"]`
        // are the same dict slot. Checked before the generic PyInstance dead-end below (which has no
        // value-equality case for any instance — every other user class compares by identity only,
        // a separate, pre-existing simplification unrelated to this).
        if (a is PyInstance sia && sia.StrValue is not null)
            return b is string sbv ? sia.StrValue == sbv
                : b is PyInstance sib && sib.StrValue is not null && sia.StrValue == sib.StrValue;
        if (b is PyInstance sib2 && sib2.StrValue is not null)
            return a is string sav && sav == sib2.StrValue;
        // Same reasoning for a real `class Foo(int): ...` instance (see IntMethods' own doc comment,
        // TypeMethods.cs) — but scoped specifically to instances whose class derives from the "int"
        // pseudo-base, not any PyInstance that merely happens to carry a `.Dict["value"]` BigInteger
        // (e.g. a plain, non-int `Enum` member with an int value, which must NOT become numerically
        // hashable/equal-by-value at this low level — only a real int subclass does in CPython).
        if (a is PyInstance iia && IsIntSubclassInstance(iia, out var iiaVal))
            return b switch
            {
                BigInteger bb => iiaVal == bb,
                bool bbool => iiaVal == (bbool ? BigInteger.One : BigInteger.Zero),
                PyInstance iib when IsIntSubclassInstance(iib, out var iibVal) => iiaVal == iibVal,
                _ => false,
            };
        if (b is PyInstance iib2 && IsIntSubclassInstance(iib2, out var iib2Val))
            return a switch
            {
                BigInteger ab => ab == iib2Val,
                bool abool => (abool ? BigInteger.One : BigInteger.Zero) == iib2Val,
                _ => false,
            };
        switch (a)
        {
            case bool ab when b is bool bb: return ab == bb;
            case bool or BigInteger or double when IsNumber(b):
            {
                if (a is double || b is double)
                {
                    double da = AsDouble(a), db = AsDouble(b);
                    // large ints vs double: comparison via double is sufficient for our uses
                    return da == db;
                }
                return AsBigInt(a, "eq") == AsBigInt(b, "eq");
            }
            case string sa when b is string sb: return sa == sb;
            case PyBytes ba when b is PyBytes bb: return ba.Equals(bb);
            case PyByteArray baa when b is PyByteArray bab: return baa.Data.SequenceEqual(bab.Data);
            case PyByteArray baa when b is PyBytes bab: return baa.Data.SequenceEqual(bab.Data);
            case PyBytes bab2 when b is PyByteArray baa2: return baa2.Data.SequenceEqual(bab2.Data);
            case PyTuple ta when b is PyTuple tb:
                if (ta.Items.Length != tb.Items.Length)
                    return false;
                for (int i = 0; i < ta.Items.Length; i++)
                    if (!PyEquals(ta.Items[i], tb.Items[i]))
                        return false;
                return true;
            case PyList la when b is PyList lb:
                if (la.Items.Count != lb.Items.Count)
                    return false;
                for (int i = 0; i < la.Items.Count; i++)
                    if (!PyEquals(la.Items[i], lb.Items[i]))
                        return false;
                return true;
            case PyDict da when b is PyDict db:
                if (da.Count != db.Count)
                    return false;
                foreach (var e in da.Entries)
                {
                    if (!db.TryGet(e.Key, out var v) || !PyEquals(e.Value, v))
                        return false;
                }
                return true;
            case PySet seta when b is PySet setb:
                return seta.Items.SetEquals(setb.Items);
            case PyFrozenSet fa when b is PyFrozenSet fb:
                return fa.Items.SetEquals(fb.Items);
            case PyNone when b is PyNone: return true;
            case PyRange ra when b is PyRange rb:
            {
                // two ranges are equal if they represent the same sequence
                var lenA = ra.Count;
                if (lenA != rb.Count)
                    return false;
                if (lenA == 0)
                    return true;
                if (ra.Start != rb.Start)
                    return false;
                return lenA == 1 || ra.Step == rb.Step;
            }
        }
        return false;
    }

    /// <summary>True when `inst` is a real `class Foo(int): ...` subclass instance (not merely any
    /// PyInstance that happens to carry a `.Dict["value"]` BigInteger, e.g. a plain non-int `Enum`
    /// member) — see PyEquals'/PyHash's own use of this just above/below.</summary>
    private static bool IsIntSubclassInstance(PyInstance inst, out BigInteger value)
    {
        if (inst.Class.IsSubclassOf(Interp.GetPseudoBaseClass("int"))
            && inst.Dict.TryGet("value", out var v) && v is BigInteger bi)
        {
            value = bi;
            return true;
        }
        value = default;
        return false;
    }

    public static int PyHash(object o)
    {
        if (o is PyTuple or PyFrozenSet) StackGuard.Check(); // containers are what nests
        return PyHashCore(o);
    }

    /// <summary><c>object.__hash__</c>: what the default hash is, without consulting a <c>__hash__</c> the instance's class defines
    /// (a class that assigns <c>__hash__ = Base.__hash__</c> reaches this; going through <see cref="PyHash"/> would call itself).</summary>
    public static int DefaultHash(object o)
        => o is PyInstance i && i.StrValue is null && !IsIntSubclassInstance(i, out _)
            ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o)
            : PyHash(o);

    private static int PyHashCore(object o) => o switch
    {
        PyNone => 0,
        bool b => b ? 1 : 0,
        BigInteger i => i.GetHashCode() == int.MinValue ? 0 : HashBigInt(i),
        double d => HashDouble(d),
        string s => s.GetHashCode(),
        // A `str`/`int` subclass instance hashes exactly like its plain value — see PyEquals' own
        // matching cases just above.
        PyInstance si when si.StrValue is not null => si.StrValue.GetHashCode(),
        PyInstance ii when IsIntSubclassInstance(ii, out var iv) => HashBigInt(iv),
        PyBytes b => b.GetHashCode(),
        PyTuple t => HashTuple(t),
        PyFrozenSet f => f.Items.Aggregate(0, (acc, x) => acc ^ PyHash(x)),
        PyList or PyDict or PySet or PyByteArray
            => throw PyErr.TypeError($"unhashable type: '{TypeName(o)}'"),
        PyInstance hi when TryUserHash(hi, out var userHash) => userHash,
        _ => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o),
    };

    /// <summary><c>a == b</c> through a user-level <c>__eq__</c> (the left operand's, else the right operand's reflected one).
    /// False when neither side defines one (the caller then falls back to the structural/identity rules).</summary>
    private static bool TryUserEquals(object a, object b, out bool result)
    {
        result = false;
        if (Interp.Active is not { } ip) return false;
        if (a is PyInstance ia && ia.Class.TryLookup("__eq__", out var ma) && ma is not PyNone)
        {
            var r = ip.Call(new PyBoundMethod(ia, ma), new[] { b });
            if (r is not PyNotImplemented) { result = Truthy(ip, r); return true; }
        }
        if (b is PyInstance ib && ib.Class.TryLookup("__eq__", out var mb) && mb is not PyNone)
        {
            var r = ip.Call(new PyBoundMethod(ib, mb), new[] { a });
            if (r is not PyNotImplemented) { result = Truthy(ip, r); return true; }
        }
        return false;
    }

    /// <summary><c>hash(x)</c> through a user-level <c>__hash__</c>; an explicit <c>__hash__ = None</c> makes the instance unhashable.</summary>
    private static bool TryUserHash(PyInstance inst, out int hash)
    {
        hash = 0;
        if (Interp.Active is not { } ip || !inst.Class.TryLookup("__hash__", out var m)) return false;
        if (m is PyNone) throw PyErr.TypeError($"unhashable type: '{TypeName(inst)}'");
        var r = ip.Call(new PyBoundMethod(inst, m), Array.Empty<object>());
        hash = r switch { BigInteger bi => HashBigInt(bi), bool bo => bo ? 1 : 0, _ => throw PyErr.TypeError("__hash__ method should return an integer") };
        return true;
    }

    private static int HashBigInt(BigInteger i) => i.GetHashCode();

    private static int HashDouble(double d)
        // Guarantees hash(1) == hash(1.0) == hash(True)
        => d == Math.Floor(d) && !double.IsInfinity(d) && Math.Abs(d) < 1e18
            ? HashBigInt(new BigInteger(d))
            : d.GetHashCode();

    [ThreadStatic]
    private static int _hashDepth;

    private static int HashTuple(PyTuple t)
    {
        // CPython refuses to hash tuples nested more deeply than its recursion limit; counting here (not trusting the stack size)
        // keeps that answer the same however much stack a frame happens to use.
        if (++_hashDepth > 1000)
        {
            _hashDepth--;
            throw PyErr.Raise(PyErr.RecursionErrorClass, "maximum recursion depth exceeded");
        }
        try
        {
            var h = new HashCode();
            foreach (var item in t.Items)
                h.Add(PyHash(item));
            return h.ToHashCode();
        }
        finally { _hashDepth--; }
    }

    // ---------------------------------------------------------------- repr / str

    /// <summary>Containers being repr'd on the same thread, to catch cycles.</summary>
    [ThreadStatic]
    private static HashSet<object>? _reprGuard;

    public static string Repr(Interp interp, object o)
    {
        if (o is PyList or PyTuple or PyDict or PySet or PyFrozenSet) StackGuard.Check();
        switch (o)
        {
            case PyNone: return "None";
            case bool b: return b ? "True" : "False";
            case BigInteger i: return i.ToString(CultureInfo.InvariantCulture);
            case double d: return ReprDouble(d);
            case string s: return ReprString(s);
            case PyBytes b: return ReprBytes(b.Data);
            case PyByteArray b: return $"bytearray({ReprBytes(b.Data.ToArray())})";
            case PyList l:
                if (!ReprEnter(l)) return "[...]";
                try { return $"[{string.Join(", ", l.Items.Select(x => Repr(interp, x)))}]"; }
                finally { ReprLeave(l); }
            case PyTuple t:
                if (!ReprEnter(t)) return "(...)";
                try
                {
                    return t.Items.Length == 1
                        ? $"({Repr(interp, t.Items[0])},)"
                        : $"({string.Join(", ", t.Items.Select(x => Repr(interp, x)))})";
                }
                finally { ReprLeave(t); }
            case PyDict d:
                if (!ReprEnter(d)) return "{...}";
                try { return $"{{{string.Join(", ", d.Entries.Select(e => $"{Repr(interp, e.Key)}: {Repr(interp, e.Value)}"))}}}"; }
                finally { ReprLeave(d); }
            case PySet s: return s.Items.Count == 0
                ? "set()"
                : $"{{{string.Join(", ", s.Items.Select(x => Repr(interp, x)))}}}";
            case PyFrozenSet s: return $"frozenset({{{string.Join(", ", s.Items.Select(x => Repr(interp, x)))}}})";
            case PyDictKeysView v:
                return $"dict_keys([{string.Join(", ", v.Source.Keys.Select(x => Repr(interp, x)))}])";
            case PyRange r: return r.Step.IsOne
                ? $"range({r.Start}, {r.Stop})"
                : $"range({r.Start}, {r.Stop}, {r.Step})";
            case PySlice s: return $"slice({Repr(interp, s.Start)}, {Repr(interp, s.Stop)}, {Repr(interp, s.Step)})";
            case PyClass c: return $"<class '{c.Name}'>";
            case PyModule m: return $"<module '{m.Name}'>";
            case PyInstance inst:
                if (interp.TryCallMethod(inst, "__repr__", Array.Empty<object>(), out var r2))
                    return r2 as string ?? throw PyErr.TypeError("__repr__ returned non-string");
                return $"<{inst.Class.Name} object at 0x{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(inst):x8}>";
            default:
                return o.ToString() ?? "<unknown>";
        }
    }

    /// <summary>Registers a container in the guard; false if already present (cycle).</summary>
    private static bool ReprEnter(object container)
    {
        _reprGuard ??= new HashSet<object>(ReferenceEqualityComparer.Instance);
        return _reprGuard.Add(container);
    }

    private static void ReprLeave(object container) => _reprGuard?.Remove(container);

    public static string Str(Interp interp, object o)
    {
        switch (o)
        {
            case string s: return s;
            case PyInstance inst:
                if (interp.TryCallMethod(inst, "__str__", Array.Empty<object>(), out var r))
                    return r as string ?? throw PyErr.TypeError("__str__ returned non-string");
                return Repr(interp, o);
            default:
                return Repr(interp, o);
        }
    }

    public static string ReprDouble(double d)
    {
        if (double.IsPositiveInfinity(d)) return "inf";
        if (double.IsNegativeInfinity(d)) return "-inf";
        if (double.IsNaN(d)) return "nan";
        string s = d.ToString("R", CultureInfo.InvariantCulture);
        if (!s.Contains('.') && !s.Contains('e') && !s.Contains('E'))
            s += ".0";
        return s.Replace("E", "e");
    }

    public static string ReprString(string s)
    {
        char quote = s.Contains('\'') && !s.Contains('"') ? '"' : '\'';
        var sb = new StringBuilder(s.Length + 2);
        sb.Append(quote);
        foreach (char c in s)
        {
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c == quote)
                        sb.Append('\\').Append(c);
                    else if (c < 32 || c == 127)
                        sb.Append($"\\x{(int)c:x2}");
                    else
                        sb.Append(c);
                    break;
            }
        }
        sb.Append(quote);
        return sb.ToString();
    }

    public static string ReprBytes(IReadOnlyList<byte> data)
    {
        var sb = new StringBuilder(data.Count + 3);
        sb.Append("b'");
        foreach (byte bt in data)
        {
            switch (bt)
            {
                case (byte)'\\': sb.Append("\\\\"); break;
                case (byte)'\'': sb.Append("\\'"); break;
                case (byte)'\n': sb.Append("\\n"); break;
                case (byte)'\r': sb.Append("\\r"); break;
                case (byte)'\t': sb.Append("\\t"); break;
                default:
                    if (bt < 32 || bt > 126)
                        sb.Append($"\\x{bt:x2}");
                    else
                        sb.Append((char)bt);
                    break;
            }
        }
        sb.Append('\'');
        return sb.ToString();
    }

    // ---------------------------------------------------------------- iteration

    public static object GetIter(Interp interp, object o)
    {
        switch (o)
        {
            case PyIterator or PyGenerator:
                return o;
            case PyList l: return new PyIterator(SnapshotList(l).GetEnumerator());
            case PyTuple t: return new PyIterator(((IEnumerable<object>)t.Items).GetEnumerator());
            case string s: return new PyIterator(s.Select(c => (object)c.ToString()).GetEnumerator());
            case PyBytes b: return new PyIterator(b.Data.Select(x => (object)new BigInteger(x)).GetEnumerator());
            case PyByteArray b: return new PyIterator(b.Data.Select(x => (object)new BigInteger(x)).ToList().GetEnumerator());
            case PyDict d: return new PyIterator(d.Keys.ToList().GetEnumerator());
            case PyDictKeysView v: return new PyIterator(v.Source.Keys.ToList().GetEnumerator());
            case PySet s: return new PyIterator(s.Items.ToList().GetEnumerator());
            case PyFrozenSet s: return new PyIterator(s.Items.ToList().GetEnumerator());
            case PyRange r: return new PyIterator(r.Enumerate().GetEnumerator());
            case PyInstance inst:
            {
                if (interp.TryCallMethod(inst, "__iter__", Array.Empty<object>(), out var it))
                    return it;
                if (inst.Class.TryLookup("__getitem__", out _))
                    return new PyIterator(GetItemIterator(interp, inst).GetEnumerator());
                throw PyErr.TypeError($"'{TypeName(o)}' object is not iterable");
            }
            case PyClass cls when cls.Dict.TryGet("__members__", out var membersObj) && membersObj is PyDict members:
                // iteration over an enum class → its canonical members, in declaration order, each
                // listed once — aliases (two names sharing one member object, see ConvertToEnum) map
                // to the same PyInstance reference, so a reference-identity Distinct() here collapses
                // them back down to one entry per real member, matching real CPython's `list(Enum)`.
                return new PyIterator(members.Values.Distinct().ToList().GetEnumerator());
            case ClrObject clr when ClrBinder.TryEnumerate(clr) is { } items:
                return new PyIterator(items.GetEnumerator());
            case PyClass cls when cls.Dict.ContainsKey(Modules.GenericAliasModule.TypeVarTupleMarker):
                // `*Ts` inside a subscript (PEP 646): unpacks to one item, the variable itself
                return new PyIterator(new[] { (object)cls }.AsEnumerable().GetEnumerator());
            default:
                throw PyErr.TypeError($"'{TypeName(o)}' object is not iterable");
        }
    }

    /// <summary>Real CPython's dict()/dict.update() mapping-protocol check: an object with a `keys()`
    /// method is treated as a mapping (iterate `x.keys()`, fetch each value via `x[key]`) rather than
    /// as an iterable of (key, value) pairs. Found via httpx's `dict(request.headers)` (`_models.py`'s
    /// `_CookieCompatRequest.__init__`) — `Headers` has `keys()`/`__getitem__` but its own `__iter__`
    /// only yields keys, so treating it as a pairs-iterable raised "dictionary update sequence element
    /// is not a pair" instead of building the real header dict.</summary>
    public static bool TryGetMappingItems(Interp interp, object obj, out IEnumerable<(object Key, object Value)> items)
    {
        bool hasKeys = obj switch
        {
            PyInstance inst => inst.Class.TryLookup("keys", out _),
            PyDictKeysView => false,
            _ => false,
        };
        if (!hasKeys)
        {
            items = null!;
            return false;
        }
        var keys = Iterate(interp, interp.CallMethod(obj, "keys", Array.Empty<object>())).ToList();
        items = keys.Select(k => (k, interp.CallMethod(obj, "__getitem__", new[] { k })));
        return true;
    }

    private static IEnumerable<object> SnapshotList(PyList l)
    {
        // Iterate by index like CPython (allows append during the loop)
        for (int i = 0; i < l.Items.Count; i++)
            yield return l.Items[i];
    }

    private static IEnumerable<object> GetItemIterator(Interp interp, PyInstance inst)
    {
        var i = BigInteger.Zero;
        while (true)
        {
            object v;
            try
            {
                v = interp.CallMethod(inst, "__getitem__", new object[] { i });
            }
            catch (PyRaise ex) when (PyErr.Matches(ex.Value, PyErr.IndexErrorClass))
            {
                yield break;
            }
            yield return v;
            i += 1;
        }
    }

    /// <summary>Advances the iterator. False if exhausted (StopIteration absorbed).</summary>
    public static bool IterNext(Interp interp, object iter, out object value)
    {
        interp.CheckDeadline(); // native loops (sum, list, sorted, max…) come through here
        switch (iter)
        {
            case PyIterator it:
                if (it.Enumerator.MoveNext())
                {
                    value = it.Enumerator.Current;
                    return true;
                }
                value = PyNone.Instance;
                return false;
            case PyGenerator gen:
                return gen.MoveNext(interp, out value);
            case PyInstance inst:
                try
                {
                    value = interp.CallMethod(inst, "__next__", Array.Empty<object>());
                    return true;
                }
                catch (PyRaise ex) when (PyErr.Matches(ex.Value, PyErr.StopIterationClass))
                {
                    value = PyNone.Instance;
                    return false;
                }
            default:
                throw PyErr.TypeError($"'{TypeName(iter)}' object is not an iterator");
        }
    }

    public static IEnumerable<object> Iterate(Interp interp, object o)
    {
        var iter = GetIter(interp, o);
        while (IterNext(interp, iter, out var v))
            yield return v;
    }

    // ---------------------------------------------------------------- len / contains

    public static int Len(Interp interp, object o) => o switch
    {
        string s => s.Length,
        PyBytes b => b.Length,
        PyByteArray b => b.Data.Count,
        PyList l => l.Items.Count,
        PyTuple t => t.Items.Length,
        PyDict d => d.Count,
        PyDictKeysView v => v.Source.Count,
        PySet s => s.Items.Count,
        PyFrozenSet s => s.Items.Count,
        PyRange r => (int)r.Count,
        PyInstance inst when interp.TryCallMethod(inst, "__len__", Array.Empty<object>(), out var len)
            => (int)AsBigInt(len, "__len__"),
        ClrObject { Instance: System.Collections.ICollection collection } => collection.Count, // .NET arrays, lists, dictionaries
        _ => throw PyErr.TypeError($"object of type '{TypeName(o)}' has no len()"),
    };

    public static bool Contains(Interp interp, object container, object item)
    {
        switch (container)
        {
            case string s when item is string sub: return s.Contains(sub);
            case string: throw PyErr.TypeError("'in <string>' requires string as left operand");
            case PyBytes b when item is PyBytes sub:
                return sub.Length == 0 || b.Data.AsSpan().IndexOf(sub.Data) >= 0;
            case PyBytes b when item is BigInteger i: return b.Data.Contains((byte)i);
            case PyDict d: return d.ContainsKey(item);
            case PyDictKeysView v: return v.Source.ContainsKey(item);
            case PySet s: return s.Items.Contains(item);
            case PyFrozenSet s: return s.Items.Contains(item);
            case PyInstance inst when interp.TryCallMethod(inst, "__contains__", new[] { item }, out var r):
                return Truthy(interp, r);
            default:
                foreach (var v in Iterate(interp, container))
                {
                    if (interp.RichEquals(v, item))
                        return true;
                }
                return false;
        }
    }
}
