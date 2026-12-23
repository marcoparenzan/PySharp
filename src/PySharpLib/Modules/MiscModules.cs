// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

using System.Linq;
using System.Numerics;
using PySharpLib.Interpretation;
using PySharpLib.Runtime;

namespace PySharpLib.Modules;

/// <summary>Moduli piccoli: errno, platform, string, uuid, warnings, typing, dataclasses, copy.</summary>
public static class MiscModules
{
    public static PyModule CreateErrno()
    {
        var m = new PyModule("errno");
        var d = m.Dict;
        // standard POSIX values (paho uses them for symbolic comparisons)
        d["EAGAIN"] = new BigInteger(11);
        d["EWOULDBLOCK"] = new BigInteger(11);
        d["EINTR"] = new BigInteger(4);
        d["EINPROGRESS"] = new BigInteger(115);
        d["ECONNRESET"] = new BigInteger(104);
        d["ECONNREFUSED"] = new BigInteger(111);
        d["ECONNABORTED"] = new BigInteger(103);
        d["EPIPE"] = new BigInteger(32);
        d["ENOTCONN"] = new BigInteger(107);
        d["EBADF"] = new BigInteger(9);
        d["ENOENT"] = new BigInteger(2);
        d["EACCES"] = new BigInteger(13);
        d["ETIMEDOUT"] = new BigInteger(110);
        d["EHOSTUNREACH"] = new BigInteger(113);
        d["ENETUNREACH"] = new BigInteger(101);
        // codici Winsock (usati da paho su Windows)
        d["WSAEWOULDBLOCK"] = new BigInteger(10035);
        d["WSAEINPROGRESS"] = new BigInteger(10036);
        d["WSAECONNABORTED"] = new BigInteger(10053);
        d["WSAECONNRESET"] = new BigInteger(10054);
        d["WSAECONNREFUSED"] = new BigInteger(10061);
        d["WSAETIMEDOUT"] = new BigInteger(10060);
        d["WSAENOTCONN"] = new BigInteger(10057);
        return m;
    }

    public static PyModule CreatePlatform()
    {
        var m = new PyModule("platform");
        var d = m.Dict;
        d["system"] = new PyBuiltinFunction("system", (_, _, _) =>
            OperatingSystem.IsWindows() ? "Windows" : OperatingSystem.IsMacOS() ? "Darwin" : "Linux");
        d["machine"] = new PyBuiltinFunction("machine", (_, _, _) =>
            System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant());
        d["python_version"] = new PyBuiltinFunction("python_version", (_, _, _) => "3.12.0");
        d["python_implementation"] = new PyBuiltinFunction("python_implementation", (_, _, _) => "PySharp");
        d["release"] = new PyBuiltinFunction("release", (_, _, _) => Environment.OSVersion.Version.ToString());
        return m;
    }

    public static PyModule CreateString()
    {
        var m = new PyModule("string");
        var d = m.Dict;
        d["ascii_lowercase"] = "abcdefghijklmnopqrstuvwxyz";
        d["ascii_uppercase"] = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        d["ascii_letters"] = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
        d["digits"] = "0123456789";
        d["hexdigits"] = "0123456789abcdefABCDEF";
        d["octdigits"] = "01234567";
        d["punctuation"] = "!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~";
        d["whitespace"] = " \t\n\r\v\f";
        d["printable"] = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~ \t\n\r\v\f";
        d["capwords"] = new PyBuiltinFunction("capwords", (_, a, _) =>
        {
            string s = (string)a[0];
            string? sep = a.Length > 1 && a[1] is string sp ? sp : null;
            var words = sep is null
                ? s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                : s.Split(sep);
            var capped = words.Select(w => w.Length == 0 ? w
                : char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant());
            return string.Join(sep ?? " ", capped);
        });
        return m;
    }

    public static PyModule CreateUuid()
    {
        var m = new PyModule("uuid");
        var d = m.Dict;

        var uuidClass = new PyClass("UUID", new List<PyClass>());
        uuidClass.Dict["__str__"] = new PyBuiltinFunction("__str__", (_, a, _) =>
            (string)((PyInstance)a[0]).Dict["hex_str"]);
        uuidClass.Dict["__repr__"] = new PyBuiltinFunction("__repr__", (_, a, _) =>
            $"UUID('{(string)((PyInstance)a[0]).Dict["hex_str"]}')");

        object MakeUuid(Guid g)
        {
            var inst = new PyInstance(uuidClass);
            inst.Dict["hex_str"] = g.ToString("D");
            inst.Dict["hex"] = g.ToString("N");
            inst.Dict["bytes"] = new PyBytes(g.ToByteArray(bigEndian: true));
            return inst;
        }

        d["uuid4"] = new PyBuiltinFunction("uuid4", (_, _, _) => MakeUuid(Guid.NewGuid()));
        d["uuid1"] = new PyBuiltinFunction("uuid1", (_, _, _) => MakeUuid(Guid.NewGuid()));
        d["UUID"] = uuidClass;
        return m;
    }

    public static PyModule CreateWarnings()
    {
        var m = new PyModule("warnings");
        m.Dict["warn"] = new PyBuiltinFunction("warn", (_, _, _) => PyNone.Instance);
        m.Dict["filterwarnings"] = new PyBuiltinFunction("filterwarnings", (_, _, _) => PyNone.Instance);
        m.Dict["simplefilter"] = new PyBuiltinFunction("simplefilter", (_, _, _) => PyNone.Instance);
        return m;
    }

    private static readonly string[] PythonKeywords =
    {
        "False", "None", "True", "and", "as", "assert", "async", "await", "break", "class",
        "continue", "def", "del", "elif", "else", "except", "finally", "for", "from", "global",
        "if", "import", "in", "is", "lambda", "nonlocal", "not", "or", "pass", "raise", "return",
        "try", "while", "with", "yield",
    };
    private static readonly string[] PythonSoftKeywords = { "_", "case", "match", "type" };

    public static PyModule CreateKeyword()
    {
        var m = new PyModule("keyword");
        var d = m.Dict;
        d["kwlist"] = new PyList(PythonKeywords.Cast<object>());
        d["softkwlist"] = new PyList(PythonSoftKeywords.Cast<object>());
        d["iskeyword"] = new PyBuiltinFunction("iskeyword", (interp, a, _) =>
            PythonKeywords.Contains(PyOps.Str(interp, a[0])));
        d["issoftkeyword"] = new PyBuiltinFunction("issoftkeyword", (interp, a, _) =>
            PythonSoftKeywords.Contains(PyOps.Str(interp, a[0])));
        return m;
    }

    /// <summary>Minimal `sysconfig`: just `get_config_var`, real CPython's own build/platform
    /// config-variable lookup. Real sqlalchemy's own `util/compat.py` reads exactly one variable
    /// (`Py_GIL_DISABLED`, real CPython 3.13+'s free-threading flag) — `None` for anything unknown
    /// matches real CPython's own `get_config_var` return for a variable that isn't set, which is
    /// correct here since this interpreter has no such build-time flag at all.</summary>
    public static PyModule CreateSysconfig()
    {
        var m = new PyModule("sysconfig");
        m.Dict["get_config_var"] = new PyBuiltinFunction("get_config_var", (_, _, _) => PyNone.Instance);
        return m;
    }

    /// <summary>typing stub: generic names that accept subscription and calling.</summary>
    public static PyModule CreateTyping(Interp interp)
    {
        var m = new PyModule("typing");
        var d = m.Dict;
        foreach (var name in new[]
        {
            "Any", "Optional", "Union", "List", "Dict", "Tuple", "Set", "FrozenSet",
            "Callable", "Iterator", "Iterable", "Sequence",
            "Type", "TypeVar", "Generic", "ClassVar", "Final", "Literal", "Protocol",
            "NamedTuple", "TypedDict", "cast", "overload", "IO", "BinaryIO", "TextIO",
            "Deque", "DefaultDict", "OrderedDict", "Counter", "ChainMap", "Awaitable",
            "Coroutine", "AsyncIterator", "AsyncIterable", "AsyncGenerator", "Generator", "AbstractSet",
            "MutableSequence", "MutableSet", "Hashable", "Sized", "Container", "Collection",
            "Reversible", "SupportsInt", "SupportsFloat", "SupportsAbs", "SupportsRound",
            "SupportsComplex", "SupportsBytes", "SupportsIndex",
            "ByteString", "AnyStr", "NoReturn", "Never", "Text", "Concatenate", "Self", "TypeAlias",
            "TypeGuard", "Unpack", "Annotated",
            "Match", "Pattern", "ValuesView", "KeysView", "ItemsView", "MappingView",
            "_Final", "_BaseGenericAlias",
            "_SpecialGenericAlias", "_AnnotatedAlias", "_UnionGenericAlias",
            "_ConcatenateGenericAlias", "_ProtocolMeta", "_TypedDictMeta",
            "ContextManager", "AsyncContextManager",
        })
        {
            d[name] = new PyClass(name, new List<PyClass>());
        }
        // Real Mapping/MutableMapping mixin classes, shared by identity with collections.abc's own
        // (real CPython: `typing.Mapping`/`typing.MutableMapping` are literally the same classes,
        // just generic-subscriptable) — found via real httpx's own `Headers(typing.MutableMapping[
        // str, str])` (`_models.py`), which needs the real `pop`/`popitem`/`setdefault`/`clear`
        // mixins built in CollectionsModule.cs.
        d["Mapping"] = CollectionsModule.MappingClass;
        d["MutableMapping"] = CollectionsModule.MutableMappingClass;
        // Real functional-syntax typing.NamedTuple: `RawURL = NamedTuple("RawURL", [("scheme",
        // str), ("host", str)])` builds and returns a real class (reusing the exact same
        // __init__/__repr__/__getitem__/etc. generation the class-based `class Foo(NamedTuple):`
        // syntax already gets via Interp.ConvertToNamedTuple) — found via real httpx's `_types.py`
        // (`RawURL = NamedTuple("RawURL", [...])`).
        ((PyClass)d["NamedTuple"]).Dict["__new__"] = new PyBuiltinFunction("NamedTuple.__new__", (i, a, _) =>
        {
            string typename = (string)a[1];
            var ann = new PyDict();
            if (a.Length > 2)
                foreach (var item in PyOps.Iterate(i, a[2]))
                {
                    var pair = PyOps.Iterate(i, item).ToList();
                    ann[(string)pair[0]] = pair.Count > 1 ? pair[1] : PyNone.Instance;
                }
            var newCls = new PyClass(typename, new List<PyClass>());
            newCls.Dict["__annotations__"] = ann;
            i.ConvertToNamedTuple(newCls);
            return newCls;
        });

        // Real TypedDict instantiation: `class Foo(TypedDict): ...; Foo(a=1, b=2)` must return a
        // plain dict `{"a": 1, "b": 2}` in real CPython — TypedDict is erased at runtime, purely a
        // type-checking construct, so calling a TypedDict subclass never actually builds an
        // instance of it. A __new__ returning something that isn't an instance of cls skips
        // __init__ entirely (Interp.Instantiate already implements that real CPython rule — used
        // elsewhere for typing_extensions' backported TypeVar). Found via real starlette's
        // testclient.py: `class _AsyncBackend(TypedDict): ...` then
        // `self.async_backend = _AsyncBackend(backend=backend, backend_options=...)`.
        ((PyClass)d["TypedDict"]).Dict["__new__"] = new PyBuiltinFunction("TypedDict.__new__", (_, a, kwargs) =>
        {
            var dict = new PyDict();
            if (a.Length > 1 && a[1] is PyDict src)
                foreach (var e in src.Entries)
                    dict[e.Key] = e.Value;
            if (kwargs is not null)
                foreach (var kv in kwargs)
                    dict[kv.Key] = kv.Value;
            return dict;
        });

        // The real class behind List[int]/Dict[str, int]/etc. (see GenericAliasModule) — not a
        // bare placeholder, so isinstance(List[int], typing._GenericAlias) is correct too.
        d["_GenericAlias"] = GenericAliasModule.GenericAliasClass;
        // So __mro_entries__ can recognize `Generic[T]` by identity and de-duplicate it when
        // redundant (see GenericAliasModule.OriginBringsInGeneric).
        GenericAliasModule.GenericPlaceholder = (PyClass)d["Generic"];
        // Real ForwardRef (see GenericAliasModule.BuildForwardRefClass): a real __init__/_evaluate
        // using the real eval() builtin, not a bare placeholder — needed once a real string type
        // argument (`Optional["SomeType"]`) is auto-wrapped into one (GenericAliasModule.Subscript)
        // for real forward-ref resolution (real pydantic v1's own `update_forward_refs()`).
        d["ForwardRef"] = GenericAliasModule.ForwardRefClass;
        // Real CPython's typing._AnnotatedAlias (re-exported as typing_extensions._AnnotatedAlias):
        // a real __init__ storing __origin__/__metadata__, not a bare placeholder — pydantic v1's
        // own `convert_generics` (pydantic/typing.py) constructs one *directly*
        // (`_AnnotatedAlias(convert_generics(args[0]), args[1:])`) while recursively replacing bare
        // string type arguments with real ForwardRefs inside an `Annotated[...]` — found via
        // fastapi's real `openapi/models.py` reaching this path. Real CPython's version also merges
        // metadata when wrapping an already-`_AnnotatedAlias` origin (`Annotated[Annotated[X, a], b]`
        // flattens to one alias with combined metadata) — real behavior, not a simplification.
        ((PyClass)d["_AnnotatedAlias"]).Dict["__init__"] = new PyBuiltinFunction("_AnnotatedAlias.__init__", (_, a, _) =>
        {
            var inst = (PyInstance)a[0];
            object origin = a[1];
            var metadata = a[2] is PyTuple mt ? mt.Items : new[] { a[2] };
            if (origin is PyInstance originInst && originInst.Class == (PyClass)d["_AnnotatedAlias"])
            {
                var innerMeta = ((PyTuple)originInst.Dict["__metadata__"]).Items;
                metadata = innerMeta.Concat(metadata).ToArray();
                origin = originInst.Dict["__origin__"];
            }
            inst.Dict["__origin__"] = origin;
            inst.Dict["__metadata__"] = new PyTuple(metadata);
            // Real CPython: _AnnotatedAlias.__args__ is `(origin,)` — real code (pydantic v1's own
            // get_args: `tp.__args__ + tp.__metadata__`) concatenates the two tuples to rebuild the
            // full `(origin, *metadata)` shape `Annotated[...]` subscripting produced.
            inst.Dict["__args__"] = new PyTuple(new[] { origin });
            return PyNone.Instance;
        });
        // TYPE_CHECKING is False at runtime
        d["TYPE_CHECKING"] = false;
        // cast(t, v) → v ; overload → decorator identità
        d["cast"] = new PyBuiltinFunction("cast", (_, a, _) => a[1]);
        d["overload"] = new PyBuiltinFunction("overload", (_, a, _) => a[0]);
        d["final"] = new PyBuiltinFunction("final", (_, a, _) => a[0]);
        // override (PEP 698, 3.12+): real CPython sets __override__ = True and returns the function
        // unchanged — a static-checker marker with one real runtime side effect. Found via anyio's
        // real `from typing import override`.
        d["override"] = new PyBuiltinFunction("override", (_, a, _) =>
        {
            if (a[0] is PyFunction fn)
                fn.Attributes["__override__"] = true;
            return a[0];
        });
        // Real CPython: @runtime_checkable lets isinstance()/issubclass() do a *structural* check
        // against a Protocol class (does the object have every method the protocol declares?)
        // instead of the normal nominal class-hierarchy check. PySharp's `class X(Protocol): def
        // items(self) -> ...: ...` parses as an ordinary class, so without this the protocol class
        // has no real subclass relationship to anything — isinstance() would always say False.
        // Tags the class with its own directly-declared method names for Builtins.IsInstance to
        // check structurally. Found via real requests' own `_types.py`
        // (`@runtime_checkable class SupportsItems(Protocol[...]): def items(self)...`), used by
        // `requests.utils.to_key_val_list`'s `isinstance(value, SupportsItems)` to decide whether to
        // call `.items()` or iterate the value directly as (key, value) pairs — reachable from
        // `import requests`. Scoped to PyInstance targets (real Python-defined classes); a raw
        // builtin value (e.g. a literal dict) structurally satisfying a Protocol isn't checked here,
        // since nothing reachable needs that.
        d["runtime_checkable"] = new PyBuiltinFunction("runtime_checkable", (_, a, _) =>
        {
            if (a[0] is PyClass protoCls)
            {
                var names = protoCls.Dict.Entries
                    .Where(e => e.Key is string s && !s.StartsWith("__"))
                    .Select(e => e.Key)
                    .ToList();
                protoCls.Dict["__protocol_attrs__"] = new PyList(names);
            }
            return a[0];
        });
        d["no_type_check"] = new PyBuiltinFunction("no_type_check", (_, a, _) => a[0]);
        // Type-checker-only marker (no runtime effect): a decorator *factory* — the call itself
        // (with whatever eq_default/order_default/etc. kwargs) returns an identity decorator.
        d["dataclass_transform"] = new PyBuiltinFunction("dataclass_transform", (_, _, _) =>
            new PyBuiltinFunction("dataclass_transform.<locals>.decorator", (_, a2, _) => a2[0]));
        d["TypeVar"] = new PyBuiltinFunction("TypeVar", (_, a, _) => GenericAliasModule.MakeTypeVarLike((string)a[0]));
        d["ParamSpec"] = new PyBuiltinFunction("ParamSpec", (_, a, _) => GenericAliasModule.MakeTypeVarLike((string)a[0]));
        d["TypeVarTuple"] = new PyBuiltinFunction("TypeVarTuple", (_, a, _) => GenericAliasModule.MakeTypeVarLike((string)a[0]));
        d["NewType"] = new PyBuiltinFunction("NewType", (_, a, _) => a[1]);
        // Real CPython caches generic-alias construction with this; a passthrough is correct,
        // just uncached (no scenario here depends on the caching itself, only on the name existing
        // and behaving as a decorator).
        d["_tp_cache"] = new PyBuiltinFunction("_tp_cache", (_, a, _) => a[0]);
        // Real CPython resolves ForwardRef/string annotations against the given namespaces here.
        // PySharp evaluates annotations eagerly already (not deferred strings), so by the time
        // anything reaches _eval_type it's already a real object — a passthrough is correct for
        // that case. A genuine ForwardRef built from a source string would need eval() to resolve,
        // which PySharp's eval() doesn't support yet (raises NotImplementedError) — not attempted
        // here since nothing has hit that path in a real run.
        d["_eval_type"] = new PyBuiltinFunction("_eval_type", (_, a, _) => a[0]);
        // Real behavior (not a stub): merges __annotations__ across the whole MRO (base classes
        // first, so subclasses override), same as CPython. PySharp evaluates annotation
        // expressions eagerly already (see __annotations__ in Interp.cs), so there's no forward-ref
        // resolution to do here — this is just the merge-and-normalize-None-to-NoneType part.
        interp.RunModule(
            Parsing.Parser.Parse(
                "def get_type_hints(obj, globalns=None, localns=None, include_extras=False):\n"
                + "    hints = {}\n"
                + "    mro = getattr(obj, '__mro__', None)\n"
                + "    if mro is not None:\n"
                + "        for base in reversed(mro):\n"
                + "            hints.update(getattr(base, '__annotations__', {}))\n"
                + "    else:\n"
                + "        hints.update(getattr(obj, '__annotations__', {}))\n"
                + "    return {k: (type(None) if v is None else v) for k, v in hints.items()}\n"),
            m);
        // Real CPython validates `arg` looks like a type hint and raises TypeError if not; no
        // scenario here has needed that validation, so this is a passthrough. It has to be a real
        // *Python* function (not a PyBuiltinFunction) because typing_extensions inspects its actual
        // signature as a version probe: `"module" in inspect.signature(_type_check).parameters` —
        // parsed and run into this module the same way a real .py file would define it.
        interp.RunModule(
            Parsing.Parser.Parse(
                "def _type_check(arg, msg, is_argument=True, module=None, *, allow_special_forms=False):\n"
                + "    return arg\n"),
            m);
        // Real behavior, ported from CPython (not a stub): _SpecialForm wraps a `getitem` function
        // (the body of a `@_SpecialForm def X(self, parameters): ...`-decorated special form like
        // Literal/ClassVar/Final) and delegates subscription to it. A real Python class, like
        // _type_check above, since typing_extensions subclasses it for real (_ExtensionsSpecialForm)
        // and instantiates it via the decorator pattern, which needs real __init__/__getitem__.
        interp.RunModule(
            Parsing.Parser.Parse(
                "class _SpecialForm:\n"
                + "    def __init__(self, getitem):\n"
                + "        self._getitem = getitem\n"
                + "        self._name = getitem.__name__\n"
                + "    def __repr__(self):\n"
                + "        return 'typing.' + self._name\n"
                + "    def __call__(self, *args, **kwds):\n"
                + "        raise TypeError('Cannot instantiate ' + repr(self))\n"
                + "    def __getitem__(self, parameters):\n"
                + "        return self._getitem(self, parameters)\n"
                + "    def __mro_entries__(self, bases):\n"
                + "        raise TypeError('Cannot subclass ' + repr(self))\n"),
            m);
        d["EXCLUDED_ATTRIBUTES"] = new PySet(new object[]
        {
            "__abstractmethods__", "__annotations__", "__dict__", "__doc__", "__init__",
            "__module__", "__new__", "__slots__", "__subclasshook__", "__weakref__",
            "__class_getitem__",
        });
        // Real CPython constant: names collections.namedtuple (which typing.NamedTuple reuses)
        // refuses as field names, since they'd collide with the tuple's own machinery.
        d["_prohibited"] = new PySet(new object[]
        {
            "__new__", "__init__", "__slots__", "__getnewargs__",
            "_fields", "_field_defaults", "_field_types", "_make", "_replace", "_asdict", "_source",
        });
        d["_overload_dummy"] = new PyBuiltinFunction("_overload_dummy", (_, _, _) =>
            throw PyErr.NotImplementedError(
                "You should not call an overloaded function. A series of @overload-decorated " +
                "functions outside a stub module should always be followed by an implementation."));

        // Real generic-alias tracking (List[int] etc. -> an object with __origin__/__args__, not a
        // no-op) — see GenericAliasModule. Map the container aliases to their real runtime
        // counterpart so `get_origin(List[int]) is list`, matching CPython; unmapped names (Union,
        // arbitrary user generics via Generic[T]) default to origin = the class itself, also correct.
        var b = interp.BuiltinsModule.Dict;
        GenericAliasModule.MapOrigin((PyClass)d["List"], b["list"]);
        GenericAliasModule.MapOrigin((PyClass)d["Dict"], b["dict"]);
        GenericAliasModule.MapOrigin((PyClass)d["Tuple"], b["tuple"]);
        GenericAliasModule.MapOrigin((PyClass)d["Set"], b["set"]);
        GenericAliasModule.MapOrigin((PyClass)d["FrozenSet"], b["frozenset"]);
        GenericAliasModule.MapOrigin((PyClass)d["Type"], b["type"]);
        // Optional[X] is really Union[X, NoneType]: same origin as Union, and NoneType appended
        // to the args CPython would report.
        GenericAliasModule.MapOrigin((PyClass)d["Optional"], d["Union"]);
        GenericAliasModule.MapArgsTransform((PyClass)d["Optional"],
            args => args.Append((object)NoneTypeClass).ToArray());

        // Real CPython's typing.Match/typing.Pattern are (deprecated) generic aliases over
        // re.Match/re.Pattern, e.g. `Pattern[str]` used in pydantic's networks.py regex helpers.
        GenericAliasModule.MapOrigin((PyClass)d["Match"], ReModule.MatchClass);
        GenericAliasModule.MapOrigin((PyClass)d["Pattern"], ReModule.PatternClass);

        d["get_origin"] = new PyBuiltinFunction("get_origin", (_, a, _) => GenericAliasModule.GetOrigin(a[0]));
        d["get_args"] = new PyBuiltinFunction("get_args", (_, a, _) => GenericAliasModule.GetArgs(a[0]));

        return m;
    }

    /// <summary>type(None) — a singleton so callers can compare by identity, matching CPython.</summary>
    public static readonly PyClass NoneTypeClass = new("NoneType", new List<PyClass>());
    /// <summary>The real class behind `X | Y` (PEP 604) — see Interp.cs's BinaryOp "|" handling,
    /// which builds a real GenericAliasModule alias with this as `__origin__`, not a no-op/crash.</summary>
    public static readonly PyClass UnionTypeClass = new("UnionType", new List<PyClass>());

    /// <summary>Minimal types module: just the names real-world scripts have needed so far.</summary>
    public static PyModule CreateTypes()
    {
        var m = new PyModule("types");
        var d = m.Dict;
        foreach (var name in new[]
        {
            "TracebackType", "FunctionType", "GeneratorType",
            "MethodType", "BuiltinFunctionType", "LambdaType", "CodeType",
            "FrameType", "CellType", "CoroutineType", "AsyncGeneratorType", "MappingProxyType",
        })
            d[name] = new PyClass(name, new List<PyClass>());
        // Real CPython `types.ModuleType(name, doc=None)`: a genuine constructor (not a blank
        // marker like the other types above) — sets `__name__`/`__doc__` on the instance. Found via
        // real `six`'s own `_SixMetaPathImporter` helper classes (`class Module_six_moves_urllib
        // (types.ModuleType): ...`, instantiated directly as `Module_six_moves_urllib(__name__ +
        // ".moves.urllib")` with no `__init__` of their own — real CPython's inherited real
        // `ModuleType.__init__` is what actually accepts that name argument), reachable once
        // installed as pg8000's own transitive dependency (ORM_PLAN.md).
        var moduleTypeClass = new PyClass("ModuleType", new List<PyClass>());
        moduleTypeClass.Dict["__init__"] = new PyBuiltinFunction("ModuleType.__init__", (_, a, _) =>
        {
            var inst = (PyInstance)a[0];
            inst.Dict["__name__"] = a.Length > 1 ? a[1] : PyNone.Instance;
            inst.Dict["__doc__"] = a.Length > 2 ? a[2] : PyNone.Instance;
            return PyNone.Instance;
        });
        moduleTypeClass.Dict["__repr__"] = new PyBuiltinFunction("ModuleType.__repr__", (_, a, _) =>
            $"<module '{((PyInstance)a[0]).Dict["__name__"]}'>");
        d["ModuleType"] = moduleTypeClass;
        d["UnionType"] = UnionTypeClass;
        d["NoneType"] = NoneTypeClass;
        // The real class behind List[int]/Dict[str, int]/etc. (see GenericAliasModule) — not a
        // bare placeholder, so isinstance(List[int], types.GenericAlias) is correct too, matching
        // real code that checks `isinstance(tp, (typing._GenericAlias, types.GenericAlias, ...))`.
        d["GenericAlias"] = GenericAliasModule.GenericAliasClass;
        // Real behavior: builds a class dynamically the same way `class Name(bases): body` would,
        // but from data instead of syntax — pydantic's `conlist`/`conset`/`confrozenset` use it to
        // attach per-call constraint attributes (`min_items` etc.) to a fresh subclass. `kwds` (the
        // 3rd positional arg, e.g. metaclass kwargs) is accepted but unused, matching how PySharp
        // already ignores custom metaclasses everywhere else (see ExecClassDef).
        d["new_class"] = new PyBuiltinFunction("new_class", (interp, a, _) =>
        {
            string name = (string)a[0];
            var basesObj = a.Length > 1 ? a[1] : PyTuple.Empty;
            var ns = new PyDict();
            if (a.Length > 3 && a[3] is not PyNone)
                interp.Call(a[3], new object[] { ns });
            return Runtime.TypeConstructorMethods.BuildClass(name, basesObj, ns);
        });
        // Real behavior: resolves any non-class base via __mro_entries__ (same CPython protocol
        // ExecClassDef uses for `class Foo(Generic[T]):` etc.), returning the SAME tuple object
        // when nothing needed resolving — callers (e.g. pydantic's create_model) rely on that
        // identity to detect whether __orig_bases__ needs recording.
        d["resolve_bases"] = new PyBuiltinFunction("resolve_bases", (interp, a, _) =>
        {
            var bases = (PyTuple)a[0];
            List<object>? resolved = null;
            for (int i = 0; i < bases.Items.Length; i++)
            {
                if (bases.Items[i] is PyInstance inst && inst.Class.TryLookup("__mro_entries__", out var mro))
                {
                    resolved ??= bases.Items.Take(i).ToList();
                    var entries = interp.Call(mro, new object[] { inst, bases });
                    resolved.AddRange(((PyTuple)entries).Items);
                }
                else
                {
                    resolved?.Add(bases.Items[i]);
                }
            }
            return resolved is null ? bases : new PyTuple(resolved.ToArray());
        });
        // Real behavior (simplified): PySharp doesn't support custom metaclasses (see ExecClassDef),
        // so the "metaclass" is always effectively `type` — this returns a fresh empty namespace and
        // the kwds dict with 'metaclass' popped, matching real prepare_class's shape for callers
        // that just do `meta(name, bases, namespace, **kwds)` afterward.
        d["prepare_class"] = new PyBuiltinFunction("prepare_class", (interp, a, kwargs) =>
        {
            var kwds = new PyDict();
            if (kwargs is not null)
                foreach (var kv in kwargs)
                    if (kv.Key != "metaclass")
                        kwds[kv.Key] = kv.Value;
            return new PyTuple(new object[] { interp.BuiltinsModule.Dict["type"], new PyDict(), kwds });
        });
        return m;
    }

    /// <summary>Minimal dataclasses stub: @dataclass generates __init__ from the annotated fields with defaults.</summary>
    public static PyModule CreateDataclasses()
    {
        var m = new PyModule("dataclasses");
        var d = m.Dict;

        // field(default=..., default_factory=..., init=..., repr=..., compare=...) returns a marker that
        // ApplyDataclass consumes (a bare field() with no default means "no default", as in CPython).
        d["field"] = new PyBuiltinFunction("field", (interp, _, kwargs) =>
        {
            var f = new DataclassField();
            if (kwargs is not null)
            {
                if (kwargs.TryGetValue("default", out var def)) { f.HasDefault = true; f.Default = def; }
                if (kwargs.TryGetValue("default_factory", out var fac)) f.Factory = fac;
                if (f.HasDefault && f.Factory is not null)
                    throw PyErr.ValueError("cannot specify both default and default_factory");
                if (kwargs.TryGetValue("init", out var init)) f.Init = PyOps.Truthy(interp, init);
                if (kwargs.TryGetValue("repr", out var rep)) f.Repr = PyOps.Truthy(interp, rep);
                if (kwargs.TryGetValue("compare", out var cmp)) f.Compare = PyOps.Truthy(interp, cmp);
            }
            return f;
        });

        d["dataclass"] = new PyBuiltinFunction("dataclass", (interp, a, kwargs) =>
        {
            // usable both as @dataclass and @dataclass(...)
            if (a.Length == 1 && a[0] is PyClass cls)
                return ApplyDataclass(interp, cls, null);
            var deferredKwargs = kwargs;
            return new PyBuiltinFunction("dataclass_deco",
                (interp2, b, _) => ApplyDataclass(interp2, (PyClass)b[0], deferredKwargs));
        });

        // asdict/astuple recurse into nested dataclasses, lists, tuples and dicts, as CPython does.
        d["asdict"] = new PyBuiltinFunction("asdict", (interp, a, _) =>
            DataclassFieldNames(a[0]) is not null
                ? DataclassToPlain(interp, a[0], asDict: true)
                : throw PyErr.TypeError("asdict() should be called on dataclass instances"));
        d["astuple"] = new PyBuiltinFunction("astuple", (interp, a, _) =>
            DataclassFieldNames(a[0]) is not null
                ? DataclassToPlain(interp, a[0], asDict: false)
                : throw PyErr.TypeError("astuple() should be called on dataclass instances"));

        // replace(obj, **changes): a new instance built through the class's own __init__, so frozen
        // dataclasses work and __post_init__ runs again. init=False fields cannot be changed.
        d["replace"] = new PyBuiltinFunction("replace", (interp, a, kwargs) =>
        {
            if (a.Length != 1 || a[0] is not PyInstance inst || DataclassFieldNames(inst) is not { } names)
                throw PyErr.TypeError("replace() should be called on dataclass instances");
            var initOnly = DataclassInitFields(inst.Class);
            var args = new Dictionary<string, object>();
            foreach (var name in names)
            {
                bool takesInit = initOnly.Contains(name);
                if (kwargs is not null && kwargs.TryGetValue(name, out var nv))
                {
                    if (!takesInit)
                        throw PyErr.ValueError($"field {name} is declared with init=False, it cannot be specified with replace()");
                    args[name] = nv;
                }
                else if (takesInit)
                    args[name] = inst.Dict.TryGet(name, out var cur) ? cur : PyNone.Instance;
            }
            if (kwargs is not null)
                foreach (var k in kwargs.Keys)
                    if (!names.Contains(k))
                        throw PyErr.TypeError($"__init__() got an unexpected keyword argument '{k}'");
            return interp.Call(inst.Class, Array.Empty<object>(), args);
        });

        d["dataclass"] = new PyBuiltinFunction("dataclass", (interp, a, kwargs) =>
        {
            // usable both as @dataclass and @dataclass(...)
            if (a.Length == 1 && a[0] is PyClass cls)
                return ApplyDataclass(interp, cls, null);
            var deferredKwargs = kwargs;
            return new PyBuiltinFunction("dataclass_deco",
                (interp2, b, _) => ApplyDataclass(interp2, (PyClass)b[0], deferredKwargs));
        });

        // asdict/astuple recurse into nested dataclasses, lists, tuples and dicts, as CPython does.
        d["asdict"] = new PyBuiltinFunction("asdict", (interp, a, _) =>
            DataclassFieldNames(a[0]) is not null
                ? DataclassToPlain(interp, a[0], asDict: true)
                : throw PyErr.TypeError("asdict() should be called on dataclass instances"));
        d["astuple"] = new PyBuiltinFunction("astuple", (interp, a, _) =>
            DataclassFieldNames(a[0]) is not null
                ? DataclassToPlain(interp, a[0], asDict: false)
                : throw PyErr.TypeError("astuple() should be called on dataclass instances"));

        // replace(obj, **changes): a new instance built through the class's own __init__, so frozen
        // dataclasses work and __post_init__ runs again. init=False fields cannot be changed.
        d["replace"] = new PyBuiltinFunction("replace", (interp, a, kwargs) =>
        {
            if (a.Length != 1 || a[0] is not PyInstance inst || DataclassFieldNames(inst) is not { } names)
                throw PyErr.TypeError("replace() should be called on dataclass instances");
            var initOnly = DataclassInitFields(inst.Class);
            var args = new Dictionary<string, object>();
            foreach (var name in names)
            {
                bool takesInit = initOnly.Contains(name);
                if (kwargs is not null && kwargs.TryGetValue(name, out var nv))
                {
                    if (!takesInit)
                        throw PyErr.ValueError($"field {name} is declared with init=False, it cannot be specified with replace()");
                    args[name] = nv;
                }
                else if (takesInit)
                    args[name] = inst.Dict.TryGet(name, out var cur) ? cur : PyNone.Instance;
            }
            if (kwargs is not null)
                foreach (var k in kwargs.Keys)
                    if (!names.Contains(k))
                        throw PyErr.TypeError($"__init__() got an unexpected keyword argument '{k}'");
            return interp.Call(inst.Class, Array.Empty<object>(), args);
        });

        // fields(obj_or_class): objects with .name, .default, .init, .repr, .compare, in declaration order.
        d["fields"] = new PyBuiltinFunction("fields", (interp, a, _) =>
        {
            var cls = a[0] as PyClass ?? (a[0] as PyInstance)?.Class;
            if (cls is null || !cls.TryLookup("__dataclass_fields__", out var fo) || fo is not PyDict fd)
                throw PyErr.TypeError("must be called with a dataclass type or instance");
            var items = new List<object>();
            foreach (var v in fd.Values) items.Add(v);
            return new PyTuple(items.ToArray());
        });

        // Real check (not a stub): mirrors CPython's own `hasattr(cls, '__dataclass_fields__')`
        // test — true for both a decorated class and an instance of one.
        d["is_dataclass"] = new PyBuiltinFunction("is_dataclass", (_, a, _) =>
        {
            var cls = a[0] as PyClass ?? (a[0] as PyInstance)?.Class;
            return cls is not null && cls.TryLookup("__dataclass_fields__", out _);
        });

        return m;
    }

    /// <summary>
    /// Generates __init__/__repr__/__eq__ (and, if frozen, a __setattr__ guard) from the class's
    /// annotated fields — walking the MRO base-to-derived so a subclass that adds no fields of its
    /// own (like aiomqtt's `Topic(Wildcard)`) still inherits its base's fields. Does not override
    /// a method the class already defines itself. Calls __post_init__ if present, matching CPython.
    /// </summary>
    private static PyClass ApplyDataclass(Interp interp, PyClass cls, Dictionary<string, object>? kwargs)
    {
        var fields = new List<string>();
        var specs = new Dictionary<string, DataclassField>();
        for (int i = cls.Mro.Count - 1; i >= 0; i--)
        {
            if (!cls.Mro[i].Dict.TryGet("__annotations__", out var lvlAnnObj) || lvlAnnObj is not PyDict lvlAnn)
                continue;
            foreach (var key in lvlAnn.Keys.OfType<string>())
            {
                if (!fields.Contains(key))
                    fields.Add(key);
                if (cls.Mro[i].Dict.TryGet(key, out var def))
                {
                    // field(...) markers carry the default; a plain class attribute is a plain default.
                    var spec = def as DataclassField ?? new DataclassField { HasDefault = true, Default = def };
                    specs[key] = spec;
                    if (def is DataclassField)
                    {
                        // CPython leaves the default (or nothing, for a factory) as the class attribute.
                        if (spec.HasDefault) cls.Mro[i].Dict[key] = spec.Default!;
                        else cls.Mro[i].Dict.Remove(key);
                    }
                }
                else
                    specs.Remove(key); // redeclared without a default in a subclass
            }
        }
        // Real dataclasses mark a decorated class with this (checked by dataclasses.is_dataclass);
        // the values are the field names (full Field objects are not built).
        var dataclassFields = new PyDict();
        foreach (var f in fields)
            dataclassFields[f] = f;
        cls.Dict["__dataclass_fields__"] = dataclassFields;
        var initFields = new PyList();
        foreach (var f in fields)
            if (!specs.TryGetValue(f, out var sp) || sp.Init) initFields.Items.Add(f);
        cls.Dict["__dataclass_init_fields__"] = initFields;

        if (fields.Count == 0)
            return cls; // nothing to generate (e.g. a dataclass with only methods)

        if (!cls.Dict.TryGet("__init__", out _))
        {
            cls.Dict["__init__"] = new PyBuiltinFunction($"{cls.Name}.__init__", (interp2, a, callKwargs) =>
            {
                var inst = (PyInstance)a[0];
                int positional = 1;
                foreach (var name in fields)
                {
                    specs.TryGetValue(name, out var spec);
                    bool takesInit = spec is null || spec.Init;
                    if (takesInit && positional < a.Length)
                        inst.Dict[name] = a[positional++];
                    else if (takesInit && callKwargs is not null && callKwargs.TryGetValue(name, out var kv))
                        inst.Dict[name] = kv;
                    else if (spec is not null && spec.HasDefault)
                        inst.Dict[name] = spec.Default!;
                    else if (spec is not null && spec.Factory is not null)
                        inst.Dict[name] = interp2.Call(spec.Factory, Array.Empty<object>());
                    else if (takesInit)
                        throw PyErr.TypeError(
                            $"{cls.Name}.__init__() missing required positional argument: '{name}'");
                    // init=False without a default: the attribute stays unset until __post_init__ or later code sets it.
                }
                if (cls.TryLookup("__post_init__", out var postInit))
                    interp2.Call(postInit, new object[] { inst });
                return PyNone.Instance;
            });
        }

        if (!cls.Dict.TryGet("__repr__", out _))
        {
            cls.Dict["__repr__"] = new PyBuiltinFunction($"{cls.Name}.__repr__", (interp2, a, _) =>
            {
                var inst = (PyInstance)a[0];
                string body = string.Join(", ", fields.Select(f =>
                    $"{f}={PyOps.Repr(interp2, inst.Dict.TryGet(f, out var v) ? v : PyNone.Instance)}"));
                return $"{cls.Name}({body})";
            });
        }

        if (!cls.Dict.TryGet("__eq__", out _))
        {
            cls.Dict["__eq__"] = new PyBuiltinFunction($"{cls.Name}.__eq__", (interp2, a, _) =>
            {
                if (a[1] is not PyInstance other || other.Class != cls)
                    return PyNotImplemented.Instance;
                var self = (PyInstance)a[0];
                return fields.All(f => interp2.RichEquals(
                    self.Dict.TryGet(f, out var v1) ? v1 : PyNone.Instance,
                    other.Dict.TryGet(f, out var v2) ? v2 : PyNone.Instance));
            });
        }

        bool frozen = kwargs is not null && kwargs.TryGetValue("frozen", out var fz) && PyOps.Truthy(interp, fz);
        bool unsafeHash = kwargs is not null && kwargs.TryGetValue("unsafe_hash", out var uh) && PyOps.Truthy(interp, uh);
        // frozen=True (with eq, the default) or unsafe_hash=True: hash the tuple of the fields, so equal instances are the same dict key.
        if ((frozen || unsafeHash) && !cls.Dict.TryGet("__hash__", out _))
        {
            cls.Dict["__hash__"] = new PyBuiltinFunction($"{cls.Name}.__hash__", (interp2, a, _) =>
            {
                var self = (PyInstance)a[0];
                var vals = fields.Select(f => self.Dict.TryGet(f, out var v) ? v : PyNone.Instance).ToArray();
                return new BigInteger(PyOps.PyHash(new PyTuple(vals)));
            });
        }
        if (frozen && !cls.Dict.TryGet("__setattr__", out _))
        {
            cls.Dict["__setattr__"] = new PyBuiltinFunction($"{cls.Name}.__setattr__", (_, a, _) =>
            {
                var inst = (PyInstance)a[0];
                string name = (string)a[1];
                if (inst.Dict.TryGet(name, out _))
                    throw PyErr.TypeError($"cannot assign to field '{name}' (frozen dataclass)");
                inst.Dict[name] = a[2];
                return PyNone.Instance;
            });
        }

        return cls;
    }

    private sealed class DataclassField
    {
        public bool HasDefault;
        public object? Default;
        public object? Factory;
        public bool Init = true, Repr = true, Compare = true;
    }

    private static List<string>? DataclassFieldNames(object o)
    {
        var cls = o as PyClass ?? (o as PyInstance)?.Class;
        if (cls is null || !cls.TryLookup("__dataclass_fields__", out var fo) || fo is not PyDict fd) return null;
        return fd.Keys.OfType<string>().ToList();
    }

    private static HashSet<string> DataclassInitFields(PyClass cls)
        => cls.TryLookup("__dataclass_init_fields__", out var o) && o is PyList l
            ? l.Items.OfType<string>().ToHashSet()
            : new HashSet<string>();

    private static object DataclassToPlain(Interp interp, object o, bool asDict)
    {
        StackGuard.Check();
        if (o is PyInstance inst && DataclassFieldNames(inst) is { } names)
        {
            if (asDict)
            {
                var d = new PyDict();
                foreach (var n in names)
                    d[n] = DataclassToPlain(interp, inst.Dict.TryGet(n, out var v) ? v : PyNone.Instance, true);
                return d;
            }
            return new PyTuple(names.Select(n => DataclassToPlain(interp, inst.Dict.TryGet(n, out var v) ? v : PyNone.Instance, false)).ToArray());
        }
        return o switch
        {
            PyList l => new PyList(l.Items.Select(x => DataclassToPlain(interp, x, asDict)).ToList()),
            PyTuple t => new PyTuple(t.Items.Select(x => DataclassToPlain(interp, x, asDict)).ToArray()),
            PyDict dd => CopyDictPlain(interp, dd, asDict),
            _ => o,
        };
    }

    private static PyDict CopyDictPlain(Interp interp, PyDict src, bool asDict)
    {
        var d = new PyDict();
        foreach (var e in src.Entries) d[e.Key] = DataclassToPlain(interp, e.Value, asDict);
        return d;
    }

    public static PyModule CreateCopy()
    {
        var m = new PyModule("copy");
        m.Dict["copy"] = new PyBuiltinFunction("copy", (_, a, _) => a[0] switch
        {
            PyList l => new PyList(l.Items),
            PyDict pd => pd.Copy(),
            PySet s => new PySet(s.Items),
            PyInstance inst => CopyInstance(inst),
            _ => a[0],
        });
        m.Dict["deepcopy"] = new PyBuiltinFunction("deepcopy", (interp, a, _) => DeepCopy(interp, a[0], new Dictionary<object, object>(ReferenceEqualityComparer.Instance)));
        return m;
    }

    private static PyInstance CopyInstance(PyInstance inst)
    {
        var copy = new PyInstance(inst.Class) { Native = inst.Native };
        foreach (var e in inst.Dict.Entries)
            copy.Dict[e.Key] = e.Value;
        // Real `__slots__` attributes live in separate storage (see PyInstance.Slots) — a shallow
        // copy must carry those over too, or a slots-only object (e.g. pydantic's real FieldInfo,
        // which has no `__dict__` at all) silently loses every one of its actual field values.
        if (inst.Slots is { } slots)
            foreach (var e in slots.Entries)
                copy.EnsureSlots()[e.Key] = e.Value;
        return copy;
    }

    private static object DeepCopy(Interp interp, object o, Dictionary<object, object> memo)
    {
        StackGuard.Check();
        interp.CheckDeadline();
        if (o is PyList or PyDict or PySet or PyInstance && memo.TryGetValue(o, out var done)) return memo[o];
        switch (o)
        {
            case PyList l:
            {
                var copy = new PyList();
                memo[o] = copy;
                foreach (var item in l.Items) copy.Items.Add(DeepCopy(interp, item, memo));
                return copy;
            }
            case PyTuple t: return new PyTuple(t.Items.Select(x => DeepCopy(interp, x, memo)).ToArray());
            case PySet s: return new PySet(s.Items.Select(x => DeepCopy(interp, x, memo)));
            case PyDict d:
            {
                var copy = new PyDict();
                memo[o] = copy;
                foreach (var e in d.Entries) copy[DeepCopy(interp, e.Key, memo)] = DeepCopy(interp, e.Value, memo);
                return copy;
            }
            case PyInstance inst:
            {
                // a class may define its own __deepcopy__(memo) (e.g. a native-backed tensor)
                if (interp.TryCallMethod(inst, "__deepcopy__", new object[] { new PyDict() }, out var custom) && custom is not PyNone)
                {
                    memo[o] = custom;
                    return custom;
                }
                var copy = new PyInstance(inst.Class) { Native = inst.Native };
                memo[o] = copy;
                foreach (var e in inst.Dict.Entries) copy.Dict[e.Key] = DeepCopy(interp, e.Value, memo);
                if (inst.Slots is { } slots)
                    foreach (var e in slots.Entries) copy.EnsureSlots()[e.Key] = DeepCopy(interp, e.Value, memo);
                return copy;
            }
            default: return o;
        }
    }
}
