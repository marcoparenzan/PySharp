// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

using System.Globalization;
using System.Numerics;
using PySharpLib.Interpretation;
using PySharpLib.Modules;
using PySharpLib.Runtime;

namespace PySharpLib.Builtins;

/// <summary>Builds the builtins module: functions, types and exception classes.</summary>
public static class BuiltinsFactory
{
    /// <summary>memoryview: a real (if simplified) view over bytes/bytearray — a bytearray-backed
    /// view shares the SAME underlying storage (mutations through either side are visible on the
    /// other, matching real CPython), a bytes-backed view is read-only. Implemented as a PyClass
    /// (like StringIO/BytesIO) rather than a new native runtime type: get isinstance/GetItem/`|`
    /// union-operand support for free from the existing generic PyInstance/PyClass machinery,
    /// instead of needing new native-type plumbing throughout the interpreter. Found via
    /// starlette's real `Content = str | bytes | memoryview` module-level type alias
    /// (responses.py — evaluated eagerly despite `from __future__ import annotations`, since it's a
    /// plain assignment, not a deferred annotation), reachable from `import starlette`. See
    /// FASTAPI_PLAN.md Phase 3.</summary>
    private static readonly PyClass MemoryViewClass = BuildMemoryViewClass();

    private static PyClass BuildMemoryViewClass()
    {
        var cls = new PyClass("memoryview", new List<PyClass>());
        void Add(string name, BuiltinFn fn) => cls.Dict[name] = new PyBuiltinFunction($"memoryview.{name}", fn);
        const string dataKey = "__data__";
        const string roKey = "__readonly__";

        List<byte> Data(object self) => (List<byte>)((PyInstance)self).Dict[dataKey];

        Add("__init__", (_, a, _) =>
        {
            var inst = (PyInstance)a[0];
            switch (a[1])
            {
                case PyByteArray ba:
                    inst.Dict[dataKey] = ba.Data; // shared reference: real view semantics
                    inst.Dict[roKey] = false;
                    break;
                case PyBytes b:
                    inst.Dict[dataKey] = new List<byte>(b.Data);
                    inst.Dict[roKey] = true;
                    break;
                default:
                    throw PyErr.TypeError("memoryview: a bytes-like object is required");
            }
            return PyNone.Instance;
        });
        Add("__len__", (_, a, _) => new BigInteger(Data(a[0]).Count));
        Add("__getitem__", (_, a, _) =>
        {
            var data = Data(a[0]);
            if (a[1] is PySlice slice)
            {
                var (start, _, step, count) = slice.Indices(data.Count);
                var items = new byte[count];
                for (int k = 0, idx = start; k < count; k++, idx += step)
                    items[k] = data[idx];
                return new PyBytes(items);
            }
            int i = PyOps.SeqIndex(a[1], data.Count, "memoryview");
            return new BigInteger(data[i]);
        });
        Add("__setitem__", (_, a, _) =>
        {
            var inst = (PyInstance)a[0];
            if (inst.Dict[roKey] is true)
                throw PyErr.TypeError("cannot modify read-only memory");
            Data(inst)[PyOps.SeqIndex(a[1], Data(inst).Count, "memoryview")] = (byte)PyOps.AsBigInt(a[2], "value");
            return PyNone.Instance;
        });
        Add("__eq__", (_, a, _) =>
        {
            var self = Data(a[0]);
            var other = a[1] switch
            {
                PyBytes b => b.Data,
                PyByteArray b => (IReadOnlyList<byte>)b.Data,
                PyInstance i when i.Class == cls => Data(i),
                _ => null,
            };
            return other is not null && self.SequenceEqual(other);
        });
        Add("__iter__", (_, a, _) => new PyIterator(Data(a[0]).Select(b => (object)new BigInteger(b)).GetEnumerator()));
        Add("tobytes", (_, a, _) => new PyBytes(Data(a[0]).ToArray()));
        Add("tolist", (_, a, _) => new PyList(Data(a[0]).Select(b => (object)new BigInteger(b))));
        Add("release", (_, _, _) => PyNone.Instance);
        Add("__repr__", (_, a, _) => $"<memory at 0x{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(a[0]):x8}>");
        cls.Dict["nbytes"] = new PyProperty { Getter = new PyBuiltinFunction("memoryview.nbytes", (_, a, _) => new BigInteger(Data(a[0]).Count)) };
        cls.Dict["readonly"] = new PyProperty { Getter = new PyBuiltinFunction("memoryview.readonly", (_, a, _) => ((PyInstance)a[0]).Dict[roKey]) };
        cls.Dict["obj"] = new PyProperty { Getter = new PyBuiltinFunction("memoryview.obj", (_, a, _) => new PyBytes(Data(a[0]).ToArray())) };

        return cls;
    }

    public static PyModule Create()
    {
        var module = new PyModule("builtins");
        var d = module.Dict;

        foreach (var cls in PyErr.AllClasses())
            d[cls.Name] = cls;
        // Real CPython: IOError/EnvironmentError are historic (Python 2-era) aliases for OSError,
        // still real names in builtins today. Found via urllib3's own `contrib/emscripten/fetch.py`
        // (`except (IOError, OSError):`), reachable from `import requests`.
        d["IOError"] = PyErr.OSErrorClass;
        d["EnvironmentError"] = PyErr.OSErrorClass;

        d["None"] = PyNone.Instance;
        d["True"] = true;
        d["False"] = false;
        d["NotImplemented"] = PyNotImplemented.Instance;
        d["Ellipsis"] = PyEllipsis.Instance;
        var objectClass = new PyClass("object", new List<PyClass>());
        objectClass.Dict["__setattr__"] = new PyBuiltinFunction("object.__setattr__", (_, a, _) =>
        {
            // Real CPython: `obj.__dict__ = newdict` replaces the instance's whole namespace —
            // pydantic's real `object_setattr(self, '__dict__', values)` idiom relies on exactly
            // this (BaseModel.__init__ sets every validated field at once, not one at a time).
            var inst = (PyInstance)a[0];
            string name = (string)a[1];
            if (name == "__dict__")
            {
                inst.Dict.Clear();
                if (a[2] is PyDict newDict)
                    foreach (var e in newDict.Entries)
                        inst.Dict[e.Key] = e.Value;
                return PyNone.Instance;
            }
            // Real `__slots__` attribute (declared alongside '__dict__' itself, as pydantic's
            // BaseModel does for `__fields_set__`): dedicated storage, kept out of the instance's
            // regular attribute dict. See PyClass.HasSlot.
            if (inst.Class.HasSlot(name))
            {
                inst.EnsureSlots()[name] = a[2];
                return PyNone.Instance;
            }
            inst.Dict[name] = a[2];
            return PyNone.Instance;
        });
        objectClass.Dict["__delattr__"] = new PyBuiltinFunction("object.__delattr__", (_, a, _) =>
        {
            var inst = (PyInstance)a[0];
            string name = (string)a[1];
            if (inst.Slots is null || !inst.Slots.Remove(name))
                inst.Dict.Remove(name);
            return PyNone.Instance;
        });
        objectClass.Dict["__init__"] = new PyBuiltinFunction("object.__init__", (_, _, _) => PyNone.Instance);
        // Real CPython default dunders — previously only reachable via hardcoded fallback branches
        // in PyOps.Repr/Str/RichEquals when TryCallMethod found nothing (same output, so this is a
        // transparent refactor for normal repr()/str()/== use), but that meant direct/unbound access
        // (`object.__eq__`, `SomeClass.__eq__` when SomeClass never overrides it, `super().__repr__()`)
        // raised AttributeError instead of finding a real method. Found via starlette's real
        // `cls.__eq__ is object.__eq__`-style idiom (a common way real Python libraries — dataclass-
        // like code, ORMs — detect whether a class defines custom equality), reachable from `import
        // starlette`. __hash__ is added for the same direct-access parity but note real CPython's own
        // `hash()` doesn't consult it here either (PyOps.PyHash has its own separate, pre-existing,
        // standing gap: no user-defined `__hash__` override is dispatched at all yet).
        objectClass.Dict["__eq__"] = new PyBuiltinFunction("object.__eq__", (_, a, _) =>
            ReferenceEquals(a[0], a[1]) ? true : (object)PyNotImplemented.Instance);
        objectClass.Dict["__ne__"] = new PyBuiltinFunction("object.__ne__", (interp, a, _) =>
        {
            var eq = interp.CallMethod(a[0], "__eq__", new[] { a[1] });
            return eq is PyNotImplemented ? eq : !PyOps.Truthy(interp, eq);
        });
        objectClass.Dict["__hash__"] = new PyBuiltinFunction("object.__hash__", (_, a, _) =>
            new BigInteger(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(a[0])));
        objectClass.Dict["__repr__"] = new PyBuiltinFunction("object.__repr__", (_, a, _) =>
            $"<{((PyInstance)a[0]).Class.Name} object at 0x{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(a[0]):x8}>");
        objectClass.Dict["__str__"] = new PyBuiltinFunction("object.__str__", (interp, a, _) =>
            interp.CallMethod(a[0], "__repr__", Array.Empty<object>()));
        d["object"] = objectClass;

        void Add(string name, BuiltinFn fn) => d[name] = new PyBuiltinFunction(name, fn);

        // ---------------------------------------------------------------- I/O

        Add("print", (interp, args, kwargs) =>
        {
            string sep = " ", end = "\n";
            object? file = null;
            if (kwargs is not null)
            {
                if (kwargs.TryGetValue("sep", out var s) && s is not PyNone)
                    sep = s as string ?? throw PyErr.TypeError("sep must be a string");
                if (kwargs.TryGetValue("end", out var e) && e is not PyNone)
                    end = e as string ?? throw PyErr.TypeError("end must be a string");
                if (kwargs.TryGetValue("file", out var f) && f is not PyNone)
                    file = f;
            }
            string text = string.Join(sep, args.Select(a => PyOps.Str(interp, a))) + end;
            if (file is not null)
                interp.CallMethod(file, "write", new object[] { text });
            else
                interp.Out.Write(text);
            return PyNone.Instance;
        });

        Add("input", (interp, args, _) =>
        {
            if (args.Length > 0)
                interp.Out.Write(PyOps.Str(interp, args[0]));
            return Console.ReadLine() ?? "";
        });

        // ---------------------------------------------------------------- conversions/types

        Add("int", (interp, args, kwargs) =>
        {
            if (args.Length == 0)
                return BigInteger.Zero;
            object baseArg = kwargs is not null && kwargs.TryGetValue("base", out var b) ? b
                : args.Length > 1 ? args[1] : PyNone.Instance;
            if (baseArg is not PyNone)
            {
                int numBase = (int)PyOps.AsBigInt(baseArg, "base");
                string text = args[0] switch
                {
                    string s => s,
                    PyBytes by => System.Text.Encoding.ASCII.GetString(by.Data),
                    _ => throw PyErr.TypeError("int() can't convert non-string with explicit base"),
                };
                return ParseIntWithBase(text.Trim(), numBase);
            }
            return args[0] switch
            {
                BigInteger i => i,
                bool bo => bo ? BigInteger.One : BigInteger.Zero,
                double db => new BigInteger(Math.Truncate(db)),
                string s => ParseIntLiteral(s.Trim()),
                PyBytes by => ParseIntLiteral(System.Text.Encoding.ASCII.GetString(by.Data).Trim()),
                PyInstance inst when interp.TryCallMethod(inst, "__int__", Array.Empty<object>(), out var r) => r,
                _ => throw PyErr.TypeError(
                    $"int() argument must be a string or a number, not '{PyOps.TypeName(args[0])}'"),
            };
        });

        Add("float", (interp, args, _) =>
        {
            if (args.Length == 0)
                return 0.0;
            return args[0] switch
            {
                double db => db,
                BigInteger i => (double)i,
                bool bo => bo ? 1.0 : 0.0,
                string s => ParseFloat(s.Trim()),
                PyInstance inst when interp.TryCallMethod(inst, "__float__", Array.Empty<object>(), out var r) => r,
                _ => throw PyErr.TypeError($"float() argument must be a string or a number"),
            };
        });

        d["complex"] = ComplexType.ComplexClass;

        Add("bool", (interp, args, _) => args.Length > 0 && PyOps.Truthy(interp, args[0]));
        // Real CPython: str(object='') is the repr-ish single-arg form, but str(bytes_or_buffer,
        // encoding, errors='strict') is a genuinely different overload — decodes like
        // bytes.decode(encoding, errors) rather than stringifying the bytes object itself. Found
        // live via real requests' own `models.py` (`Response.text`: `str(self.content, encoding or
        // "utf-8", errors="replace")`), reachable from `import requests`.
        Add("str", (interp, args, kwargs) =>
        {
            if (args.Length == 0)
                return "";
            if (args.Length >= 2 || (kwargs is not null && kwargs.ContainsKey("encoding")))
            {
                byte[] data = args[0] switch
                {
                    PyBytes b => b.Data,
                    PyByteArray ba => ba.Data.ToArray(),
                    _ => throw PyErr.TypeError("decoding to str: need a bytes-like object"),
                };
                return interp.CallMethod(new PyBytes(data), "decode", args.Skip(1).ToArray(), kwargs);
            }
            return PyOps.Str(interp, args[0]);
        });
        Add("repr", (interp, args, _) => PyOps.Repr(interp, args[0]));

        Add("bytes", (interp, args, _) =>
        {
            if (args.Length == 0)
                return PyBytes.Empty;
            return args[0] switch
            {
                PyBytes b => b,
                PyByteArray b => new PyBytes(b.Data.ToArray()),
                BigInteger n => new PyBytes(new byte[(int)n]),
                string s when args.Length > 1 =>
                    new PyBytes(StrModules.GetEncoding((string)args[1]).GetBytes(s)),
                string => throw PyErr.TypeError("string argument without an encoding"),
                _ => new PyBytes(PyOps.Iterate(interp, args[0])
                    .Select(x => (byte)PyOps.AsBigInt(x, "bytes item")).ToArray()),
            };
        });

        Add("bytearray", (interp, args, _) =>
        {
            if (args.Length == 0)
                return new PyByteArray();
            return args[0] switch
            {
                PyBytes b => new PyByteArray(b.Data),
                PyByteArray b => new PyByteArray(b.Data),
                BigInteger n => new PyByteArray(new byte[(int)n]),
                string s when args.Length > 1 =>
                    new PyByteArray(StrModules.GetEncoding((string)args[1]).GetBytes(s)),
                _ => new PyByteArray(PyOps.Iterate(interp, args[0])
                    .Select(x => (byte)PyOps.AsBigInt(x, "bytes item"))),
            };
        });

        d["memoryview"] = MemoryViewClass;

        Add("list", (interp, args, _) =>
            args.Length == 0 ? new PyList() : new PyList(PyOps.Iterate(interp, args[0])));
        Add("tuple", (interp, args, _) =>
            args.Length == 0 ? PyTuple.Empty : new PyTuple(PyOps.Iterate(interp, args[0]).ToArray()));
        Add("set", (interp, args, _) =>
            args.Length == 0 ? new PySet() : new PySet(PyOps.Iterate(interp, args[0])));
        Add("frozenset", (interp, args, _) =>
            args.Length == 0 ? new PyFrozenSet(Array.Empty<object>()) : new PyFrozenSet(PyOps.Iterate(interp, args[0])));

        Add("dict", (interp, args, kwargs) =>
        {
            var result = new PyDict();
            if (args.Length > 0)
            {
                if (args[0] is PyDict src)
                {
                    result.Update(src);
                }
                else if (PyOps.TryGetMappingItems(interp, args[0], out var mapItems))
                {
                    foreach (var (k, v) in mapItems)
                        result[k] = v;
                }
                else
                {
                    foreach (var pair in PyOps.Iterate(interp, args[0]))
                    {
                        var kv = PyOps.Iterate(interp, pair).ToList();
                        if (kv.Count != 2)
                            throw PyErr.ValueError("dictionary update sequence element is not a pair");
                        result[kv[0]] = kv[1];
                    }
                }
            }
            if (kwargs is not null)
                foreach (var kv in kwargs)
                    result[kv.Key] = kv.Value;
            return result;
        });

        // 3-arg form: type(name, bases, namespace) builds a class dynamically, the same way
        // `class Name(bases): body` would — real behavior (not a stub), needed by metaprogramming
        // that goes through types.prepare_class/new_class (e.g. pydantic's create_model()). Custom
        // metaclasses aren't supported (see ExecClassDef), so this is the only "meta" callers get.
        Add("type", (interp, args, _) => args.Length >= 3
            ? PySharpLib.Runtime.TypeConstructorMethods.BuildClass((string)args[0], args[1], args[2])
            : args[0] switch
            {
                PyInstance inst => inst.Class,
                // Real CPython: `type(SomeClass)` is SomeClass's own metaclass (`type` itself,
                // absent a custom one) — not the generic builtin-pseudo-type lookup every other
                // value goes through. Found via real sqlalchemy's own `inspection.py` `inspect()`
                // walking `type(subject).__mro__` to recognize a class whose *metaclass* was
                // registered (e.g. any class built via `DeclarativeMeta`) — `type(SomeMappedClass)`
                // silently downgrading to the plain `type` builtin function (no `__mro__` at all)
                // broke that check entirely.
                PyClass pc => (object?)pc.Metaclass ?? Interp.GetPseudoBaseClass("type"),
                _ => TypeNamePseudoClass(interp, args[0]),
            });

        Add("isinstance", (_, args, _) => IsInstance(args[0], args[1]));
        Add("issubclass", (_, args, _) =>
        {
            // `int`/`str`/etc. themselves (as issubclass's 1st arg, e.g. `issubclass(int, X)`) are
            // real classes too — resolved to the SAME pseudo-base-class `class Foo(int): ...` uses,
            // so a class that really does subclass a builtin type compares correctly against it.
            var cls = args[0] as PyClass
                ?? (args[0] is PyBuiltinFunction bf0 && BuiltinTypeNames.Contains(bf0.Name)
                    ? Interp.GetPseudoBaseClass(bf0.Name)
                    : null)
                ?? throw PyErr.TypeError("issubclass() arg 1 must be a class");
            return IsSubclass(cls, args[1]);
        });

        Add("callable", (_, args, _) => args[0] is PyFunction or PyBuiltinFunction or PyBoundMethod or PyClass
            || (args[0] is PyInstance inst && inst.Class.TryLookup("__call__", out _)));

        // ---------------------------------------------------------------- sequences

        Add("len", (interp, args, _) => new BigInteger(PyOps.Len(interp, args[0])));

        Add("range", (_, args, _) => args.Length switch
        {
            1 => new PyRange(0, PyOps.AsBigInt(args[0], "stop"), 1),
            2 => new PyRange(PyOps.AsBigInt(args[0], "start"), PyOps.AsBigInt(args[1], "stop"), 1),
            _ => new PyRange(PyOps.AsBigInt(args[0], "start"), PyOps.AsBigInt(args[1], "stop"),
                PyOps.AsBigInt(args[2], "step")),
        });

        Add("enumerate", (interp, args, _) =>
        {
            var start = args.Length > 1 ? PyOps.AsBigInt(args[1], "start") : BigInteger.Zero;
            return new PyIterator(EnumerateImpl(interp, args[0], start).GetEnumerator());
        });

        Add("zip", (interp, args, _) => new PyIterator(ZipImpl(interp, args).GetEnumerator()));

        Add("map", (interp, args, _) => new PyIterator(MapImpl(interp, args).GetEnumerator()));

        Add("filter", (interp, args, _) => new PyIterator(
            PyOps.Iterate(interp, args[1])
                .Where(x => args[0] is PyNone ? PyOps.Truthy(interp, x)
                    : PyOps.Truthy(interp, interp.Call(args[0], new[] { x })))
                .GetEnumerator()));

        Add("reversed", (interp, args, _) =>
        {
            var items = args[0] switch
            {
                PyList l => l.Items.ToList(),
                PyTuple t => t.Items.ToList(),
                string s => s.Reverse().Select(c => (object)c.ToString()).ToList(),
                PyRange => PyOps.Iterate(interp, args[0]).ToList(),
                _ => PyOps.Iterate(interp, args[0]).ToList(),
            };
            if (args[0] is not string)
                items.Reverse();
            return new PyIterator(items.GetEnumerator());
        });

        Add("sorted", (interp, args, kwargs) =>
        {
            var items = PyOps.Iterate(interp, args[0]).ToList();
            ListMethods.SortInPlace(interp, items, kwargs);
            return new PyList(items);
        });

        Add("next", (interp, args, _) =>
        {
            if (PyOps.IterNext(interp, args[0], out var v))
                return v;
            if (args.Length > 1)
                return args[1];
            throw PyErr.StopIteration(args[0] is PyGenerator gen ? gen.ReturnValue : null);
        });

        // Real CPython: `aiter(x)` is a synchronous call to `type(x).__aiter__(x)` (no await —
        // `__aiter__` itself isn't async in the real protocol); `anext(x)` (1-arg) is likewise
        // synchronous, just forwarding to `type(x).__anext__(x)` and handing back whatever that
        // returns (typically a real coroutine object, since `__anext__` methods are usually `async
        // def`) — the *caller*'s own `await` does the actual suspension, exactly like calling any
        // other `async def` function without awaiting it yields an unstarted coroutine. Found via
        // real sqlalchemy's own `util/compat.py` (`anext_ = anext` on Python 3.10+). The 2-arg
        // `anext(x, default)` form is itself async in real CPython (needs to await and catch
        // `StopAsyncIteration`) — not implemented yet, a documented gap until something reachable
        // actually calls it.
        Add("aiter", (interp, args, _) => interp.CallMethod(args[0], "__aiter__", Array.Empty<object>()));
        Add("anext", (interp, args, _) =>
        {
            if (args.Length > 1)
                throw PyErr.TypeError("anext() with a default value is not yet supported by this interpreter");
            return interp.CallMethod(args[0], "__anext__", Array.Empty<object>());
        });

        Add("sum", (interp, args, _) =>
        {
            object acc = args.Length > 1 ? args[1] : BigInteger.Zero;
            foreach (var x in PyOps.Iterate(interp, args[0]))
                acc = interp.BinaryOp("+", acc, x);
            return acc;
        });

        Add("min", (interp, args, kwargs) => MinMax(interp, args, kwargs, min: true));
        Add("max", (interp, args, kwargs) => MinMax(interp, args, kwargs, min: false));

        Add("any", (interp, args, _) =>
            PyOps.Iterate(interp, args[0]).Any(x => PyOps.Truthy(interp, x)));
        Add("all", (interp, args, _) =>
            PyOps.Iterate(interp, args[0]).All(x => PyOps.Truthy(interp, x)));

        // ---------------------------------------------------------------- numeric

        Add("abs", (interp, args, _) => args[0] switch
        {
            BigInteger i => BigInteger.Abs(i),
            double db => Math.Abs(db),
            bool bo => bo ? BigInteger.One : BigInteger.Zero,
            PyInstance inst when interp.TryCallMethod(inst, "__abs__", Array.Empty<object>(), out var r) => r,
            _ => throw PyErr.TypeError($"bad operand type for abs(): '{PyOps.TypeName(args[0])}'"),
        });

        Add("round", (interp, args, __) =>
        {
            // Real round() defers to the operand's own __round__ (numpy scalars, Decimal, user classes).
            if (args[0] is PyInstance ri && ri.Class.TryLookup("__round__", out _)
                && interp.TryCallMethod(ri, "__round__", args.Skip(1).ToArray(), out var custom))
                return custom;
            double value = PyOps.AsDouble(args[0]);
            int digits = args.Length > 1 && args[1] is not PyNone ? (int)PyOps.AsBigInt(args[1], "ndigits") : 0;
            double rounded = Math.Round(value, digits, MidpointRounding.ToEven);
            return args.Length > 1 && args[1] is not PyNone ? rounded
                : args[0] is double ? new BigInteger(rounded)
                : PyOps.AsBigInt(args[0], "round");
        });

        Add("divmod", (interp, args, _) => new PyTuple(new[]
        {
            interp.BinaryOp("//", args[0], args[1]),
            interp.BinaryOp("%", args[0], args[1]),
        }));

        Add("pow", (interp, args, _) => args.Length > 2
            ? BigInteger.ModPow(PyOps.AsBigInt(args[0], "base"), PyOps.AsBigInt(args[1], "exp"),
                PyOps.AsBigInt(args[2], "mod"))
            : interp.BinaryOp("**", args[0], args[1]));

        // Real CPython: hash(x) calls a real __hash__ dunder if the instance's class defines one —
        // PyOps.PyHash (used for the builtin types) has no Interp to call one with, so a PyInstance
        // with a real __hash__ (e.g. ForwardRef, comparing/hashing by its forward-ref string) needs
        // to be checked here first, the same way `==`/RichEquals already consults a real __eq__.
        Add("hash", (interp, args, _) =>
            args[0] is PyInstance inst && inst.Class.TryLookup("__hash__", out var hashMethod)
                ? interp.Call(new PyBoundMethod(inst, hashMethod), Array.Empty<object>())
                : new BigInteger(PyOps.PyHash(args[0])));
        Add("id", (_, args, _) => new BigInteger(
            System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(args[0])));

        Add("ord", (_, args, _) =>
        {
            switch (args[0])
            {
                case string s:
                    // count code points, not UTF-16 code units (handles astral characters)
                    var runes = s.EnumerateRunes().ToArray();
                    if (runes.Length != 1)
                        throw PyErr.TypeError(
                            $"ord() expected a character, but string of length {runes.Length} found");
                    return new BigInteger(runes[0].Value);
                case PyBytes b when b.Length == 1:
                    return new BigInteger(b.Data[0]);
                case PyBytes b:
                    throw PyErr.TypeError(
                        $"ord() expected a character, but string of length {b.Length} found");
                default:
                    throw PyErr.TypeError(
                        $"ord() expected string of length 1, but {PyOps.TypeName(args[0])} found");
            }
        });

        Add("chr", (_, args, _) =>
            char.ConvertFromUtf32((int)PyOps.AsBigInt(args[0], "chr")));

        Add("hex", (_, args, _) =>
        {
            var n = PyOps.AsBigInt(args[0], "hex");
            var abs = BigInteger.Abs(n);
            var sb = new System.Text.StringBuilder();
            if (abs.IsZero)
                sb.Append('0');
            const string hexDigits = "0123456789abcdef";
            while (!abs.IsZero)
            {
                sb.Insert(0, hexDigits[(int)(abs % 16)]);
                abs /= 16;
            }
            return (n.Sign < 0 ? "-0x" : "0x") + sb;
        });
        Add("bin", (_, args, _) =>
        {
            var n = PyOps.AsBigInt(args[0], "bin");
            var abs = BigInteger.Abs(n);
            var sb = new System.Text.StringBuilder();
            if (abs.IsZero)
                sb.Append('0');
            while (!abs.IsZero)
            {
                sb.Insert(0, (char)('0' + (int)(abs % 2)));
                abs /= 2;
            }
            return (n.Sign < 0 ? "-0b" : "0b") + sb;
        });
        Add("oct", (_, args, _) =>
        {
            var n = PyOps.AsBigInt(args[0], "oct");
            var abs = BigInteger.Abs(n);
            var sb = new System.Text.StringBuilder();
            if (abs.IsZero)
                sb.Append('0');
            while (!abs.IsZero)
            {
                sb.Insert(0, (char)('0' + (int)(abs % 8)));
                abs /= 8;
            }
            return (n.Sign < 0 ? "-0o" : "0o") + sb;
        });

        // ---------------------------------------------------------------- attributes/reflection

        Add("getattr", (interp, args, _) =>
        {
            string name = (string)args[1];
            if (interp.TryGetAttr(args[0], name, out var v))
                return v;
            if (args.Length > 2)
                return args[2];
            throw PyErr.AttributeError($"'{PyOps.TypeName(args[0])}' object has no attribute '{name}'");
        });
        Add("setattr", (interp, args, _) =>
        {
            interp.SetAttr(args[0], (string)args[1], args[2]);
            return PyNone.Instance;
        });
        Add("hasattr", (interp, args, _) => interp.TryGetAttr(args[0], (string)args[1], out var _ignored));
        Add("delattr", (interp, args, _) =>
        {
            interp.DelAttr(args[0], (string)args[1]);
            return PyNone.Instance;
        });
        Add("vars", (_, args, _) => args[0] switch
        {
            PyInstance inst => inst.Dict,
            PyModule m => m.Dict,
            PyClass c => c.Dict,
            _ => throw PyErr.TypeError("vars() argument must have __dict__"),
        });
        Add("dir", (interp, args, _) =>
        {
            var names = new SortedSet<string>(StringComparer.Ordinal);
            switch (args[0])
            {
                case PyInstance inst:
                    foreach (var k in inst.Dict.Keys.OfType<string>()) names.Add(k);
                    foreach (var cls in inst.Class.Mro)
                        foreach (var k in cls.Dict.Keys.OfType<string>()) names.Add(k);
                    break;
                case PyClass c:
                    foreach (var cls in c.Mro)
                        foreach (var k in cls.Dict.Keys.OfType<string>()) names.Add(k);
                    break;
                case PyModule m:
                    foreach (var k in m.Dict.Keys.OfType<string>()) names.Add(k);
                    break;
            }
            return new PyList(names.Select(x => (object)x));
        });

        Add("format", (interp, args, _) =>
            interp.FormatValue(args[0], args.Length > 1 ? (string)args[1] : ""));

        Add("staticmethod", (_, args, _) => new PyStaticMethod(args[0]));
        Add("classmethod", (_, args, _) => new PyClassMethod(args[0]));
        Add("property", (_, args, kwargs) => new PyProperty
        {
            Getter = args.Length > 0 && args[0] is not PyNone ? args[0] : null,
            Setter = args.Length > 1 && args[1] is not PyNone ? args[1] : null,
            Deleter = args.Length > 2 && args[2] is not PyNone ? args[2] : null,
        });

        Add("super", (_, args, _) =>
        {
            if (args.Length >= 2)
            {
                var cls = args[0] as PyClass ?? throw PyErr.TypeError("super() argument 1 must be a type");
                return new PySuper(cls, args[1]);
            }
            var frame = Interp.CurrentFrame
                        ?? throw PyErr.RuntimeError("super(): no current frame");
            var definingClass = frame.Fn!.DefiningClass
                                ?? throw PyErr.RuntimeError("super(): __class__ cell not found");
            if (frame.Fn.Params.Positional.Count == 0
                || !frame.Env.TryGet(frame.Fn.Params.Positional[0].Name, out var self))
                throw PyErr.RuntimeError("super(): no arguments");
            return new PySuper(definingClass, self);
        });

        Add("exec", (interp, args, _) => throw PyErr.NotImplementedError("exec() not supported"));
        // Real eval(source, globals=None, locals=None): parses `source` as a single expression
        // (real CPython's eval — unlike exec — only ever handles an expression, never statements,
        // so this is genuinely eval()'s full real scope, not a narrowed subset) and evaluates it
        // against the given namespaces. With no globals given, evaluates in the caller's own real
        // live environment (Interp.InnermostFrame), matching real CPython's frame-introspecting
        // default. Found via real pydantic v1's own forward-ref resolution (ForwardRef._evaluate /
        // typing.get_type_hints, itself needed by fastapi's real `Schema.update_forward_refs()` on
        // genuinely self-referential JSON-Schema-shaped models — `SchemaOrBool = Union[Schema,
        // bool]`, referenced as the *string* "SchemaOrBool" throughout Schema's own fields) — a
        // documented, previously-unexercised Axis A gap until this was the first real scenario to
        // need it. See FASTAPI_PLAN.md Phase 4.
        Add("compile", (_, args, kwargs) =>
        {
            if (args.Length < 3 || args.Length > 6 || args[1] is not string filename || args[2] is not string mode)
                throw PyErr.TypeError("compile() requires source, filename and mode strings");
            if (mode is not ("exec" or "eval")) throw PyErr.NotImplementedError("compile supports exec and eval modes");
            object flags = args.Length > 3 ? args[3] : kwargs is not null && kwargs.TryGetValue("flags", out var f) ? f : BigInteger.Zero;
            if (flags is not BigInteger flagValue) throw PyErr.TypeError("flags must be an integer");
            if (flagValue != 0 && flagValue != 1024) throw PyErr.NotImplementedError("compile flags are not supported");
            if (args.Length > 5 || kwargs is not null && kwargs.ContainsKey("optimize"))
                throw PyErr.NotImplementedError("compile optimization is not supported");
            if (kwargs is not null && kwargs.Keys.Any(k => k is not ("flags" or "dont_inherit" or "optimize")))
                throw PyErr.TypeError("unexpected compile keyword argument");
            if (flagValue == 1024)
                return args[0] is string astSource ? AstModule.ParsePublic(astSource,filename,mode) : throw PyErr.TypeError("AST parsing requires a source string");
            if (args[0] is PyInstance astNode) return AstModule.CompilePublic(astNode,filename,mode);
            if (args[0] is not string source) throw PyErr.TypeError("compile requires string or supported AST");
            try
            {
                return mode == "exec"
                    ? new PyCompiledCode(filename, mode, Parsing.Parser.Parse(source, filename), null)
                    : new PyCompiledCode(filename, mode, null, Parsing.Parser.ParseExpression(source));
            }
            catch (PySyntaxError ex) { throw PyErr.SyntaxLike(ex.Message); }
        });
        Add("eval", (interp, args, kwargs) =>
        {
            if (args.Length == 0) throw PyErr.TypeError("eval() requires a source or code object");
            var expr = args[0] switch
            {
                string source => Parsing.Parser.ParseExpression(source),
                PyCompiledCode { Expression: not null } code => code.Expression,
                _ => throw PyErr.TypeError("eval() requires a string or eval code object")
            };

            object? globalsArg = args.Length > 1 ? args[1]
                : kwargs is not null && kwargs.TryGetValue("globals", out var g) ? g : null;
            if (globalsArg is null or PyNone)
            {
                var callerEnv = Interp.InnermostFrame?.Env
                                 ?? throw PyErr.RuntimeError("eval(): no current frame");
                return interp.Eval(expr, callerEnv);
            }

            var globalsDict = globalsArg as PyDict ?? throw PyErr.TypeError("eval() globals must be a dict");
            var evalModule = new PyModule("<string>", globalsDict) { Builtins = interp.BuiltinsModule };

            object? localsArg = args.Length > 2 ? args[2]
                : kwargs is not null && kwargs.TryGetValue("locals", out var l) ? l : null;
            if (localsArg is null or PyNone || ReferenceEquals(localsArg, globalsDict))
                return interp.Eval(expr, new Env(evalModule) { IsGlobalScope = true });

            var localsDict = localsArg as PyDict ?? throw PyErr.TypeError("eval() locals must be a dict");
            var localEnv = new Env(evalModule);
            foreach (var kv in localsDict.Entries)
                if (kv.Key is string k)
                    localEnv.Set(k, kv.Value);
            return interp.Eval(expr, localEnv);
        });

        // Real CPython `exec(source, globals=None, locals=None)`: compiles `source` as real
        // statements (not just an expression, unlike `eval()` above) and runs them in the given
        // namespace(s), returning `None`. Mirrors `eval()`'s own three call shapes exactly (no-args
        // uses the caller's current scope; a single `globals` dict runs like real module-level code,
        // writing directly into it; a separate `locals` dict gets new/updated bindings written back
        // into it afterward, matching real CPython). Found via real sqlalchemy's own
        // `util/langhelpers.py` (`_exec_code_in_env`: `exec(code, env); return env[fn_name]`) —
        // dynamically generating a wrapper function's source to preserve the original's real
        // signature for introspection, a common real-world metaprogramming idiom well beyond just
        // this one package.
        Add("exec", (interp, args, kwargs) =>
        {
            if (args.Length == 0) throw PyErr.TypeError("exec() requires source or code");
            var filename = args[0] is PyCompiledCode compiled ? compiled.FileName : "<string>";
            var moduleAst = args[0] switch
            {
                string source => Parsing.Parser.Parse(source, filename),
                PyCompiledCode { Statements: not null } code => code.Statements,
                _ => throw PyErr.TypeError("exec() requires a string or exec code object")
            };

            object? globalsArg = args.Length > 1 ? args[1]
                : kwargs is not null && kwargs.TryGetValue("globals", out var g) ? g : null;
            if (globalsArg is null or PyNone)
            {
                var callerEnv = Interp.InnermostFrame?.Env
                                 ?? throw PyErr.RuntimeError("exec(): no current frame");
                foreach (var stmt in moduleAst.Body)
                    interp.Exec(stmt, callerEnv);
                return PyNone.Instance;
            }

            var globalsDict = globalsArg as PyDict ?? throw PyErr.TypeError("exec() globals must be a dict");
            var execModule = new PyModule("<string>", globalsDict) { Builtins = interp.BuiltinsModule, FileName = filename };

            object? localsArg = args.Length > 2 ? args[2]
                : kwargs is not null && kwargs.TryGetValue("locals", out var l) ? l : null;
            if (localsArg is null or PyNone || ReferenceEquals(localsArg, globalsDict))
            {
                interp.RunModule(moduleAst, execModule);
                return PyNone.Instance;
            }

            var localsDict = localsArg as PyDict ?? throw PyErr.TypeError("exec() locals must be a dict");
            var localEnv = new Env(execModule);
            foreach (var kv in localsDict.Entries)
                if (kv.Key is string k)
                    localEnv.Set(k, kv.Value);
            foreach (var stmt in moduleAst.Body)
                interp.Exec(stmt, localEnv);
            foreach (var kv in localEnv.Locals)
                localsDict[kv.Key] = kv.Value;
            return PyNone.Instance;
        });

        Add("open", (interp, args, kwargs) => FileObject.Open(interp, args, kwargs));

        Add("slice", (_, args, _) => args.Length switch
        {
            1 => new PySlice(PyNone.Instance, args[0], PyNone.Instance),
            2 => new PySlice(args[0], args[1], PyNone.Instance),
            3 => new PySlice(args[0], args[1], args[2]),
            _ => throw PyErr.TypeError("slice expected 1 to 3 arguments"),
        });

        Add("locals", (interp, _, _) =>
        {
            // Real CPython: locals() reflects whatever code is CURRENTLY executing — a function
            // body's own locals, or a module's own dict at true module-top-level. Deliberately
            // Interp.InnermostFrame here, not CurrentFrame (which skips past module-level frames to
            // find the nearest enclosing *function* call — correct for super()'s own need, but
            // wrong here): a module imported from inside a function body (`def f(): import anyio`)
            // pushes its own module-level frame *mid-stack*, and locals() called from that module's
            // own top-level code must see that module's dict, not the calling function's locals.
            // Found via real anyio's own __init__.py (`for __value in list(locals().values()): ...;
            // del __value`, rewriting re-exported names' __module__) — raised a spurious
            // `NameError: name '__value' is not defined` when anyio was imported this way, because
            // locals() returned the *caller's* (possibly near-empty) locals instead of anyio's own
            // already-populated module dict, so the for loop's target was never actually bound.
            var frame = Interp.InnermostFrame;
            if (frame is null || frame.Fn is null)
                return frame?.Env.Module.Dict ?? module.Dict;
            var d2 = new PyDict();
            foreach (var kv in frame.Env.Locals)
                d2[kv.Key] = kv.Value;
            return d2;
        });
        Add("globals", (interp, _, _) =>
        {
            // Same InnermostFrame-vs-CurrentFrame reasoning as locals() above: a function's own
            // __globals__ is correct via frame.Fn.Module regardless of call-stack depth, but when the
            // *innermost* frame is itself a module-level frame (reached via a nested/deferred
            // import), globals() must return that module's own dict, not skip past it to whatever
            // function triggered the import.
            var frame = Interp.InnermostFrame;
            if (frame is not null && frame.Fn is not null)
                return frame.Fn.Module.Dict;
            return frame?.Env.Module.Dict ?? module.Dict;
        });

        // __import__(name, globals=None, locals=None, fromlist=(), level=0): the real builtin the
        // `import` statement itself desugars to — found via real requests' own `packages.py`
        // (`locals()[package] = __import__(package)`, a backwards-compat shim aliasing
        // `requests.packages.urllib3` to the real top-level `urllib3`), reachable from `import
        // requests`. Scoped to absolute imports (level=0) — CPython's own relative-import level
        // resolution against the caller's package isn't needed by anything in scope.
        Add("__import__", (interp, args, kwargs) =>
        {
            string name = (string)args[0];
            var current = Interp.InnermostFrame?.Env.Module ?? module;
            var leaf = interp.ImportHook!(interp, name, 0, current);
            // Real CPython: with no `fromlist`, __import__ returns the top-level *package*, not the
            // leaf submodule — the same "import a.b.c binds just a" rule the `import` statement
            // itself already implements (see ExecStmts' ImportStmt case) — the caller is expected to
            // drill back down via attribute access. With a (truthy) fromlist, the leaf module itself
            // is returned instead (the `from a.b import c` shape). Found via real sqlalchemy's own
            // `dialects/__init__.py` `_auto_fn`: `__import__("sqlalchemy.dialects.sqlite").dialects`
            // — silently returning the leaf broke the `.dialects` attribute access afterward.
            object? fromlist = args.Length > 3 ? args[3]
                : kwargs is not null && kwargs.TryGetValue("fromlist", out var fl) ? fl : null;
            bool hasFromlist = fromlist is not (null or PyNone) && PyOps.Truthy(interp, fromlist);
            if (!hasFromlist && name.Contains('.'))
            {
                string top = name.Split('.')[0];
                return interp.ImportHook!(interp, top, 0, current);
            }
            return leaf;
        });

        Add("iter", (interp, args, _) =>
        {
            // iter(callable, sentinel)
            if (args.Length == 2)
                return new PyIterator(CallableIter(interp, args[0], args[1]).GetEnumerator());
            return PyOps.GetIter(interp, args[0]);
        });

        return module;
    }

    // ---------------------------------------------------------------- helper

    private static BigInteger ParseIntLiteral(string s)
    {
        try
        {
            s = s.Replace("_", "");
            bool neg = s.StartsWith('-');
            if (s.StartsWith("+") || s.StartsWith("-"))
                s = s[1..];
            BigInteger v;
            if (s.StartsWith("0x") || s.StartsWith("0X"))
                v = ParseDigits(s[2..], 16);
            else if (s.StartsWith("0o") || s.StartsWith("0O"))
                v = ParseDigits(s[2..], 8);
            else if (s.StartsWith("0b") || s.StartsWith("0B"))
                v = ParseDigits(s[2..], 2);
            else
                v = BigInteger.Parse(s, CultureInfo.InvariantCulture);
            return neg ? -v : v;
        }
        catch (FormatException)
        {
            throw PyErr.ValueError($"invalid literal for int() with base 10: '{s}'");
        }
    }

    private static BigInteger ParseIntWithBase(string s, int numBase)
    {
        if (numBase == 0)
            return ParseIntLiteral(s);
        bool neg = s.StartsWith('-');
        if (s.StartsWith("+") || s.StartsWith("-"))
            s = s[1..];
        if (numBase == 16 && (s.StartsWith("0x") || s.StartsWith("0X")))
            s = s[2..];
        if (numBase == 8 && (s.StartsWith("0o") || s.StartsWith("0O")))
            s = s[2..];
        if (numBase == 2 && (s.StartsWith("0b") || s.StartsWith("0B")))
            s = s[2..];
        var v = ParseDigits(s.Replace("_", ""), numBase);
        return neg ? -v : v;
    }

    private static BigInteger ParseDigits(string digits, int numBase)
    {
        if (digits.Length == 0)
            throw PyErr.ValueError("invalid literal for int()");
        BigInteger v = 0;
        foreach (char c in digits)
        {
            int d = char.IsAsciiDigit(c) ? c - '0'
                : char.IsAsciiLetter(c) ? char.ToLowerInvariant(c) - 'a' + 10
                : -1;
            if (d < 0 || d >= numBase)
                throw PyErr.ValueError($"invalid literal for int() with base {numBase}: '{digits}'");
            v = v * numBase + d;
        }
        return v;
    }

    private static double ParseFloat(string s)
    {
        s = s.Replace("_", "");
        return s.ToLowerInvariant() switch
        {
            "inf" or "+inf" or "infinity" or "+infinity" => double.PositiveInfinity,
            "-inf" or "-infinity" => double.NegativeInfinity,
            "nan" or "+nan" or "-nan" => double.NaN,
            _ => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
                ? v
                : throw PyErr.ValueError($"could not convert string to float: '{s}'"),
        };
    }

    private static readonly Dictionary<string, PyClass> PseudoClasses = new();

    /// <summary>type(x) for builtin values. For types with a real, correctly-behaving builtin
    /// constructor (int/str/list/set/dict/.../type itself), returns THAT — not a bare
    /// non-constructible stand-in — so idioms like `v.__class__(new_items)` (clone a container in
    /// its own concrete type, or `type.__call__`-style dynamic construction) actually work. Found
    /// via pydantic's real `v.__class__(seq_args)` (BaseModel._get_value, used by model.dict()).
    /// Falls back to a singleton pseudo-class (for comparisons like type(x) == type(y)) for
    /// non-constructible types (function/method/module/NoneType/...).</summary>
    internal static object TypeNamePseudoClass(Interp interp, object o)
    {
        string name = PyOps.TypeName(o);
        // Real CPython: type(None) is typing.NoneType is the exact same object Optional[X]/Union[X,
        // None] normalize their implicit None member to. Must return the SAME canonical PyClass
        // Modules.MiscModules.NoneTypeClass uses (not a second, independently-created pseudo-class),
        // or `x in (None, NoneType)`-style identity/equality checks on a value pulled out of a real
        // Optional[...]/Union[...] annotation silently fail. Found via real pydantic v1's own
        // `is_none_type` (`type_ in NONE_TYPES`, pydantic/typing.py) during ModelField validator
        // resolution — `RuntimeError: no validator found for NoneType` even though it visibly *is*
        // NoneType, because it wasn't the same NoneType.
        if (name == "NoneType")
            return Modules.MiscModules.NoneTypeClass;
        if (interp.BuiltinsModule.Dict.TryGet(name, out var real) && real is PyBuiltinFunction)
            return real;
        lock (PseudoClasses)
        {
            if (!PseudoClasses.TryGetValue(name, out var cls))
            {
                cls = new PyClass(name, new List<PyClass>());
                PseudoClasses[name] = cls;
            }
            return cls;
        }
    }

    internal static bool IsInstance(object obj, object classInfo)
    {
        if (classInfo is PyTuple) StackGuard.Check();
        switch (classInfo)
        {
            case PyTuple t:
                return t.Items.Any(x => IsInstance(obj, x));
            case PyClass cls:
                if (cls.InstanceCheck is { } hostCheck && hostCheck(obj))
                    return true;
                if (cls.Dict.TryGet("__protocol_attrs__", out var protoAttrs) && protoAttrs is PyList protoNames)
                    return obj is PyInstance protoInst
                        ? protoNames.Items.All(n => protoInst.Class.TryLookup((string)n, out _))
                        : protoNames.Items.All(n => BuiltinHasMethod(obj, (string)n));
                if (obj is PyInstance inst)
                    return inst.Class.IsSubclassOf(cls) || SatisfiesAbcByDuckType(obj, cls.Name);
                if (cls.Name == "object")
                    return true;
                return TypeMatchesBuiltinName(obj, cls.Name) || SatisfiesAbcByDuckType(obj, cls.Name);
            case PyBuiltinFunction bf:
                // isinstance(x, int) where int is the builtin conversion function
                return TypeMatchesBuiltinName(obj, bf.Name);
            // isinstance(x, A | B): real CPython (3.10+) accepts a types.UnionType directly as
            // isinstance's 2nd arg, same as a tuple of types. Found via starlette's real `Content =
            // str | bytes | memoryview` combined with real `isinstance(content, bytes | memoryview)`
            // calls (responses.py) — reachable once memoryview and the PEP 604 union itself both
            // existed, but this recursive-membership check never had.
            case PyInstance ui when ui.Class == Modules.GenericAliasModule.GenericAliasClass
                && ReferenceEquals(Modules.GenericAliasModule.GetOrigin(ui), Modules.MiscModules.UnionTypeClass):
                return Modules.GenericAliasModule.GetArgs(ui).Items.Any(x => IsInstance(obj, x));
            default:
                throw PyErr.TypeError("isinstance() arg 2 must be a type or tuple of types");
        }
    }

    /// <summary>Structural Protocol-attribute check (see `runtime_checkable` in MiscModules.cs) for
    /// a builtin (non-PyInstance) value — checks the matching Table dispatch dict directly rather
    /// than a PyClass's own method dict, since builtins don't route through Interp.TryGetAttr's
    /// PyInstance branch. Found live via `isinstance({"X": "1"}, SupportsItems)` (real requests'
    /// own `to_key_val_list`), reachable from `import requests`.</summary>
    private static bool BuiltinHasMethod(object obj, string name) => obj switch
    {
        PyDict => DictMethods.Table.ContainsKey(name),
        PyList => ListMethods.Table.ContainsKey(name),
        PyTuple => TupleMethods.Table.ContainsKey(name),
        PySet or PyFrozenSet => SetMethods.Table.ContainsKey(name),
        PyBytes => BytesMethods.Table.ContainsKey(name),
        PyByteArray => ByteArrayMethods.Table.ContainsKey(name),
        _ => false,
    };

    internal static bool IsSubclass(PyClass cls, object classInfo)
    {
        if (classInfo is PyTuple) StackGuard.Check();
        switch (classInfo)
        {
            case PyTuple t:
                return t.Items.Any(x => IsSubclass(cls, x));
            case PyClass other:
                // Real CPython: typing.List/Set/FrozenSet/etc. delegate their own __subclasscheck__
                // to the real origin (list/set/frozenset/...) rather than behaving like an ordinary
                // unrelated class — found via real pydantic v1's own schema.py doing exactly
                // `issubclass(get_origin(List[str]), List)` while resolving a real Field(min_items=)
                // constraint (fastapi's own openapi/models.py: `Annotated[Optional[List[str]],
                // Field(min_items=1)]`), which otherwise silently came back False and made pydantic
                // think the constraint was unenforced.
                return cls.IsSubclassOf(other)
                    || (Modules.GenericAliasModule.TryGetOrigin(other, out var mappedOrigin) && IsSubclass(cls, mappedOrigin));
            case PyBuiltinFunction bf:
                // issubclass(cls, dict) where dict is the builtin conversion function: true if cls
                // (or an ancestor) IS the pseudo-base-class a builtin base produces (see
                // ExecClassDef's `class Foo(dict): ...` handling), matching isinstance's equivalent
                // TypeMatchesBuiltinName check. Found via pydantic's real `lenient_issubclass(type_,
                // dict)` (typing.py's is_typeddict) — `dict`/`list`/`str`/etc. as issubclass's 2nd
                // arg previously always raised, since they're PyBuiltinFunction, not PyClass.
                return cls.Mro.Any(m => m.Name == bf.Name);
            // issubclass(X, A | B): same real CPython 3.10+ acceptance as isinstance's case above.
            case PyInstance ui when ui.Class == Modules.GenericAliasModule.GenericAliasClass
                && ReferenceEquals(Modules.GenericAliasModule.GetOrigin(ui), Modules.MiscModules.UnionTypeClass):
                return Modules.GenericAliasModule.GetArgs(ui).Items.Any(x => IsSubclass(cls, x));
            default:
                throw PyErr.TypeError("issubclass() arg 2 must be a class or tuple of classes");
        }
    }

    // enum.IntEnum members are real Python ints (IntEnum derives from int), so
    // isinstance(x, int) must be true for them too — found via aiomqtt/paho-mqtt's
    // ConnackCode(enum.IntEnum), whose ReasonCode.__eq__ relies on exactly this
    // (see AIOMQTT_PLAN.md Phase 5).
    private static bool IsIntEnumMember(object obj) =>
        obj is PyInstance inst && inst.Class.IsSubclassOf(EnumModule.IntEnumClass);

    /// <summary>Real CPython: several `collections.abc`/`typing` ABCs (Iterable, Iterator,
    /// Container, Sized, Callable, Hashable) recognize *any* class defining the matching dunder as
    /// a virtual subclass via `__subclasshook__` — structural, not explicit-inheritance, duck
    /// typing. Without this, `isinstance(x, Iterable)` was False for any real class that just
    /// defines `__iter__` without also literally subclassing the (bare, mixin-only) `Iterable`
    /// placeholder. Found via real httpx's own `_models.py` (`assert isinstance(self.stream,
    /// typing.Iterable)`, where `self.stream` is a real `ByteStream` — `_content.py` — defining only
    /// `__iter__`, no explicit ABC inheritance).</summary>
    private static bool SatisfiesAbcByDuckType(object obj, string abcName)
    {
        bool HasDunder(string name) => obj is PyInstance inst && inst.Class.TryLookup(name, out _);
        bool IsBuiltinIterable(object o) => o is string or PyList or PyTuple or PyDict or PySet
            or PyFrozenSet or PyBytes or PyByteArray or PyRange or PyIterator or PyGenerator;

        return abcName switch
        {
            "Iterable" => HasDunder("__iter__") || IsBuiltinIterable(obj),
            "Iterator" => HasDunder("__next__") || obj is PyIterator or PyGenerator or PyCoroutine,
            "Container" => HasDunder("__contains__") || IsBuiltinIterable(obj),
            "Sized" => HasDunder("__len__")
                || obj is string or PyList or PyTuple or PyDict or PySet or PyFrozenSet or PyBytes or PyByteArray,
            "Callable" => HasDunder("__call__")
                || obj is PyFunction or PyBuiltinFunction or PyBoundMethod or PyClass or PyStaticMethod or PyClassMethod,
            "Hashable" => obj is not (PyList or PyDict or PySet or PyByteArray),
            // Real CPython: set/frozenset are registered virtual subclasses of
            // collections.abc.Set; only the real, mutable set additionally satisfies MutableSet.
            // Found via real pydantic v1's own `ValueItems._coerce_items` (utils.py) —
            // `isinstance(items, AbstractSet)` (typing.AbstractSet, an alias for
            // collections.abc.Set) on a real `{"field"}` literal passed to `.dict(exclude={...})` —
            // previously fell through to its own "unexpected type" error instead of recognizing a
            // real set at all.
            // "AbstractSet" is real typing.AbstractSet's own distinct name in PySharp's typing
            // module (a separately-built placeholder, not a true alias to collections.abc.Set the
            // way real CPython's is) — same real-world isinstance target either way.
            "Set" or "AbstractSet" => obj is PySet or PyFrozenSet,
            "MutableSet" => obj is PySet,
            // Real CPython: `types.CoroutineType`/`types.GeneratorType` are registered virtual
            // subclasses of `collections.abc.Coroutine`/`Generator` — a real coroutine/generator
            // object always satisfies the isinstance check, not via duck-typed dunder presence.
            // Found via real anyio's own `abc/_tasks.py` (`call_for_coroutine`:
            // `isinstance(coro, Coroutine)`, verifying an `async def` function's call actually
            // produced a real coroutine object) — an httpx transitive dependency, reached spawning
            // a real task inside `TaskGroup.start_soon` while tearing down a `TestClient` request.
            "Coroutine" => obj is PyCoroutine,
            "Generator" => obj is PyGenerator,
            "Awaitable" => obj is PyCoroutine or PyFuture or PyGenerator || HasDunder("__await__"),
            // Real `numbers` ABC tower: int/bool satisfy every level (real CPython registers `int`
            // only against Integral, but Integral IS-A Rational IS-A Real IS-A Complex IS-A Number
            // through real class inheritance); float satisfies everything except the two
            // exact-rational levels.
            "Integral" or "Rational" => obj is BigInteger or bool,
            "Real" or "Complex" or "Number" => obj is BigInteger or bool or double,
            _ => false,
        };
    }

    private static bool TypeMatchesBuiltinName(object obj, string name) => name switch
    {
        // A real `class Foo(int): ...` instance (not just an IntEnum member) is a PyInstance too —
        // see IntMethods' own doc comment (TypeMethods.cs).
        "int" => obj is BigInteger or bool || IsIntEnumMember(obj)
            || (obj is PyInstance ii && ii.Class.IsSubclassOf(Interp.GetPseudoBaseClass("int"))),
        "float" => obj is double,
        "bool" => obj is bool,
        // A real `class Foo(str): ...` instance is a PyInstance (not a raw C# string — see
        // PyInstance.StrValue's own doc comment), so `isinstance(Foo("x"), str)` needs this extra
        // check alongside the literal case.
        "str" => obj is string || (obj is PyInstance sti && sti.Class.IsSubclassOf(Interp.GetPseudoBaseClass("str"))),
        "bytes" => obj is PyBytes,
        "bytearray" => obj is PyByteArray,
        // A real `class Foo(list/dict/set): ...` instance is a PyInstance (not a raw PyList/PyDict/
        // PySet — see PyInstance.Sequence/Mapping/SetItems' own doc comments), so
        // `isinstance(Foo(), list)` etc. needs this extra check alongside the literal case.
        "list" => obj is PyList || (obj is PyInstance li && li.Class.IsSubclassOf(Interp.GetPseudoBaseClass("list"))),
        "tuple" => obj is PyTuple,
        "dict" => obj is PyDict || (obj is PyInstance di && di.Class.IsSubclassOf(Interp.GetPseudoBaseClass("dict"))),
        "set" => obj is PySet || (obj is PyInstance si && si.Class.IsSubclassOf(Interp.GetPseudoBaseClass("set"))),
        "frozenset" => obj is PyFrozenSet,
        "range" => obj is PyRange,
        "slice" => obj is PySlice,
        // `dict`/`str`/etc. themselves (the builtin conversion functions used as pseudo-classes) are
        // real instances of `type` too — e.g. `isinstance(dict, type)` — but a builtin FUNCTION like
        // `len`/`print` is not, so this can't just be `obj is PyBuiltinFunction`; only names that are
        // themselves one of these known builtin-type pseudo-classes count. Found via pydantic's real
        // `isinstance(cls, type) and issubclass(cls, class_or_tuple)` idiom (utils.lenient_issubclass)
        // being called with a builtin type itself as `cls`.
        "type" => obj is PyClass || (obj is PyBuiltinFunction btf && BuiltinTypeNames.Contains(btf.Name)),
        "NoneType" => obj is PyNone,
        // Real CPython: `class Task(Future):` — a Task genuinely IS-A Future, so
        // `isinstance(some_task, asyncio.Future)` must be True too, not just `isinstance(x,
        // asyncio.Task)`. The generic fallback below is a flat name-equality check
        // (PyOps.TypeName reports the *most specific* name, "Task", for a PyTask) and can't see
        // through PyTask's real C# inheritance from PyFuture on its own. Found via anyio's real
        // Task/Future interchangeable use in its own type checks (_backends/_asyncio.py), reachable
        // from `import starlette`.
        "Future" => obj is PyFuture,
        // Real CPython: `dict` is a registered virtual subclass of `collections.abc.Mapping`/
        // `MutableMapping` — `isinstance({}, Mapping)` is True. Found via real httpx's own
        // `_models.py`'s `Headers.__init__`: `elif isinstance(headers, Mapping): ... for k, v in
        // headers.items()` vs. the `else` branch's `for k, v in headers` (iterating bare keys) —
        // without this, a plain dict fell into the `else` branch and tried to unpack each key
        // *string* into `(k, v)`, raising "too many values to unpack" for any key longer than 2
        // characters.
        "Mapping" or "MutableMapping" => obj is PyDict,
        _ => PyOps.TypeName(obj) == name,
    };

    internal static readonly HashSet<string> BuiltinTypeNames = new()
    {
        "int", "float", "bool", "str", "bytes", "bytearray", "list", "tuple",
        "dict", "set", "frozenset", "range", "slice", "type",
        "Future", "OrderedDict", "WeakKeyDictionary",
    };

    private static IEnumerable<object> CallableIter(Interp interp, object callable, object sentinel)
    {
        while (true)
        {
            var v = interp.Call(callable, Array.Empty<object>());
            if (interp.RichEquals(v, sentinel))
                yield break;
            yield return v;
        }
    }

    private static IEnumerable<object> EnumerateImpl(Interp interp, object iterable, BigInteger start)
    {
        var i = start;
        foreach (var x in PyOps.Iterate(interp, iterable))
        {
            yield return new PyTuple(new object[] { i, x });
            i += 1;
        }
    }

    private static IEnumerable<object> MapImpl(Interp interp, object[] args)
    {
        var fn = args[0];
        var iters = args.Skip(1).Select(x => PyOps.GetIter(interp, x)).ToArray();
        if (iters.Length == 0)
            yield break;
        while (true)
        {
            var row = new object[iters.Length];
            for (int i = 0; i < iters.Length; i++)
            {
                if (!PyOps.IterNext(interp, iters[i], out row[i]))
                    yield break;
            }
            yield return interp.Call(fn, row);
        }
    }

    private static IEnumerable<object> ZipImpl(Interp interp, object[] iterables)
    {
        // zip() with no arguments → empty iterator (avoids an infinite loop)
        if (iterables.Length == 0)
            yield break;
        var iters = iterables.Select(x => PyOps.GetIter(interp, x)).ToArray();
        while (true)
        {
            var row = new object[iters.Length];
            for (int i = 0; i < iters.Length; i++)
            {
                if (!PyOps.IterNext(interp, iters[i], out row[i]))
                    yield break;
            }
            yield return new PyTuple(row);
        }
    }

    private static object MinMax(Interp interp, object[] args, Dictionary<string, object>? kwargs, bool min)
    {
        object? key = null;
        object? defaultValue = null;
        if (kwargs is not null)
        {
            if (kwargs.TryGetValue("key", out var k) && k is not PyNone)
                key = k;
            if (kwargs.TryGetValue("default", out var dv))
                defaultValue = dv;
        }

        string fname = min ? "min" : "max";
        if (args.Length == 0)
            throw PyErr.TypeError($"{fname} expected at least 1 argument, got 0");

        var items = args.Length == 1 ? PyOps.Iterate(interp, args[0]).ToList() : args.ToList();
        if (items.Count == 0)
        {
            if (defaultValue is not null)
                return defaultValue;
            throw PyErr.ValueError($"{fname}() arg is an empty sequence");
        }

        object best = items[0];
        object bestKey = key is null ? best : interp.Call(key, new[] { best });
        foreach (var item in items.Skip(1))
        {
            var itemKey = key is null ? item : interp.Call(key, new[] { item });
            int cmp = interp.Compare(itemKey, bestKey);
            if (min ? cmp < 0 : cmp > 0)
            {
                best = item;
                bestKey = itemKey;
            }
        }
        return best;
    }
}
