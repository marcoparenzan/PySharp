// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

using System.Globalization;
using System.Numerics;
using System.Text;
using PySharpLib.Interpretation;

namespace PySharpLib.Runtime;

/// <summary>Dispatch of the attributes/methods of builtin types.</summary>
public static class TypeMethods
{
    public static bool TryGetBuiltinAttr(Interp interp, object obj, string name, out object value)
    {
        // str.upper, dict.get, ... : unbound method on the builtin "class"
        if (obj is PyBuiltinFunction typeFn)
        {
            var typeTable = typeFn.Name switch
            {
                "str" => StrModules.Table,
                "list" => ListMethods.Table,
                "dict" => DictMethods.Table,
                "tuple" => TupleMethods.Table,
                "set" => SetMethods.Table,
                "bytes" => BytesMethods.Table,
                "bytearray" => ByteArrayMethods.Table,
                "type" => TypeConstructorMethods.Table,
                "chain" => ChainMethods.Table,
                "int" => IntMethods.Table,
                _ => null,
            };
            if (typeTable is not null && typeTable.TryGetValue(name, out var unbound))
            {
                value = unbound;
                return true;
            }
            // Universal fallback (was unreachable before: this branch always returned before falling
            // through to the shared one below, meaning `some_builtin_function.__class__` — e.g. after
            // pydantic's real `typing.NewType(...)` stub returns a builtin type object directly —
            // always raised AttributeError instead of returning the "function"/"type" pseudo-class).
            if (name == "__class__")
            {
                value = PySharpLib.Builtins.BuiltinsFactory.TypeNamePseudoClass(interp, obj);
                return true;
            }
            value = PyNone.Instance;
            return false;
        }

        var table = obj switch
        {
            string => StrModules.Table,
            PyList => ListMethods.Table,
            PyDict => DictMethods.Table,
            PyTuple => TupleMethods.Table,
            PySet => SetMethods.Table,
            PyFrozenSet => FrozenSetMethods.Table,
            PyBytes => BytesMethods.Table,
            double => FloatMethods.Table,
            PyByteArray => ByteArrayMethods.Table,
            PyGenerator => GeneratorMethods.Table,
            PyIterator => IteratorMethods.Table,
            PyRange => RangeMethods.Table,
            // Task derives from Future and shares its method surface, plus get_name/set_name — the
            // PyTask case must come first, since it's also a PyFuture and switch patterns match in
            // order.
            PyTask => Modules.AsyncioModule.TaskTable,
            PyFuture => Modules.AsyncioModule.FutureTable,
            PyCoroutine => Modules.AsyncioModule.CoroutineTable,
            PyAsyncGenerator => Modules.AsyncioModule.AsyncGeneratorTable,
            PyEventLoop => Modules.AsyncioModule.EventLoopTable,
            ConcurrentFuture => Modules.ConcurrentModule.FutureTable,
            _ => null,
        };
        if (table is not null && table.TryGetValue(name, out var fn))
        {
            value = new PyBoundMethod(obj, fn);
            return true;
        }
        // data attributes (not methods)
        // every number has a real and an imaginary part; numpy.vdot and friends hand back plain floats here
        if (obj is double or System.Numerics.BigInteger or bool && name is "real" or "imag")
        {
            value = obj is double
                ? (name == "real" ? obj : 0.0)
                : name == "imag" ? System.Numerics.BigInteger.Zero
                : obj is bool flag ? new System.Numerics.BigInteger(flag ? 1 : 0) : obj;
            return true;
        }
        if (obj is PySlice sl)
        {
            switch (name)
            {
                case "start": value = sl.Start; return true;
                case "stop": value = sl.Stop; return true;
                case "step": value = sl.Step; return true;
                case "indices":
                    value = new PyBuiltinFunction("slice.indices", (_, a, _) =>
                    {
                        var length = (BigInteger)a[0];
                        if (length < 0)
                            throw PyErr.ValueError("length should not be negative");
                        var (start, stop, step, _) = sl.Indices((int)BigInteger.Min(length, int.MaxValue));
                        return new PyTuple(new object[] { new BigInteger(start), new BigInteger(stop), new BigInteger(step) });
                    });
                    return true;
            }
        }
        if (obj is PyRange r)
        {
            switch (name)
            {
                case "start": value = r.Start; return true;
                case "stop": value = r.Stop; return true;
                case "step": value = r.Step; return true;
            }
        }
        // Real CPython's Future/Task keep the owning loop in a private `_loop` attribute, read
        // directly (bypassing get_loop()) by real library code for perf. Found via anyio's real
        // `_backends/_asyncio.py` WorkerThread.__init__: `self.loop = root_task._loop`.
        if (obj is PyFuture fut && name == "_loop")
        {
            value = (object?)fut.Loop ?? PyNone.Instance;
            return true;
        }
        // Real CPython Task's private `_must_cancel`/`_fut_waiter` — see PyTask.MustCancel/
        // FutWaiter's own doc comments for why. Found via real anyio's own `_deliver_cancellation`
        // (`_backends/_asyncio.py`), reached tearing down a real `TestClient` request's cancel scope.
        if (obj is PyTask task)
        {
            if (name == "_must_cancel")
            {
                value = task.MustCancel;
                return true;
            }
            if (name == "_fut_waiter")
            {
                value = (object?)task.FutWaiter ?? PyNone.Instance;
                return true;
            }
        }
        // Universal fallback: __iter__/__len__/__contains__ as real, hasattr()-visible *methods* for
        // any builtin value that structurally supports the corresponding protocol via PyOps (dict/
        // list/tuple/set/str/bytes/range/...). The language's own syntax (`for x in d`, `len(d)`, `x
        // in d`) already dispatches straight to PyOps and never needed a Table entry for these names
        // — but explicitly calling them as methods (`d.__iter__()`) or checking `hasattr(d,
        // "__iter__")` (a common real duck-typing idiom) always failed before, since no per-type
        // Table entry existed. Found live via real requests' own `models.py`
        // (`_encode_params`: `hasattr(data, "__iter__")` on a plain dict, deciding whether to
        // urlencode it), reachable from `import requests`.
        if (name == "__iter__")
        {
            try
            {
                PyOps.GetIter(interp, obj); // validate obj is actually iterable; recomputed fresh below
                value = new PyBuiltinFunction("__iter__", (i2, _, _) => PyOps.GetIter(i2, obj));
                return true;
            }
            catch (PyRaise)
            {
            }
        }
        if (name == "__len__")
        {
            try
            {
                int len = PyOps.Len(interp, obj);
                value = new PyBuiltinFunction("__len__", (_, _, _) => (System.Numerics.BigInteger)len);
                return true;
            }
            catch (PyRaise)
            {
            }
        }
        if (name == "__contains__")
        {
            value = new PyBuiltinFunction("__contains__", (i2, a2, _) => PyOps.Contains(i2, obj, a2[0]));
            return true;
        }
        // Universal fallback: `x.__class__` for any builtin value (PyInstance has its own, correct,
        // earlier in Interp.GetAttr's switch — this only runs for everything else: None, str, int,
        // list, ...). Found via a real `NoneType = None.__class__` idiom (pydantic/typing.py).
        if (name == "__class__")
        {
            value = PySharpLib.Builtins.BuiltinsFactory.TypeNamePseudoClass(interp, obj);
            return true;
        }
        value = PyNone.Instance;
        return false;
    }

    // shared helpers
    internal static object Self(object[] args) => args[0];

    internal static object Arg(object[] args, int i, object? def = null)
        => i < args.Length ? args[i] : def ?? throw PyErr.TypeError("missing required argument");

    internal static object? OptArg(object[] args, int i)
        => i < args.Length ? args[i] : null;

    // Accepts either a raw string or a `class Foo(str): ...` subclass instance (see
    // PyInstance.StrValue's own doc comment) — real CPython accepts any str subclass anywhere a
    // plain str is expected. Central helper used by nearly every str method's secondary arguments
    // (sub/sep/prefix/...), so fixing it here covers all of them at once.
    internal static string StrArg(object o, string what) => o switch
    {
        string s => s,
        PyInstance inst when inst.StrValue is not null => inst.StrValue,
        _ => throw PyErr.TypeError($"{what} must be str, not {PyOps.TypeName(o)}"),
    };
}

public static class StrModules
{
    public static readonly Dictionary<string, PyBuiltinFunction> Table = Build();

    private static Dictionary<string, PyBuiltinFunction> Build()
    {
        var t = new Dictionary<string, PyBuiltinFunction>();
        void Add(string name, BuiltinFn fn) => t[name] = new PyBuiltinFunction($"str.{name}", fn);

        Add("upper", (_, a, _) => S(a).ToUpperInvariant());
        Add("lower", (_, a, _) => S(a).ToLowerInvariant());
        Add("casefold", (_, a, _) => S(a).ToLowerInvariant());
        Add("capitalize", (_, a, _) =>
        {
            string s = S(a);
            return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..].ToLowerInvariant();
        });
        Add("title", (_, a, _) =>
        {
            var sb = new StringBuilder();
            bool prevAlpha = false;
            foreach (char c in S(a))
            {
                sb.Append(prevAlpha ? char.ToLowerInvariant(c) : char.ToUpperInvariant(c));
                prevAlpha = char.IsLetter(c);
            }
            return sb.ToString();
        });
        Add("strip", (_, a, _) => StripImpl(S(a), TypeMethods.OptArg(a, 1), both: true, left: false));
        Add("lstrip", (_, a, _) => StripImpl(S(a), TypeMethods.OptArg(a, 1), both: false, left: true));
        Add("rstrip", (_, a, _) => StripImpl(S(a), TypeMethods.OptArg(a, 1), both: false, left: false));
        Add("startswith", (interp, a, _) => MatchesAffix(S(a), a.Length > 1 ? a[1] : "", prefix: true));
        Add("endswith", (interp, a, _) => MatchesAffix(S(a), a.Length > 1 ? a[1] : "", prefix: false));
        Add("find", (_, a, _) => new BigInteger(FindImpl(S(a), a, forward: true)));
        Add("rfind", (_, a, _) => new BigInteger(FindImpl(S(a), a, forward: false)));
        Add("index", (_, a, _) =>
        {
            int i = FindImpl(S(a), a, forward: true);
            if (i < 0)
                throw PyErr.ValueError("substring not found");
            return new BigInteger(i);
        });
        Add("rindex", (_, a, _) =>
        {
            int i = FindImpl(S(a), a, forward: false);
            if (i < 0)
                throw PyErr.ValueError("substring not found");
            return new BigInteger(i);
        });
        Add("count", (_, a, _) =>
        {
            string s = S(a), sub = TypeMethods.StrArg(a[1], "sub");
            if (sub.Length == 0)
                return new BigInteger(s.Length + 1);
            int count = 0, pos = 0;
            while ((pos = s.IndexOf(sub, pos, StringComparison.Ordinal)) >= 0)
            {
                count++;
                pos += sub.Length;
            }
            return new BigInteger(count);
        });
        Add("replace", (_, a, _) =>
        {
            string s = S(a);
            string oldS = TypeMethods.StrArg(a[1], "old");
            string newS = TypeMethods.StrArg(a[2], "new");
            if (a.Length > 3)
            {
                int count = (int)PyOps.AsBigInt(a[3], "count");
                var sb = new StringBuilder();
                int pos = 0;
                while (count-- > 0)
                {
                    int idx = s.IndexOf(oldS, pos, StringComparison.Ordinal);
                    if (idx < 0)
                        break;
                    sb.Append(s, pos, idx - pos).Append(newS);
                    pos = idx + oldS.Length;
                }
                sb.Append(s, pos, s.Length - pos);
                return sb.ToString();
            }
            return oldS.Length == 0 ? s : s.Replace(oldS, newS);
        });
        Add("split", (_, a, _) => SplitImpl(S(a), a, fromRight: false));
        Add("rsplit", (_, a, _) => SplitImpl(S(a), a, fromRight: true));
        Add("splitlines", (_, a, _) =>
            new PyList(S(a).Replace("\r\n", "\n").Replace('\r', '\n')
                .Split('\n') is var lines && lines.Length > 0 && lines[^1].Length == 0
                ? lines[..^1].Select(x => (object)x)
                : lines.Select(x => (object)x)));
        Add("join", (interp, a, _) =>
        {
            string sep = S(a);
            var parts = new List<string>();
            foreach (var item in PyOps.Iterate(interp, a[1]))
            {
                // Real CPython: str.join accepts any str subclass, not just plain str (e.g. real
                // sqlalchemy's own `quoted_name`, a `class quoted_name(str): ...`, joined directly
                // into `", ".join([...])` when composing FROM-clause SQL text).
                parts.Add(item switch
                {
                    string s => s,
                    PyInstance inst when inst.StrValue is not null => inst.StrValue,
                    _ => throw PyErr.TypeError(
                        $"sequence item {parts.Count}: expected str instance, {PyOps.TypeName(item)} found"),
                });
            }
            return string.Join(sep, parts);
        });
        Add("partition", (_, a, _) =>
        {
            string s = S(a), sep = TypeMethods.StrArg(a[1], "sep");
            int i = s.IndexOf(sep, StringComparison.Ordinal);
            return i < 0
                ? new PyTuple(new object[] { s, "", "" })
                : new PyTuple(new object[] { s[..i], sep, s[(i + sep.Length)..] });
        });
        Add("rpartition", (_, a, _) =>
        {
            string s = S(a), sep = TypeMethods.StrArg(a[1], "sep");
            int i = s.LastIndexOf(sep, StringComparison.Ordinal);
            return i < 0
                ? new PyTuple(new object[] { "", "", s })
                : new PyTuple(new object[] { s[..i], sep, s[(i + sep.Length)..] });
        });
        Add("zfill", (_, a, _) =>
        {
            string s = S(a);
            int width = (int)PyOps.AsBigInt(a[1], "width");
            if (s.Length >= width)
                return s;
            string sign = s.StartsWith('-') || s.StartsWith('+') ? s[..1] : "";
            return sign + s[sign.Length..].PadLeft(width - sign.Length, '0');
        });
        Add("ljust", (_, a, _) => S(a).PadRight((int)PyOps.AsBigInt(a[1], "width"), FillChar(a)));
        Add("rjust", (_, a, _) => S(a).PadLeft((int)PyOps.AsBigInt(a[1], "width"), FillChar(a)));
        Add("center", (_, a, _) =>
        {
            string s = S(a);
            int width = (int)PyOps.AsBigInt(a[1], "width");
            char fill = FillChar(a);
            if (s.Length >= width)
                return s;
            int total = width - s.Length;
            int left = total / 2;
            return new string(fill, left) + s + new string(fill, total - left);
        });
        Add("encode", (_, a, kw) =>
        {
            string encoding = a.Length > 1 ? TypeMethods.StrArg(a[1], "encoding")
                : kw is not null && kw.TryGetValue("encoding", out var e) ? TypeMethods.StrArg(e, "encoding")
                : "utf-8";
            if (IsIdna(encoding))
                return new PyBytes(Encoding.ASCII.GetBytes(EncodeIdna(S(a))));
            return new PyBytes(GetEncoding(encoding).GetBytes(S(a)));
        });
        Add("format", (interp, a, kw) => FormatMethod(interp, S(a), a.Skip(1).ToArray(), kw));
        Add("isdigit", (_, a, _) => S(a).Length > 0 && S(a).All(char.IsDigit));
        Add("isalpha", (_, a, _) => S(a).Length > 0 && S(a).All(char.IsLetter));
        // Real CPython: isascii() is True for an empty string too (unlike isdigit/isalpha above).
        // Found via real urllib3's own `util/url.py` (`unicode_is_ascii` helper doing
        // `str.isascii(s)`), reachable from `import requests`.
        Add("isascii", (_, a, _) => S(a).All(c => c < 128));
        Add("isalnum", (_, a, _) => S(a).Length > 0 && S(a).All(char.IsLetterOrDigit));
        Add("isspace", (_, a, _) => S(a).Length > 0 && S(a).All(char.IsWhiteSpace));
        Add("isupper", (_, a, _) => S(a).Any(char.IsLetter) && !S(a).Any(char.IsLower));
        Add("islower", (_, a, _) => S(a).Any(char.IsLetter) && !S(a).Any(char.IsUpper));
        Add("isidentifier", (_, a, _) =>
        {
            string s = S(a);
            return s.Length > 0 && (char.IsLetter(s[0]) || s[0] == '_')
                   && s.All(c => char.IsLetterOrDigit(c) || c == '_');
        });
        Add("removeprefix", (_, a, _) =>
        {
            string s = S(a), p = TypeMethods.StrArg(a[1], "prefix");
            return s.StartsWith(p, StringComparison.Ordinal) ? s[p.Length..] : s;
        });
        Add("removesuffix", (_, a, _) =>
        {
            string s = S(a), p = TypeMethods.StrArg(a[1], "suffix");
            return p.Length > 0 && s.EndsWith(p, StringComparison.Ordinal) ? s[..^p.Length] : s;
        });
        // The dunders below back a real `class Foo(str): ...` subclass instance (a PyInstance — see
        // PyInstance.StrValue's own doc comment) as well as unbound `str.<dunder>` calls, the same
        // reasoning as DictMethods'/ListMethods'/SetMethods' own dunders. Found via real sqlalchemy's
        // own `sql/elements.py` `class quoted_name(util.MemoizedSlots, str): ...`.
        Add("__new__", (interp, a, _) =>
        {
            string value = a.Length > 1 ? PyOps.Str(interp, a[1]) : "";
            return a.Length > 0 && a[0] is PyClass cls
                ? new PyInstance(cls) { StrValue = value }
                : (object)value;
        });
        // Real str.__init__ is a no-op (the value is fixed by __new__) — same reasoning as every
        // other real CPython immutable-value type's __init__.
        Add("__init__", (_, _, _) => PyNone.Instance);
        Add("__str__", (_, a, _) => S(a));
        Add("__repr__", (interp, a, _) => PyOps.Repr(interp, S(a)));
        Add("__len__", (_, a, _) => new BigInteger(S(a).Length));
        Add("__hash__", (_, a, _) => new BigInteger(S(a).GetHashCode()));
        Add("__eq__", (_, a, _) => a[1] switch
        {
            string os => S(a) == os,
            PyInstance oi when oi.StrValue is not null => S(a) == oi.StrValue,
            _ => (object)PyNotImplemented.Instance,
        });
        Add("__getitem__", (interp, a, _) => interp.GetItem(S(a), a[1]));
        Add("__iter__", (_, a, _) => new PyIterator(S(a).Select(c => (object)c.ToString()).GetEnumerator()));
        Add("__contains__", (_, a, _) => S(a).Contains(TypeMethods.StrArg(a[1], "substring"), StringComparison.Ordinal));
        Add("__add__", (_, a, _) => a[1] switch
        {
            string os => S(a) + os,
            PyInstance oi when oi.StrValue is not null => S(a) + oi.StrValue,
            _ => (object)PyNotImplemented.Instance,
        });
        Add("__radd__", (_, a, _) => a[1] switch
        {
            string os => os + S(a),
            PyInstance oi when oi.StrValue is not null => oi.StrValue + S(a),
            _ => (object)PyNotImplemented.Instance,
        });
        Add("__mul__", (_, a, _) => a[1] is BigInteger n ? RepeatStr(S(a), n) : (object)PyNotImplemented.Instance);
        Add("__rmul__", (_, a, _) => a[1] is BigInteger n ? RepeatStr(S(a), n) : (object)PyNotImplemented.Instance);
        foreach (var (dunder, cmp) in new[] { ("__lt__", -1), ("__le__", 0), ("__gt__", 1), ("__ge__", 2) })
        {
            int mode = cmp;
            Add(dunder, (_, a, _) =>
            {
                string? other = a[1] switch { string os => os, PyInstance oi when oi.StrValue is not null => oi.StrValue, _ => null };
                if (other is null)
                    return PyNotImplemented.Instance;
                int c = string.CompareOrdinal(S(a), other);
                return mode switch { -1 => c < 0, 0 => c <= 0, 1 => c > 0, _ => c >= 0 };
            });
        }
        return t;
    }

    // Accepts either a raw string or a PyInstance whose class derives from the "str" pseudo-base —
    // see PyInstance.StrValue's own doc comment.
    private static string S(object[] args) => args[0] switch
    {
        string s => s,
        PyInstance inst when inst.StrValue is not null => inst.StrValue,
        _ => (string)args[0],
    };

    private static string RepeatStr(string s, BigInteger n)
    {
        if (n <= 0)
            return "";
        var sb = new StringBuilder(s.Length * (int)n);
        for (int i = 0; i < (int)n; i++)
            sb.Append(s);
        return sb.ToString();
    }

    private static char FillChar(object[] a)
        => a.Length > 2 ? TypeMethods.StrArg(a[2], "fillchar")[0] : ' ';

    internal static Encoding GetEncoding(string name) => name.ToLowerInvariant().Replace("-", "").Replace("_", "") switch
    {
        "utf8" => new UTF8Encoding(false),
        "ascii" => Encoding.ASCII,
        "latin1" or "iso88591" => Encoding.Latin1,
        "utf16" => Encoding.Unicode,
        "utf16le" => Encoding.Unicode,
        "utf16be" => Encoding.BigEndianUnicode,
        _ => throw PyErr.Raise(PyErr.LookupError, $"unknown encoding: {name}"),
    };

    internal static bool IsIdna(string name) => name.ToLowerInvariant().Replace("-", "").Replace("_", "") == "idna";

    /// <summary>Real IDNA hostname encoding (RFC 3490, "punycode" labels) via .NET's own
    /// System.Globalization.IdnMapping — not a byte<->char System.Text.Encoding at all (a
    /// string-to-string transformation), so it needs its own path rather than fitting GetEncoding's
    /// switch. Found via urllib3's own `util/connection.py` (`host.encode("idna")`, used to detect
    /// whether a hostname is IDNA-encodable before an IPv6-vs-IPv4 DNS lookup decision) and real
    /// requests' own `models.py` (`import encodings.idna` — a module-level "make sure this codec is
    /// registered" import with no functional call at that point), both reachable from `import
    /// requests`. A failure raises the real `UnicodeError` (not e.g. LookupError), matching urllib3's
    /// own `except UnicodeError:` around this exact call.</summary>
    internal static string EncodeIdna(string s)
    {
        try
        {
            return new IdnMapping().GetAscii(s);
        }
        catch (ArgumentException ex)
        {
            throw PyErr.Raise(PyErr.UnicodeErrorClass, ex.Message);
        }
    }

    internal static string DecodeIdna(byte[] data)
    {
        try
        {
            return new IdnMapping().GetUnicode(Encoding.ASCII.GetString(data));
        }
        catch (ArgumentException ex)
        {
            throw PyErr.Raise(PyErr.UnicodeErrorClass, ex.Message);
        }
    }

    private static object StripImpl(string s, object? charsArg, bool both, bool left)
    {
        if (charsArg is null or PyNone)
            return both ? s.Trim() : left ? s.TrimStart() : s.TrimEnd();
        var chars = TypeMethods.StrArg(charsArg, "chars").ToCharArray();
        return both ? s.Trim(chars) : left ? s.TrimStart(chars) : s.TrimEnd(chars);
    }

    private static object MatchesAffix(string s, object affix, bool prefix)
    {
        switch (affix)
        {
            case string sub:
                return prefix ? s.StartsWith(sub, StringComparison.Ordinal) : s.EndsWith(sub, StringComparison.Ordinal);
            case PyTuple t:
                return t.Items.Any(x => x is string sub
                    && (prefix ? s.StartsWith(sub, StringComparison.Ordinal) : s.EndsWith(sub, StringComparison.Ordinal)));
            default:
                throw PyErr.TypeError("startswith/endswith argument must be str or tuple of str");
        }
    }

    private static int FindImpl(string s, object[] a, bool forward)
    {
        string sub = TypeMethods.StrArg(a[1], "sub");
        int start = a.Length > 2 && a[2] is not PyNone ? NormIndex((int)PyOps.AsBigInt(a[2], "start"), s.Length) : 0;
        int end = a.Length > 3 && a[3] is not PyNone ? NormIndex((int)PyOps.AsBigInt(a[3], "end"), s.Length) : s.Length;
        if (start > end)
            return -1;
        string slice = s[start..end];
        int i = forward
            ? slice.IndexOf(sub, StringComparison.Ordinal)
            : slice.LastIndexOf(sub, StringComparison.Ordinal);
        return i < 0 ? -1 : i + start;
    }

    private static int NormIndex(int i, int len)
    {
        if (i < 0)
            i += len;
        return Math.Clamp(i, 0, len);
    }

    private static object SplitImpl(string s, object[] a, bool fromRight)
    {
        object? sepArg = TypeMethods.OptArg(a, 1);
        int maxSplit = a.Length > 2 && a[2] is not PyNone ? (int)PyOps.AsBigInt(a[2], "maxsplit") : -1;

        if (sepArg is null or PyNone)
        {
            // split on whitespace, consecutive groups
            var parts = s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToList();
            if (maxSplit >= 0 && parts.Count > maxSplit + 1)
            {
                if (!fromRight)
                {
                    // reassemble the tail
                    var whitespaceSplit = s.Split((char[]?)null, maxSplit + 1, StringSplitOptions.RemoveEmptyEntries);
                    parts = whitespaceSplit.ToList();
                    if (parts.Count > 0)
                        parts[^1] = parts[^1].TrimStart();
                }
                else
                {
                    var tail = parts.Skip(parts.Count - maxSplit).ToList();
                    var headJoin = string.Join(" ", parts.Take(parts.Count - maxSplit));
                    parts = new List<string> { headJoin };
                    parts.AddRange(tail);
                }
            }
            return new PyList(parts.Select(x => (object)x));
        }

        string sep = TypeMethods.StrArg(sepArg, "sep");
        if (sep.Length == 0)
            throw PyErr.ValueError("empty separator");

        var result = new List<string>();
        if (!fromRight)
        {
            int pos = 0;
            while (maxSplit != 0)
            {
                int idx = s.IndexOf(sep, pos, StringComparison.Ordinal);
                if (idx < 0)
                    break;
                result.Add(s[pos..idx]);
                pos = idx + sep.Length;
                if (maxSplit > 0)
                    maxSplit--;
            }
            result.Add(s[pos..]);
        }
        else
        {
            int pos = s.Length;
            var reversed = new List<string>();
            while (maxSplit != 0)
            {
                int idx = s.LastIndexOf(sep, Math.Max(0, pos - 1), StringComparison.Ordinal);
                if (idx < 0 || idx + sep.Length > pos)
                    break;
                reversed.Add(s[(idx + sep.Length)..pos]);
                pos = idx;
                if (maxSplit > 0)
                    maxSplit--;
            }
            reversed.Add(s[..pos]);
            reversed.Reverse();
            result = reversed;
        }
        return new PyList(result.Select(x => (object)x));
    }

    /// <summary>str.format with auto-numbered {}, {0}, {name}, conversions and format specs.</summary>
    private static string FormatMethod(Interp interp, string fmt, object[] args, Dictionary<string, object>? kwargs)
    {
        var sb = new StringBuilder();
        int auto = 0;
        int i = 0;
        while (i < fmt.Length)
        {
            char c = fmt[i];
            if (c == '{' && i + 1 < fmt.Length && fmt[i + 1] == '{')
            {
                sb.Append('{');
                i += 2;
                continue;
            }
            if (c == '}' && i + 1 < fmt.Length && fmt[i + 1] == '}')
            {
                sb.Append('}');
                i += 2;
                continue;
            }
            if (c != '{')
            {
                sb.Append(c);
                i++;
                continue;
            }

            int close = fmt.IndexOf('}', i);
            if (close < 0)
                throw PyErr.ValueError("Single '{' encountered in format string");
            string field = fmt[(i + 1)..close];
            i = close + 1;

            char conversion = '\0';
            string spec = "";
            int bang = field.IndexOf('!');
            int colon = field.IndexOf(':');
            if (colon >= 0)
            {
                spec = field[(colon + 1)..];
                field = field[..colon];
                bang = field.IndexOf('!');
            }
            if (bang >= 0)
            {
                conversion = field[bang + 1];
                field = field[..bang];
            }

            object value;
            if (field.Length == 0)
            {
                if (auto >= args.Length)
                    throw PyErr.IndexError("Replacement index out of range");
                value = args[auto++];
            }
            else if (field.All(char.IsDigit))
            {
                int idx = int.Parse(field);
                if (idx >= args.Length)
                    throw PyErr.IndexError("Replacement index out of range");
                value = args[idx];
            }
            else
            {
                // name, name.attr, name[key]
                string root = field;
                string rest = "";
                int sepIdx = field.IndexOfAny(new[] { '.', '[' });
                if (sepIdx >= 0)
                {
                    root = field[..sepIdx];
                    rest = field[sepIdx..];
                }
                if (kwargs is null || !kwargs.TryGetValue(root, out value!))
                    throw PyErr.KeyError(root);
                value = ApplyFieldPath(interp, value, rest);
            }

            value = conversion switch
            {
                'r' => PyOps.Repr(interp, value),
                's' => PyOps.Str(interp, value),
                _ => value,
            };
            sb.Append(interp.FormatValue(value, spec));
        }
        return sb.ToString();
    }

    private static object ApplyFieldPath(Interp interp, object value, string path)
    {
        int i = 0;
        while (i < path.Length)
        {
            if (path[i] == '.')
            {
                int end = i + 1;
                while (end < path.Length && path[end] != '.' && path[end] != '[')
                    end++;
                value = interp.GetAttr(value, path[(i + 1)..end]);
                i = end;
            }
            else if (path[i] == '[')
            {
                int end = path.IndexOf(']', i);
                string key = path[(i + 1)..end];
                object index = key.All(char.IsDigit) ? new BigInteger(long.Parse(key)) : key;
                value = interp.GetItem(value, index);
                i = end + 1;
            }
            else
            {
                break;
            }
        }
        return value;
    }

    /// <summary>Formatting old-style "fmt % values".</summary>
    public static string PercentFormat(Interp interp, string fmt, object right)
    {
        object[] values = right switch
        {
            PyTuple t => t.Items,
            PyDict => Array.Empty<object>(), // handled by name
            _ => new[] { right },
        };
        var dict = right as PyDict;
        var sb = new StringBuilder();
        int vi = 0;
        int i = 0;
        while (i < fmt.Length)
        {
            char c = fmt[i];
            if (c != '%')
            {
                sb.Append(c);
                i++;
                continue;
            }
            i++;
            if (i >= fmt.Length)
                throw PyErr.ValueError("incomplete format");
            if (fmt[i] == '%')
            {
                sb.Append('%');
                i++;
                continue;
            }

            // %(name)s
            object value;
            if (fmt[i] == '(')
            {
                int close = fmt.IndexOf(')', i);
                if (close < 0)
                    throw PyErr.ValueError("incomplete format key");
                string key = fmt[(i + 1)..close];
                i = close + 1;
                // Real CPython: a `%(name)s`-shaped placeholder accepts any mapping-*protocol*
                // right-hand side (anything supporting `__getitem__`), not just a literal dict —
                // found via real sqlalchemy's own `sql/cache_key.py` `self.key % anon_map`, where
                // `anon_map` is a custom class with its own `__getitem__`, not a `dict`.
                if (right is PyTuple)
                    throw PyErr.TypeError("format requires a mapping");
                value = dict is not null ? dict[key] : interp.GetItem(right, key);
            }
            else
            {
                value = null!;
            }

            // flags
            bool leftAlign = false, zeroPad = false, plusSign = false, spaceSign = false, alternate = false;
            while (i < fmt.Length && fmt[i] is '-' or '0' or '+' or ' ' or '#')
            {
                switch (fmt[i])
                {
                    case '-': leftAlign = true; break;
                    case '0': zeroPad = true; break;
                    case '+': plusSign = true; break;
                    case ' ': spaceSign = true; break;
                    case '#': alternate = true; break;
                }
                i++;
            }
            int width = 0;
            bool hasWidth = false;
            if (i < fmt.Length && fmt[i] == '*')
            {
                width = (int)PyOps.AsBigInt(values[vi++], "width");
                hasWidth = true;
                i++;
            }
            else
            {
                while (i < fmt.Length && char.IsDigit(fmt[i]))
                {
                    width = width * 10 + (fmt[i++] - '0');
                    hasWidth = true;
                }
            }
            int precision = -1;
            if (i < fmt.Length && fmt[i] == '.')
            {
                i++;
                precision = 0;
                if (i < fmt.Length && fmt[i] == '*')
                {
                    precision = (int)PyOps.AsBigInt(values[vi++], "prec");
                    i++;
                }
                else
                {
                    while (i < fmt.Length && char.IsDigit(fmt[i]))
                        precision = precision * 10 + (fmt[i++] - '0');
                }
            }
            if (i >= fmt.Length)
                throw PyErr.ValueError("incomplete format");
            char conv = fmt[i++];

            if (value is null)
            {
                if (vi >= values.Length)
                    throw PyErr.TypeError("not enough arguments for format string");
                value = values[vi++];
            }

            string piece = conv switch
            {
                's' => PyOps.Str(interp, value),
                'r' => PyOps.Repr(interp, value),
                'a' => PyOps.Repr(interp, value),
                'd' or 'i' or 'u' => FormatInt(value, 10, false, plusSign, spaceSign),
                'x' => FormatInt(value, 16, false, plusSign, spaceSign, alternate ? "0x" : ""),
                'X' => FormatInt(value, 16, true, plusSign, spaceSign, alternate ? "0X" : ""),
                'o' => FormatInt(value, 8, false, plusSign, spaceSign, alternate ? "0o" : ""),
                'f' or 'F' => FormatFixed(value, precision < 0 ? 6 : precision, plusSign, spaceSign),
                'e' or 'E' => PyFormat.Format(interp, PyOps.AsDouble(value),
                    "." + (precision < 0 ? 6 : precision) + conv),
                'g' or 'G' => PyFormat.Format(interp, PyOps.AsDouble(value),
                    "." + (precision < 0 ? 6 : precision) + conv),
                'c' => value is string cs ? cs : ((char)(int)PyOps.AsBigInt(value, "char")).ToString(),
                _ => throw PyErr.ValueError($"unsupported format character '{conv}'"),
            };

            if (conv == 's' && precision >= 0 && piece.Length > precision)
                piece = piece[..precision];

            if (hasWidth && piece.Length < width)
            {
                if (leftAlign)
                    piece = piece.PadRight(width);
                else if (zeroPad && conv is 'd' or 'i' or 'u' or 'x' or 'X' or 'o' or 'f' or 'F' or 'e' or 'E' or 'g' or 'G')
                {
                    string sign = piece.StartsWith('-') || piece.StartsWith('+') || piece.StartsWith(' ') ? piece[..1] : "";
                    piece = sign + piece[sign.Length..].PadLeft(width - sign.Length, '0');
                }
                else
                    piece = piece.PadLeft(width);
            }
            sb.Append(piece);
        }
        return sb.ToString();
    }

    private static string FormatInt(object value, int numBase, bool upper, bool plus, bool space, string prefix = "")
    {
        var n = value is double d ? new BigInteger(d) : PyOps.AsBigInt(value, "int format");
        bool neg = n.Sign < 0;
        var abs = BigInteger.Abs(n);
        string digits = numBase switch
        {
            16 => AbsToBase(abs, 16),
            8 => AbsToBase(abs, 8),
            _ => abs.ToString(),
        };
        if (upper)
            digits = digits.ToUpperInvariant();
        string sign = neg ? "-" : plus ? "+" : space ? " " : "";
        return sign + prefix + digits;
    }

    private static string AbsToBase(BigInteger n, int numBase)
    {
        if (n.IsZero)
            return "0";
        const string digits = "0123456789abcdef";
        var sb = new StringBuilder();
        while (!n.IsZero)
        {
            sb.Insert(0, digits[(int)(n % numBase)]);
            n /= numBase;
        }
        return sb.ToString();
    }

    private static string FormatFixed(object value, int precision, bool plus, bool space)
    {
        double d = PyOps.AsDouble(value);
        string s = Math.Abs(d).ToString("F" + precision, System.Globalization.CultureInfo.InvariantCulture);
        string sign = d < 0 ? "-" : plus ? "+" : space ? " " : "";
        return sign + s;
    }
}

public static class ListMethods
{
    public static readonly Dictionary<string, PyBuiltinFunction> Table = Build();

    private static Dictionary<string, PyBuiltinFunction> Build()
    {
        var t = new Dictionary<string, PyBuiltinFunction>();
        void Add(string name, BuiltinFn fn) => t[name] = new PyBuiltinFunction($"list.{name}", fn);

        Add("append", (_, a, _) =>
        {
            L(a).Items.Add(a[1]);
            return PyNone.Instance;
        });
        Add("extend", (interp, a, _) =>
        {
            L(a).Items.AddRange(PyOps.Iterate(interp, a[1]));
            return PyNone.Instance;
        });
        Add("insert", (_, a, _) =>
        {
            var list = L(a).Items;
            int i = (int)PyOps.AsBigInt(a[1], "index");
            if (i < 0)
                i = Math.Max(0, list.Count + i);
            i = Math.Min(i, list.Count);
            list.Insert(i, a[2]);
            return PyNone.Instance;
        });
        Add("remove", (interp, a, _) =>
        {
            var list = L(a).Items;
            for (int i = 0; i < list.Count; i++)
            {
                if (interp.RichEquals(list[i], a[1]))
                {
                    list.RemoveAt(i);
                    return PyNone.Instance;
                }
            }
            throw PyErr.ValueError("list.remove(x): x not in list");
        });
        Add("pop", (_, a, _) =>
        {
            var list = L(a).Items;
            if (list.Count == 0)
                throw PyErr.IndexError("pop from empty list");
            int i = a.Length > 1 ? (int)PyOps.AsBigInt(a[1], "index") : -1;
            if (i < 0)
                i += list.Count;
            if (i < 0 || i >= list.Count)
                throw PyErr.IndexError("pop index out of range");
            var v = list[i];
            list.RemoveAt(i);
            return v;
        });
        Add("clear", (_, a, _) =>
        {
            L(a).Items.Clear();
            return PyNone.Instance;
        });
        Add("index", (interp, a, _) =>
        {
            var list = L(a).Items;
            for (int i = 0; i < list.Count; i++)
                if (interp.RichEquals(list[i], a[1]))
                    return new BigInteger(i);
            throw PyErr.ValueError($"{PyOps.Repr(interp, a[1])} is not in list");
        });
        Add("count", (interp, a, _) =>
            new BigInteger(L(a).Items.Count(x => interp.RichEquals(x, a[1]))));
        Add("sort", (interp, a, kw) =>
        {
            SortInPlace(interp, L(a).Items, kw);
            return PyNone.Instance;
        });
        Add("reverse", (_, a, _) =>
        {
            L(a).Items.Reverse();
            return PyNone.Instance;
        });
        Add("copy", (_, a, _) => new PyList(L(a).Items));
        // The dunders below back a real `class Foo(list): ...` subclass instance (a PyInstance — see
        // PyInstance.Sequence's own doc comment) as well as unbound `list.<dunder>` calls, the same
        // reasoning as DictMethods' own dunders. Found via real sqlalchemy's own
        // `orm/collections.py` `InstrumentedList(list)`.
        Add("__init__", (interp, a, _) =>
        {
            var list = L(a);
            list.Items.Clear();
            if (a.Length > 1)
                list.Items.AddRange(PyOps.Iterate(interp, a[1]));
            return PyNone.Instance;
        });
        Add("__new__", (_, a, _) => a.Length > 0 && a[0] is PyClass cls ? new PyInstance(cls) : (object)new PyList());
        Add("__getitem__", (interp, a, _) => interp.GetItem(L(a), a[1]));
        Add("__setitem__", (interp, a, _) =>
        {
            interp.SetItem(L(a), a[1], a[2]);
            return PyNone.Instance;
        });
        Add("__delitem__", (interp, a, _) =>
        {
            interp.DelItem(L(a), a[1]);
            return PyNone.Instance;
        });
        Add("__len__", (_, a, _) => new BigInteger(L(a).Items.Count));
        Add("__iter__", (_, a, _) => new PyIterator(new List<object>(L(a).Items).GetEnumerator()));
        Add("__contains__", (interp, a, _) => PyOps.Contains(interp, L(a), a[1]));
        Add("__repr__", (interp, a, _) => PyOps.Repr(interp, L(a)));
        Add("__eq__", (interp, a, _) => a[1] switch
        {
            PyList ol => interp.RichEquals(L(a), ol),
            PyInstance oi when oi.Sequence is not null => interp.RichEquals(L(a), oi.Sequence),
            _ => (object)PyNotImplemented.Instance,
        });
        return t;
    }

    // Accepts either a raw PyList or a PyInstance whose class derives from the "list" pseudo-base —
    // see PyInstance.Sequence's own doc comment.
    private static PyList L(object[] args) => args[0] switch
    {
        PyList l => l,
        PyInstance inst => inst.EnsureSequence(),
        _ => (PyList)args[0],
    };

    /// <summary>Stable sort with key= and reverse= (shared with sorted()).</summary>
    public static void SortInPlace(Interp interp, List<object> items, Dictionary<string, object>? kwargs)
    {
        object? key = null;
        bool reverse = false;
        if (kwargs is not null)
        {
            if (kwargs.TryGetValue("key", out var k) && k is not PyNone)
                key = k;
            if (kwargs.TryGetValue("reverse", out var r))
                reverse = PyOps.Truthy(interp, r);
        }

        var keyed = items
            .Select(x => (Key: key is null ? x : interp.Call(key, new[] { x }), Value: x))
            .ToList();
        // reverse=True keeps equal elements in their original order (as CPython does): sort descending, never reverse the result.
        var comparer = new InterpComparer(interp);
        var sorted = (reverse ? keyed.OrderByDescending(p => p.Key, comparer) : keyed.OrderBy(p => p.Key, comparer)).Select(p => p.Value).ToList();
        items.Clear();
        items.AddRange(sorted);
    }

    private sealed class InterpComparer : IComparer<object>
    {
        private readonly Interp _interp;
        public InterpComparer(Interp interp) => _interp = interp;
        public int Compare(object? x, object? y) => _interp.Compare(x!, y!);
    }
}

/// <summary>The few float methods real code reaches for: <c>is_integer</c>, and the numpy-scalar <c>round</c> / <c>item</c>
/// (PySharp's float64 results are plain Python floats, so they answer for np.float64 too).</summary>
public static class FloatMethods
{
    public static readonly Dictionary<string, PyBuiltinFunction> Table = Build();

    private static Dictionary<string, PyBuiltinFunction> Build()
    {
        var t = new Dictionary<string, PyBuiltinFunction>();
        void Add(string name, BuiltinFn fn) => t[name] = new PyBuiltinFunction($"float.{name}", fn);
        Add("is_integer", (_, a, _) => (double)a[0] is var d && !double.IsNaN(d) && !double.IsInfinity(d) && d == Math.Floor(d));
        Add("item", (_, a, _) => a[0]);
        Add("conjugate", (_, a, _) => a[0]);
        // float.__round__(ndigits=None): without ndigits an int (banker's rounding), with ndigits a float
        Add("__round__", (_, a, _) =>
        {
            double d = (double)a[0];
            if (a.Length < 2 || a[1] is PyNone)
            {
                if (double.IsNaN(d)) throw PyErr.ValueError("cannot convert float NaN to integer");
                if (double.IsInfinity(d)) throw PyErr.OverflowError("cannot convert float infinity to integer");
                return new System.Numerics.BigInteger(Math.Round(d, MidpointRounding.ToEven));
            }
            int digits = (int)(System.Numerics.BigInteger)a[1];
            if (double.IsNaN(d) || double.IsInfinity(d) || digits > 15) return d;
            return digits >= 0 ? Math.Round(d, digits, MidpointRounding.ToEven) : Math.Round(d / Math.Pow(10, -digits), MidpointRounding.ToEven) * Math.Pow(10, -digits);
        });
        Add("round", (_, a, _) =>
        {
            double d = (double)a[0];
            int digits = a.Length > 1 && a[1] is System.Numerics.BigInteger b ? (int)b : 0;
            if (double.IsNaN(d) || double.IsInfinity(d) || digits > 15) return d;
            return digits >= 0 ? Math.Round(d, digits, MidpointRounding.ToEven) : Math.Round(d / Math.Pow(10, -digits), MidpointRounding.ToEven) * Math.Pow(10, -digits);
        });
        return t;
    }
}

public static class DictMethods
{
    public static readonly Dictionary<string, PyBuiltinFunction> Table = Build();

    private static Dictionary<string, PyBuiltinFunction> Build()
    {
        var t = new Dictionary<string, PyBuiltinFunction>();
        void Add(string name, BuiltinFn fn) => t[name] = new PyBuiltinFunction($"dict.{name}", fn);

        Add("get", (_, a, _) => D(a).TryGet(a[1], out var v) ? v : TypeMethods.OptArg(a, 2) ?? PyNone.Instance);
        Add("keys", (_, a, _) => new PyDictKeysView(D(a)));
        Add("values", (_, a, _) => new PyList(D(a).Values));
        Add("items", (_, a, _) =>
            new PyList(D(a).Entries.Select(e => (object)new PyTuple(new[] { e.Key, e.Value }))));
        Add("pop", (_, a, _) =>
        {
            var d = D(a);
            if (d.TryGet(a[1], out var v))
            {
                d.Remove(a[1]);
                return v;
            }
            if (a.Length > 2)
                return a[2];
            throw PyErr.KeyError(a[1]);
        });
        Add("popitem", (_, a, _) =>
        {
            var d = D(a);
            var last = d.LastEntry ?? throw PyErr.KeyError("popitem(): dictionary is empty");
            d.Remove(last.Key);
            return new PyTuple(new[] { last.Key, last.Value });
        });
        Add("setdefault", (_, a, _) =>
        {
            var d = D(a);
            if (d.TryGet(a[1], out var v))
                return v;
            var def = TypeMethods.OptArg(a, 2) ?? PyNone.Instance;
            d[a[1]] = def;
            return def;
        });
        Add("update", (interp, a, kw) =>
        {
            var d = D(a);
            if (a.Length > 1)
            {
                if (a[1] is PyDict other)
                    d.Update(other);
                else if (PyOps.TryGetMappingItems(interp, a[1], out var mapItems))
                {
                    foreach (var (k, v) in mapItems)
                        d[k] = v;
                }
                else
                    foreach (var pair in PyOps.Iterate(interp, a[1]))
                    {
                        var kv = PyOps.Iterate(interp, pair).ToList();
                        if (kv.Count != 2)
                            throw PyErr.ValueError("dictionary update sequence element is not a pair");
                        d[kv[0]] = kv[1];
                    }
            }
            if (kw is not null)
                foreach (var pair in kw)
                    d[pair.Key] = pair.Value;
            return PyNone.Instance;
        });
        Add("clear", (_, a, _) =>
        {
            D(a).Clear();
            return PyNone.Instance;
        });
        Add("copy", (_, a, _) => D(a).Copy());
        // The dunders below back a real `class Foo(dict): ...` subclass instance (a PyInstance, not
        // a raw PyDict — see PyInstance.Mapping's own doc comment) as well as unbound `dict.<dunder>`
        // calls (e.g. real sqlalchemy's own `util/_py_collections.py`: `dict.__init__(new, *args)`,
        // `dict.update(new, __d)` on an `ImmutableDictBase.__new__(cls)`-built instance). D(a) accepts
        // either shape, so the same implementation serves both the "dict" pseudo-base class's own
        // Dict (installed by Interp.GetPseudoBaseClass) and this Table.
        Add("__init__", (interp, a, kw) =>
        {
            var d = D(a);
            if (a.Length > 1)
            {
                if (a[1] is PyDict other)
                    d.Update(other);
                else if (PyOps.TryGetMappingItems(interp, a[1], out var mapItems))
                {
                    foreach (var (k, v) in mapItems)
                        d[k] = v;
                }
                else
                    foreach (var pair in PyOps.Iterate(interp, a[1]))
                    {
                        var kv = PyOps.Iterate(interp, pair).ToList();
                        if (kv.Count != 2)
                            throw PyErr.ValueError("dictionary update sequence element is not a pair");
                        d[kv[0]] = kv[1];
                    }
            }
            if (kw is not null)
                foreach (var pair in kw)
                    d[pair.Key] = pair.Value;
            return PyNone.Instance;
        });
        // dict.__new__(cls): a blank instance of the real (sub)class — unlike object.__new__'s own
        // generic blank-PyInstance path, this specifically exists so `SomeClass.__new__` resolved
        // through a dict-subclass MRO (nothing more specific overriding it) lands here rather than
        // needing its own separate fallback.
        Add("__new__", (_, a, _) => a.Length > 0 && a[0] is PyClass cls ? new PyInstance(cls) : (object)new PyDict());
        Add("__setitem__", (_, a, _) =>
        {
            D(a)[a[1]] = a[2];
            return PyNone.Instance;
        });
        // Real CPython: a dict subclass overriding `__missing__(key)` gets it called instead of a
        // raw KeyError on a missing key (e.g. `collections.defaultdict`'s own real mechanism — and
        // real sqlalchemy's own `util/_collections.py` `PopulateDict`, a plain `dict` subclass using
        // it to lazily populate `Column.dialect_options["sqlite"]` on first access). Found via real
        // sqlalchemy's own `sql/base.py` `DialectKWArgs.dialect_options = util.PopulateDict(...)`.
        Add("__getitem__", (interp, a, _) =>
        {
            var d = D(a);
            if (d.TryGet(a[1], out var v))
                return v;
            if (a[0] is PyInstance inst && inst.Class.TryLookup("__missing__", out var missing))
                return interp.Call(new PyBoundMethod(inst, missing), new[] { a[1] });
            throw PyErr.KeyError(a[1]);
        });
        Add("__delitem__", (_, a, _) =>
        {
            if (!D(a).Remove(a[1]))
                throw PyErr.KeyError(a[1]);
            return PyNone.Instance;
        });
        Add("__len__", (_, a, _) => new BigInteger(D(a).Count));
        Add("__iter__", (_, a, _) => new PyIterator(D(a).Keys.ToList().GetEnumerator()));
        Add("__contains__", (_, a, _) => D(a).ContainsKey(a[1]));
        Add("__repr__", (interp, a, _) => PyOps.Repr(interp, D(a)));
        Add("__eq__", (interp, a, _) => a[1] switch
        {
            PyDict od => interp.RichEquals(D(a), od),
            PyInstance oi when oi.Mapping is not null => interp.RichEquals(D(a), oi.Mapping),
            _ => (object)PyNotImplemented.Instance,
        });
        // Real CPython: dict.fromkeys(iterable, value=None) is a classmethod — called unbound off
        // the `dict` type itself (`dict.fromkeys(items, ...)`, not `some_dict.fromkeys(...)`), so
        // the args here are (iterable, value), not (self, ...). Found via real pydantic v1's own
        // `ValueItems._coerce_items` (utils.py): `dict.fromkeys(items, ...)` turning a real
        // `.dict(exclude={"field"})` set argument into the internal dict shape it actually needs.
        // v1 scope: only the unbound `dict.fromkeys(...)` call shape (real code never calls it off
        // a dict instance — that form would need a different arg layout, out of scope here).
        Add("fromkeys", (interp, a, _) =>
        {
            object value = a.Length > 1 ? a[1] : PyNone.Instance;
            var result = new PyDict();
            foreach (var key in PyOps.Iterate(interp, a[0]))
                result[key] = value;
            return result;
        });
        return t;
    }

    /// <summary>bytes.fromhex/bytearray.fromhex: ASCII whitespace is allowed between byte pairs (never
    /// inside one); anything else that is not a hex digit is a ValueError naming the position, like
    /// CPython's "non-hexadecimal number found in fromhex() arg at position N".</summary>
    internal static byte[] FromHex(object[] a)
    {
        if (a.Length == 0 || a[^1] is not string text)
            throw PyErr.TypeError("fromhex() argument must be str");
        var result = new List<byte>(text.Length / 2);
        for (int i = 0; i < text.Length;)
        {
            if (text[i] == (char)32 || (text[i] >= (char)9 && text[i] <= (char)13)) { i++; continue; } // ASCII whitespace
            int hi = Uri.IsHexDigit(text[i]) ? Convert.ToInt32(text[i].ToString(), 16) : -1;
            if (hi < 0)
                throw PyErr.Raise(PyErr.ValueErrorClass, $"non-hexadecimal number found in fromhex() arg at position {i}");
            int j = i + 1;
            int lo = j < text.Length && Uri.IsHexDigit(text[j]) ? Convert.ToInt32(text[j].ToString(), 16) : -1;
            if (lo < 0)
                throw PyErr.Raise(PyErr.ValueErrorClass, $"non-hexadecimal number found in fromhex() arg at position {j}");
            result.Add((byte)(hi << 4 | lo));
            i += 2;
        }
        return result.ToArray();
    }

    // Accepts either a raw PyDict (the literal-dict-method-call shape) or a PyInstance whose class
    // derives from the "dict" pseudo-base (a real `class Foo(dict): ...` subclass instance — see
    // PyInstance.Mapping's own doc comment), so the exact same method bodies serve both shapes.
    private static PyDict D(object[] args) => args[0] switch
    {
        PyDict d => d,
        PyInstance inst => inst.EnsureMapping(),
        _ => (PyDict)args[0], // triggers the usual InvalidCastException -> TypeError wrapping
    };
}

public static class TupleMethods
{
    public static readonly Dictionary<string, PyBuiltinFunction> Table = new()
    {
        ["count"] = new PyBuiltinFunction("tuple.count", (interp, a, _) =>
            new BigInteger(((PyTuple)a[0]).Items.Count(x => interp.RichEquals(x, a[1])))),
        ["index"] = new PyBuiltinFunction("tuple.index", (interp, a, _) =>
        {
            var items = ((PyTuple)a[0]).Items;
            for (int i = 0; i < items.Length; i++)
                if (interp.RichEquals(items[i], a[1]))
                    return new BigInteger(i);
            throw PyErr.ValueError("tuple.index(x): x not in tuple");
        }),
    };
}

public static class SetMethods
{
    public static readonly Dictionary<string, PyBuiltinFunction> Table = Build();

    private static Dictionary<string, PyBuiltinFunction> Build()
    {
        var t = new Dictionary<string, PyBuiltinFunction>();
        void Add(string name, BuiltinFn fn) => t[name] = new PyBuiltinFunction($"set.{name}", fn);

        Add("add", (_, a, _) =>
        {
            S(a).Items.Add(a[1]);
            return PyNone.Instance;
        });
        Add("remove", (_, a, _) =>
        {
            if (!S(a).Items.Remove(a[1]))
                throw PyErr.KeyError(a[1]);
            return PyNone.Instance;
        });
        Add("discard", (_, a, _) =>
        {
            S(a).Items.Remove(a[1]);
            return PyNone.Instance;
        });
        Add("pop", (_, a, _) =>
        {
            var set = S(a).Items;
            if (set.Count == 0)
                throw PyErr.KeyError("pop from an empty set");
            var v = set.First();
            set.Remove(v);
            return v;
        });
        Add("clear", (_, a, _) =>
        {
            S(a).Items.Clear();
            return PyNone.Instance;
        });
        Add("union", (interp, a, _) =>
        {
            var result = new PySet(S(a).Items);
            for (int i = 1; i < a.Length; i++)
                result.Items.UnionWith(PyOps.Iterate(interp, a[i]));
            return result;
        });
        Add("intersection", (interp, a, _) =>
        {
            var result = new PySet(S(a).Items);
            for (int i = 1; i < a.Length; i++)
                result.Items.IntersectWith(PyOps.Iterate(interp, a[i]));
            return result;
        });
        Add("difference", (interp, a, _) =>
        {
            var result = new PySet(S(a).Items);
            for (int i = 1; i < a.Length; i++)
                result.Items.ExceptWith(PyOps.Iterate(interp, a[i]));
            return result;
        });
        Add("symmetric_difference", (interp, a, _) =>
        {
            var result = new PySet(S(a).Items);
            result.Items.SymmetricExceptWith(PyOps.Iterate(interp, a[1]));
            return result;
        });
        Add("update", (interp, a, _) =>
        {
            for (int i = 1; i < a.Length; i++)
                S(a).Items.UnionWith(PyOps.Iterate(interp, a[i]));
            return PyNone.Instance;
        });
        Add("intersection_update", (interp, a, _) =>
        {
            for (int i = 1; i < a.Length; i++)
                S(a).Items.IntersectWith(PyOps.Iterate(interp, a[i]));
            return PyNone.Instance;
        });
        Add("difference_update", (interp, a, _) =>
        {
            for (int i = 1; i < a.Length; i++)
                S(a).Items.ExceptWith(PyOps.Iterate(interp, a[i]));
            return PyNone.Instance;
        });
        Add("symmetric_difference_update", (interp, a, _) =>
        {
            S(a).Items.SymmetricExceptWith(PyOps.Iterate(interp, a[1]));
            return PyNone.Instance;
        });
        Add("issubset", (interp, a, _) => S(a).Items.IsSubsetOf(PyOps.Iterate(interp, a[1])));
        Add("issuperset", (interp, a, _) => S(a).Items.IsSupersetOf(PyOps.Iterate(interp, a[1])));
        Add("isdisjoint", (interp, a, _) => !S(a).Items.Overlaps(PyOps.Iterate(interp, a[1])));
        Add("copy", (_, a, _) => new PySet(S(a).Items));
        // The dunders below back a real `class Foo(set): ...` subclass instance (a PyInstance — see
        // PyInstance.SetItems' own doc comment) as well as unbound `set.<dunder>` calls, the same
        // reasoning as DictMethods'/ListMethods' own dunders. Found via real sqlalchemy's own
        // `orm/collections.py` `InstrumentedSet(set)`.
        Add("__init__", (interp, a, _) =>
        {
            var set = S(a);
            set.Items.Clear();
            if (a.Length > 1)
                set.Items.UnionWith(PyOps.Iterate(interp, a[1]));
            return PyNone.Instance;
        });
        Add("__new__", (_, a, _) => a.Length > 0 && a[0] is PyClass cls ? new PyInstance(cls) : (object)new PySet());
        Add("__len__", (_, a, _) => new BigInteger(S(a).Items.Count));
        Add("__iter__", (_, a, _) => new PyIterator(new List<object>(S(a).Items).GetEnumerator()));
        Add("__contains__", (_, a, _) => S(a).Items.Contains(a[1]));
        Add("__repr__", (interp, a, _) => PyOps.Repr(interp, S(a)));
        Add("__eq__", (interp, a, _) => a[1] switch
        {
            PySet os => interp.RichEquals(S(a), os),
            PyInstance oi when oi.SetItems is not null => interp.RichEquals(S(a), oi.SetItems),
            _ => (object)PyNotImplemented.Instance,
        });
        return t;
    }

    // Accepts either a raw PySet or a PyInstance whose class derives from the "set" pseudo-base —
    // see PyInstance.SetItems' own doc comment.
    private static PySet S(object[] args) => args[0] switch
    {
        PySet s => s,
        PyInstance inst => inst.EnsureSetItems(),
        _ => (PySet)args[0],
    };
}

/// <summary>frozenset's own (immutable-only) method surface — deliberately separate from
/// SetMethods rather than sharing its Table, since a real frozenset has no `add`/`remove`/`discard`/
/// `pop`/`clear`/`update` at all. Found via real sqlalchemy's own `orm/util.py` calling
/// `.difference()` on a real frozenset, reachable from `import sqlalchemy.orm`.</summary>
public static class FrozenSetMethods
{
    public static readonly Dictionary<string, PyBuiltinFunction> Table = Build();

    private static Dictionary<string, PyBuiltinFunction> Build()
    {
        var t = new Dictionary<string, PyBuiltinFunction>();
        void Add(string name, BuiltinFn fn) => t[name] = new PyBuiltinFunction($"frozenset.{name}", fn);

        Add("union", (interp, a, _) =>
        {
            var result = new PyFrozenSet(F(a));
            for (int i = 1; i < a.Length; i++)
                result.Items.UnionWith(PyOps.Iterate(interp, a[i]));
            return result;
        });
        Add("intersection", (interp, a, _) =>
        {
            var result = new PyFrozenSet(F(a));
            for (int i = 1; i < a.Length; i++)
                result.Items.IntersectWith(PyOps.Iterate(interp, a[i]));
            return result;
        });
        Add("difference", (interp, a, _) =>
        {
            var result = new PyFrozenSet(F(a));
            for (int i = 1; i < a.Length; i++)
                result.Items.ExceptWith(PyOps.Iterate(interp, a[i]));
            return result;
        });
        Add("symmetric_difference", (interp, a, _) =>
        {
            var result = new PyFrozenSet(F(a));
            result.Items.SymmetricExceptWith(PyOps.Iterate(interp, a[1]));
            return result;
        });
        Add("issubset", (interp, a, _) => F(a).IsSubsetOf(PyOps.Iterate(interp, a[1])));
        Add("issuperset", (interp, a, _) => F(a).IsSupersetOf(PyOps.Iterate(interp, a[1])));
        Add("isdisjoint", (interp, a, _) => !F(a).Overlaps(PyOps.Iterate(interp, a[1])));
        Add("copy", (_, a, _) => new PyFrozenSet(F(a)));
        return t;
    }

    private static HashSet<object> F(object[] args) => ((PyFrozenSet)args[0]).Items;
}

public static class BytesMethods
{
    public static readonly Dictionary<string, PyBuiltinFunction> Table = Build();

    private static Dictionary<string, PyBuiltinFunction> Build()
    {
        var t = new Dictionary<string, PyBuiltinFunction>();
        void Add(string name, BuiltinFn fn) => t[name] = new PyBuiltinFunction($"bytes.{name}", fn);

        Add("decode", (_, a, kw) =>
        {
            string encoding = a.Length > 1 ? TypeMethods.StrArg(a[1], "encoding")
                : kw is not null && kw.TryGetValue("encoding", out var e) ? TypeMethods.StrArg(e, "encoding")
                : "utf-8";
            if (StrModules.IsIdna(encoding))
                return StrModules.DecodeIdna(B(a).Data);
            return StrModules.GetEncoding(encoding).GetString(B(a).Data);
        });
        Add("hex", (_, a, _) => Convert.ToHexString(B(a).Data).ToLowerInvariant());
        // Real CPython: bytes.fromhex(string) is a classmethod — `bytes.fromhex("00ff")`; the unbound
        // call shape (like dict.fromkeys above), and also tolerated off an instance
        // (`b"".fromhex("00ff")`, where args[0] is the instance and the string comes last).
        Add("fromhex", (_, a, _) => new PyBytes(DictMethods.FromHex(a)));
        Add("find", (_, a, _) =>
        {
            var data = B(a).Data;
            var sub = ((PyBytes)a[1]).Data;
            return new BigInteger(data.AsSpan().IndexOf(sub));
        });
        Add("startswith", (_, a, _) =>
        {
            var data = B(a).Data;
            var sub = ((PyBytes)a[1]).Data;
            return data.Length >= sub.Length && data.AsSpan(0, sub.Length).SequenceEqual(sub);
        });
        Add("endswith", (_, a, _) =>
        {
            var data = B(a).Data;
            var sub = ((PyBytes)a[1]).Data;
            return data.Length >= sub.Length && data.AsSpan(data.Length - sub.Length).SequenceEqual(sub);
        });
        Add("split", (_, a, _) =>
        {
            var data = B(a).Data;
            // Real CPython bytes.split() / bytes.split(None): no separator means "split on runs
            // of ASCII whitespace, discarding empty pieces" — a distinct mode from splitting on a
            // literal single-byte/multi-byte separator. Found via real pika's own `credentials.py`
            // (`as_bytes(start.mechanisms).split()`, splitting the real space-separated SASL
            // mechanism list straight off the wire).
            if (a.Length < 2 || a[1] is PyNone)
            {
                var pieces = new List<object>();
                int i = 0;
                while (i < data.Length)
                {
                    while (i < data.Length && IsWs(data[i]))
                        i++;
                    int start = i;
                    while (i < data.Length && !IsWs(data[i]))
                        i++;
                    if (i > start)
                        pieces.Add(new PyBytes(data[start..i]));
                }
                return new PyList(pieces);
            }
            var sep = ((PyBytes)a[1]).Data;
            if (sep.Length == 0)
                throw PyErr.ValueError("empty separator");
            var result = new List<object>();
            int pos = 0;
            while (true)
            {
                int idx = data.AsSpan(pos).IndexOf(sep);
                if (idx < 0)
                    break;
                result.Add(new PyBytes(data[pos..(pos + idx)]));
                pos += idx + sep.Length;
            }
            result.Add(new PyBytes(data[pos..]));
            return new PyList(result);
        });
        // Real CPython bytes.partition/rpartition — missing entirely (only str had it). Found via
        // a real HTTP/1.1 request-line split (`b"GET / HTTP/1.1".partition(b" ")`-style parsing) in
        // a hand-rolled ASGI server sample exercising real socket recv'd bytes. See FASTAPI_PLAN.md
        // Phase 3.2.
        Add("partition", (_, a, _) =>
        {
            var data = B(a).Data;
            var sep = ((PyBytes)a[1]).Data;
            int i = data.AsSpan().IndexOf(sep);
            return i < 0
                ? new PyTuple(new object[] { new PyBytes(data), new PyBytes(Array.Empty<byte>()), new PyBytes(Array.Empty<byte>()) })
                : new PyTuple(new object[] { new PyBytes(data[..i]), new PyBytes(sep), new PyBytes(data[(i + sep.Length)..]) });
        });
        Add("rpartition", (_, a, _) =>
        {
            var data = B(a).Data;
            var sep = ((PyBytes)a[1]).Data;
            int i = data.AsSpan().LastIndexOf(sep);
            return i < 0
                ? new PyTuple(new object[] { new PyBytes(Array.Empty<byte>()), new PyBytes(Array.Empty<byte>()), new PyBytes(data) })
                : new PyTuple(new object[] { new PyBytes(data[..i]), new PyBytes(sep), new PyBytes(data[(i + sep.Length)..]) });
        });
        Add("join", (interp, a, _) =>
        {
            var sep = B(a).Data;
            var parts = PyOps.Iterate(interp, a[1])
                .Select(x => x switch
                {
                    PyBytes bb => bb.Data,
                    PyByteArray bb => bb.Data.ToArray(),
                    _ => throw PyErr.TypeError($"sequence item: expected bytes, {PyOps.TypeName(x)} found"),
                })
                .ToList();
            var result = new List<byte>();
            for (int i = 0; i < parts.Count; i++)
            {
                if (i > 0)
                    result.AddRange(sep);
                result.AddRange(parts[i]);
            }
            return new PyBytes(result.ToArray());
        });
        Add("replace", (_, a, _) =>
        {
            var data = B(a).Data;
            var oldB = ((PyBytes)a[1]).Data;
            var newB = ((PyBytes)a[2]).Data;
            if (oldB.Length == 0)
                return new PyBytes(data);
            var result = new List<byte>();
            int pos = 0;
            while (true)
            {
                int idx = data.AsSpan(pos).IndexOf(oldB);
                if (idx < 0)
                    break;
                result.AddRange(data[pos..(pos + idx)]);
                result.AddRange(newB);
                pos += idx + oldB.Length;
            }
            result.AddRange(data[pos..]);
            return new PyBytes(result.ToArray());
        });
        // strip/lstrip/rstrip([chars]): ASCII whitespace unless the bytes to drop are given
        static PyBytes Strip(object[] a, bool left, bool right)
        {
            var data = B(a).Data;
            var chars = a.Length > 1 ? a[1] switch
            {
                PyBytes b => b.Data,
                PyByteArray b => b.Data.ToArray(),
                PyNone => null,
                _ => throw PyErr.TypeError($"a bytes-like object is required, not '{PyOps.TypeName(a[1])}'"),
            } : null;
            bool Drop(byte c) => chars is null ? IsWs(c) : Array.IndexOf(chars, c) >= 0;
            int start = 0, end = data.Length;
            while (left && start < end && Drop(data[start])) start++;
            while (right && end > start && Drop(data[end - 1])) end--;
            return new PyBytes(data[start..end]);
        }
        Add("strip", (_, a, _) => Strip(a, true, true));
        Add("lstrip", (_, a, _) => Strip(a, true, false));
        Add("rstrip", (_, a, _) => Strip(a, false, true));
        Add("upper", (_, a, _) => new PyBytes(B(a).Data.Select(x => x is >= (byte)'a' and <= (byte)'z' ? (byte)(x - 32) : x).ToArray()));
        Add("lower", (_, a, _) => new PyBytes(B(a).Data.Select(x => x is >= (byte)'A' and <= (byte)'Z' ? (byte)(x + 32) : x).ToArray()));
        // Real bytes.count(sub[, start[, end]]) — non-overlapping occurrences. Found via real
        // rfc3986's own normalizers.py (`uri_bytes.count(b"%")`), an httpx transitive dependency.
        Add("count", (_, a, _) =>
        {
            var data = B(a).Data;
            var sub = ((PyBytes)a[1]).Data;
            int start = a.Length > 2 ? (int)PyOps.AsBigInt(a[2], "start") : 0;
            int end = a.Length > 3 ? (int)PyOps.AsBigInt(a[3], "end") : data.Length;
            start = Math.Clamp(start < 0 ? start + data.Length : start, 0, data.Length);
            end = Math.Clamp(end < 0 ? end + data.Length : end, 0, data.Length);
            if (sub.Length == 0)
                return new BigInteger(start <= end ? end - start + 1 : 0);
            int count = 0, pos = start;
            while (pos <= end - sub.Length)
            {
                int idx = data.AsSpan(pos, end - pos).IndexOf(sub);
                if (idx < 0)
                    break;
                count++;
                pos += idx + sub.Length;
            }
            return new BigInteger(count);
        });
        return t;
    }

    private static bool IsWs(byte b) => b is 32 or 9 or 10 or 13 or 11 or 12;
    private static PyBytes B(object[] args) => (PyBytes)args[0];
}

public static class ByteArrayMethods
{
    public static readonly Dictionary<string, PyBuiltinFunction> Table = Build();

    private static Dictionary<string, PyBuiltinFunction> Build()
    {
        var t = new Dictionary<string, PyBuiltinFunction>();
        void Add(string name, BuiltinFn fn) => t[name] = new PyBuiltinFunction($"bytearray.{name}", fn);

        Add("append", (_, a, _) =>
        {
            BA(a).Data.Add((byte)PyOps.AsBigInt(a[1], "byte"));
            return PyNone.Instance;
        });
        Add("extend", (interp, a, _) =>
        {
            var data = BA(a).Data;
            switch (a[1])
            {
                case PyBytes b:
                    data.AddRange(b.Data);
                    break;
                case PyByteArray b:
                    data.AddRange(b.Data);
                    break;
                default:
                    foreach (var x in PyOps.Iterate(interp, a[1]))
                        data.Add((byte)PyOps.AsBigInt(x, "byte"));
                    break;
            }
            return PyNone.Instance;
        });
        Add("decode", (_, a, _) =>
        {
            string encoding = a.Length > 1 ? TypeMethods.StrArg(a[1], "encoding") : "utf-8";
            if (StrModules.IsIdna(encoding))
                return StrModules.DecodeIdna(BA(a).Data.ToArray());
            return StrModules.GetEncoding(encoding).GetString(BA(a).Data.ToArray());
        });
        Add("clear", (_, a, _) =>
        {
            BA(a).Data.Clear();
            return PyNone.Instance;
        });
        Add("hex", (_, a, _) => Convert.ToHexString(BA(a).Data.ToArray()).ToLowerInvariant());
        Add("fromhex", (_, a, _) => new PyByteArray(DictMethods.FromHex(a)));
        return t;
    }

    private static PyByteArray BA(object[] args) => (PyByteArray)args[0];
}

/// <summary>type.__new__: the dynamic-class-creation path (`type.__new__(metaclass, name, bases,
/// namespace)`), used by metaprogramming-heavy library code (e.g. pydantic/typing_extensions'
/// TypedDict machinery) instead of the plain `type(name, bases, namespace)` 3-arg call. A real
/// metaclass argument is remembered, so that classes derived from the result run it in their turn
/// (`class E(TypedDict, total=False)` with typing_extensions' `_TypedDictMeta`).</summary>
public static class TypeConstructorMethods
{
    public static readonly Dictionary<string, PyBuiltinFunction> Table = new()
    {
        ["__new__"] = new PyBuiltinFunction("type.__new__", (_, a, _) =>
        {
            var cls = BuildClass((string)a[1], a[2], a.Length > 3 ? a[3] : PyNone.Instance);
            var type = Interp.GetPseudoBaseClass("type");
            if (a[0] is PyClass meta && meta != type && meta.IsSubclassOf(type))
                cls.Metaclass = meta;
            return cls;
        }),
    };

    public static PyClass BuildClass(string name, object basesObj, object namespaceObj)
    {
        var bases = new List<PyClass>();
        if (basesObj is PyTuple bt)
            foreach (var b in bt.Items)
                if (b is PyClass c)
                    bases.Add(c);
                else if (b is PyBuiltinFunction builtin) // `(dict,)`, `(Generic, dict)`
                    bases.Add(Interp.GetPseudoBaseClass(builtin.Name));
        var cls = new PyClass(name, bases);
        if (namespaceObj is PyDict ns)
            foreach (var e in ns.Entries)
                cls.Dict[e.Key] = e.Value;
        return cls;
    }
}

/// <summary>itertools.chain.from_iterable: the alternate constructor real CPython's chain exposes
/// as a classmethod, dispatched the same unbound-method way as type.__new__/dict.get. Found via
/// pydantic's real `chain.from_iterable(...)` usage (class_validators.check_for_unused). See
/// FASTAPI_PLAN.md Phase 1.9.</summary>
public static class ChainMethods
{
    public static readonly Dictionary<string, PyBuiltinFunction> Table = new()
    {
        ["from_iterable"] = new PyBuiltinFunction("chain.from_iterable", (interp, a, _) =>
            new PyIterator(PyOps.Iterate(interp, a[0]).SelectMany(x => PyOps.Iterate(interp, x)).GetEnumerator())),
    };
}

public static class GeneratorMethods
{
    public static readonly Dictionary<string, PyBuiltinFunction> Table = new()
    {
        ["__next__"] = new PyBuiltinFunction("generator.__next__", (interp, a, _) =>
        {
            var gen = (PyGenerator)a[0];
            if (gen.MoveNext(interp, out var v))
                return v;
            throw PyErr.StopIteration(gen.ReturnValue);
        }),
        ["__iter__"] = new PyBuiltinFunction("generator.__iter__", (_, a, _) => a[0]),
        ["send"] = new PyBuiltinFunction("generator.send", (interp, a, _) =>
        {
            var gen = (PyGenerator)a[0];
            var sendValue = a.Length > 1 ? a[1] : PyNone.Instance;
            if (gen.Send(interp, sendValue, out var v))
                return v;
            throw PyErr.StopIteration(gen.ReturnValue);
        }),
        ["close"] = new PyBuiltinFunction("generator.close", (_, _, _) => PyNone.Instance),
    };
}

public static class IteratorMethods
{
    public static readonly Dictionary<string, PyBuiltinFunction> Table = new()
    {
        ["__iter__"] = new PyBuiltinFunction("iterator.__iter__", (_, a, _) => a[0]),
        ["__next__"] = new PyBuiltinFunction("iterator.__next__", (interp, a, _) =>
        {
            if (PyOps.IterNext(interp, a[0], out var v))
                return v;
            throw PyErr.StopIteration();
        }),
    };
}

public static class RangeMethods
{
    public static readonly Dictionary<string, PyBuiltinFunction> Table = Build();

    private static Dictionary<string, PyBuiltinFunction> Build()
    {
        var t = new Dictionary<string, PyBuiltinFunction>();
        void Add(string name, BuiltinFn fn) => t[name] = new PyBuiltinFunction($"range.{name}", fn);
        Add("count", (interp, a, _) =>
        {
            var r = (PyRange)a[0];
            return new BigInteger(r.Enumerate().Count(x => interp.RichEquals(x, a[1])));
        });
        Add("index", (interp, a, _) =>
        {
            var r = (PyRange)a[0];
            BigInteger i = 0;
            foreach (var x in r.Enumerate())
            {
                if (interp.RichEquals(x, a[1]))
                    return i;
                i++;
            }
            throw PyErr.ValueError($"{PyOps.Repr(interp, a[1])} is not in range");
        });
        return t;
    }
}

/// <summary>Real `class Foo(int): ...` subclassing — instances behave as real ints (arithmetic,
/// comparisons, hashing/equality with plain ints), via the same `PyInstance.Dict["value"]`
/// convention already used by the existing `int.__new__(cls, value)` special case (real httpx's own
/// IntEnum-with-tuple-value pattern) and by IntEnum members — `PyOps.AsBigInt` already reads either
/// shape uniformly. Real CPython: arithmetic on an int subclass returns a plain `int` (not another
/// instance of the subclass) unless the subclass overrides the operator itself — matches here since
/// every op below returns the raw computed value. Found via real sqlalchemy's own
/// `util/langhelpers.py` `class symbol(int): ...` (`util.symbol`, real int-valued sentinels
/// combined with `&`/`|`, e.g. inside `FastIntFlag`'s own machinery).</summary>
public static class IntMethods
{
    public static readonly Dictionary<string, PyBuiltinFunction> Table = Build();

    private static Dictionary<string, PyBuiltinFunction> Build()
    {
        var t = new Dictionary<string, PyBuiltinFunction>();
        void Add(string name, BuiltinFn fn) => t[name] = new PyBuiltinFunction($"int.{name}", fn);

        Add("__new__", (_, a, kwargs) =>
        {
            object raw = a.Length > 1 ? a[1]
                : kwargs is not null && kwargs.TryGetValue("value", out var v) ? v
                : BigInteger.Zero;
            BigInteger val = raw switch
            {
                BigInteger bi => bi,
                bool b => b ? BigInteger.One : BigInteger.Zero,
                double d => new BigInteger(Math.Truncate(d)),
                string s => BigInteger.Parse(s.Trim(), CultureInfo.InvariantCulture),
                _ => PyOps.AsBigInt(raw, "value"),
            };
            if (a.Length > 0 && a[0] is PyClass cls)
            {
                var inst = new PyInstance(cls);
                inst.Dict["value"] = val;
                inst.Dict["_value_"] = val;
                return inst;
            }
            return val;
        });
        Add("__init__", (_, _, _) => PyNone.Instance);
        Add("__int__", (_, a, _) => V(a));
        Add("__index__", (_, a, _) => V(a));
        Add("__bool__", (_, a, _) => !V(a).IsZero);
        Add("__str__", (_, a, _) => V(a).ToString(CultureInfo.InvariantCulture));
        Add("__repr__", (_, a, _) => V(a).ToString(CultureInfo.InvariantCulture));
        Add("__hash__", (_, a, _) => new BigInteger(PyOps.PyHash(V(a))));
        Add("__neg__", (_, a, _) => -V(a));
        Add("__pos__", (_, a, _) => V(a));
        Add("__abs__", (_, a, _) => BigInteger.Abs(V(a)));
        Add("__invert__", (_, a, _) => -V(a) - BigInteger.One);

        foreach (var op in new[] { "add", "sub", "mul", "mod", "and", "or", "xor", "lshift", "rshift", "floordiv" })
        {
            string binOp = op switch
            {
                "add" => "+", "sub" => "-", "mul" => "*", "mod" => "%",
                "and" => "&", "or" => "|", "xor" => "^",
                "lshift" => "<<", "rshift" => ">>", "floordiv" => "//",
                _ => throw new InvalidOperationException(),
            };
            Add($"__{op}__", (interp, a, _) =>
                TryOtherValue(a[1], out var other) ? interp.BinaryOp(binOp, V(a), other) : (object)PyNotImplemented.Instance);
            Add($"__r{op}__", (interp, a, _) =>
                TryOtherValue(a[1], out var other) ? interp.BinaryOp(binOp, other, V(a)) : (object)PyNotImplemented.Instance);
        }
        Add("__eq__", (_, a, _) => TryOtherValue(a[1], out var other) ? V(a) == other : (object)PyNotImplemented.Instance);
        foreach (var (dunder, mode) in new[] { ("__lt__", -1), ("__le__", 0), ("__gt__", 1), ("__ge__", 2) })
        {
            int m = mode;
            Add(dunder, (_, a, _) =>
            {
                if (!TryOtherValue(a[1], out var other))
                    return PyNotImplemented.Instance;
                int c = V(a).CompareTo(other);
                return m switch { -1 => c < 0, 0 => c <= 0, 1 => c > 0, _ => c >= 0 };
            });
        }
        return t;
    }

    private static BigInteger V(object[] args) => PyOps.AsBigInt(args[0], "int value");

    private static bool TryOtherValue(object o, out BigInteger value)
    {
        switch (o)
        {
            case BigInteger bi: value = bi; return true;
            case bool b: value = b ? BigInteger.One : BigInteger.Zero; return true;
            case PyInstance inst when inst.Dict.TryGet("value", out var v) && v is BigInteger bv: value = bv; return true;
            default: value = default; return false;
        }
    }
}
