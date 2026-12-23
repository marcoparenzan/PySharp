// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

using System.Numerics;
using PySharpLib.Runtime;

namespace PySharpLib.Modules;

/// <summary>collections: deque (used by paho for the packet queue), OrderedDict, defaultdict.</summary>
public static class CollectionsModule
{
    /// <summary>collections.Counter, as CPython's: a dict subclass whose missing keys count 0.</summary>
    public const string CounterSource = """
class Counter(dict):
    def __init__(self, iterable=None, **kwds):
        dict.__init__(self)
        self.update(iterable, **kwds)

    def __missing__(self, key):
        return 0

    def total(self):
        return sum(self.values())

    def most_common(self, n=None):
        items = sorted(self.items(), key=lambda kv: kv[1], reverse=True)
        return items if n is None else items[:n]

    def elements(self):
        for k, v in self.items():
            for _ in range(v):
                yield k

    def update(self, iterable=None, **kwds):
        if iterable is not None:
            if isinstance(iterable, dict):
                for k, v in iterable.items():
                    self[k] = self.get(k, 0) + v
            else:
                for k in iterable:
                    self[k] = self.get(k, 0) + 1
        for k, v in kwds.items():
            self[k] = self.get(k, 0) + v

    def subtract(self, iterable=None, **kwds):
        if iterable is not None:
            if isinstance(iterable, dict):
                for k, v in iterable.items():
                    self[k] = self.get(k, 0) - v
            else:
                for k in iterable:
                    self[k] = self.get(k, 0) - 1
        for k, v in kwds.items():
            self[k] = self.get(k, 0) - v

    def copy(self):
        return Counter(self)

    def __delitem__(self, key):
        if key in self:
            dict.__delitem__(self, key)

    def __add__(self, other):
        out = Counter()
        for k, v in self.items():
            n = v + other.get(k, 0)
            if n > 0:
                out[k] = n
        for k, v in other.items():
            if k not in self and v > 0:
                out[k] = v
        return out

    def __sub__(self, other):
        out = Counter()
        for k, v in self.items():
            n = v - other.get(k, 0)
            if n > 0:
                out[k] = n
        for k, v in other.items():
            if k not in self and v < 0:
                out[k] = -v
        return out

    def __repr__(self):
        if not self:
            return "Counter()"
        return "Counter({" + ", ".join("%r: %r" % kv for kv in self.most_common()) + "})"
""";

    public static PyModule Create(Interpretation.Interp interp)
    {
        var m = new PyModule("collections");
        var d = m.Dict;
        d["deque"] = BuildDequeClass();
        d["OrderedDict"] = new PyBuiltinFunction("OrderedDict", (interp, a, kwargs) =>
        {
            var dict = new PyDict();
            if (a.Length > 0)
            {
                if (a[0] is PyDict src)
                    dict.Update(src);
                else
                    foreach (var pair in PyOps.Iterate(interp, a[0]))
                    {
                        var kv = PyOps.Iterate(interp, pair).ToList();
                        dict[kv[0]] = kv[1];
                    }
            }
            if (kwargs is not null)
                foreach (var kv in kwargs)
                    dict[kv.Key] = kv.Value;
            return dict;
        });
        d["defaultdict"] = BuildDefaultDictClass();
        // Counter: a real dict subclass written in Python (CounterSource): missing keys count 0, most_common, update/subtract, arithmetic.
        d["Counter"] = ((PyModule)interp.ImportHook!(interp, "_pysharp_counter", 0, interp.BuiltinsModule)).Dict["Counter"];
        // ChainMap(*maps): real multi-map lookup, first map wins on key collisions. Simplification:
        // returns a merged snapshot rather than a live view over independently-mutable maps.
        d["ChainMap"] = new PyBuiltinFunction("ChainMap", (_, a, _) =>
        {
            var merged = new PyDict();
            for (int i = a.Length - 1; i >= 0; i--)
                if (a[i] is PyDict src)
                    merged.Update(src);
            return merged;
        });
        d["namedtuple"] = new PyBuiltinFunction("namedtuple", (interp, a, _) => BuildNamedTuple(interp, a));
        return m;
    }

    // ---------------------------------------------------------------- deque

    private static PyClass BuildDequeClass()
    {
        var cls = new PyClass("deque", new List<PyClass>());
        const string key = "__deque__";

        LinkedList<object> Q(object self) => (LinkedList<object>)((PyInstance)self).Dict[key];
        void Add(string name, BuiltinFn fn) => cls.Dict[name] = new PyBuiltinFunction($"deque.{name}", fn);

        Add("__init__", (interp, a, _) =>
        {
            var q = new LinkedList<object>();
            if (a.Length > 1 && a[1] is not PyNone)
                foreach (var x in PyOps.Iterate(interp, a[1]))
                    q.AddLast(x);
            ((PyInstance)a[0]).Dict[key] = q;
            return PyNone.Instance;
        });
        Add("append", (_, a, _) =>
        {
            Q(a[0]).AddLast(a[1]);
            return PyNone.Instance;
        });
        Add("appendleft", (_, a, _) =>
        {
            Q(a[0]).AddFirst(a[1]);
            return PyNone.Instance;
        });
        Add("pop", (_, a, _) =>
        {
            var q = Q(a[0]);
            if (q.Count == 0)
                throw PyErr.IndexError("pop from an empty deque");
            var v = q.Last!.Value;
            q.RemoveLast();
            return v;
        });
        Add("popleft", (_, a, _) =>
        {
            var q = Q(a[0]);
            if (q.Count == 0)
                throw PyErr.IndexError("pop from an empty deque");
            var v = q.First!.Value;
            q.RemoveFirst();
            return v;
        });
        Add("clear", (_, a, _) =>
        {
            Q(a[0]).Clear();
            return PyNone.Instance;
        });
        Add("extend", (interp, a, _) =>
        {
            foreach (var x in PyOps.Iterate(interp, a[1]))
                Q(a[0]).AddLast(x);
            return PyNone.Instance;
        });
        // Real CPython deque.extendleft(iterable): appends each element to the *left* end, one at a
        // time — the resulting order at the front is the reverse of `iterable` (found via real
        // sqlalchemy's own `sql/compiler.py` `Linting.lint()`, prepending an edges deque; reachable
        // once installed as the SQLAlchemy Postgres dialect, ORM_PLAN.md).
        Add("extendleft", (interp, a, _) =>
        {
            var q = Q(a[0]);
            foreach (var x in PyOps.Iterate(interp, a[1]))
                q.AddFirst(x);
            return PyNone.Instance;
        });
        Add("remove", (interp, a, _) =>
        {
            var q = Q(a[0]);
            for (var node = q.First; node is not null; node = node.Next)
            {
                if (interp.RichEquals(node.Value, a[1]))
                {
                    q.Remove(node);
                    return PyNone.Instance;
                }
            }
            throw PyErr.ValueError("deque.remove(x): x not in deque");
        });
        Add("__len__", (_, a, _) => new BigInteger(Q(a[0]).Count));
        Add("__iter__", (_, a, _) => new PyIterator(Q(a[0]).ToList().GetEnumerator()));
        Add("__contains__", (interp, a, _) => Q(a[0]).Any(x => interp.RichEquals(x, a[1])));
        Add("__bool__", (_, a, _) => Q(a[0]).Count > 0);
        Add("__repr__", (interp, a, _) =>
            $"deque([{string.Join(", ", Q(a[0]).Select(x => PyOps.Repr(interp, x)))}])");
        Add("__getitem__", (_, a, _) =>
        {
            var q = Q(a[0]);
            int i = PyOps.SeqIndex(a[1], q.Count, "deque");
            return q.ElementAt(i);
        });
        return cls;
    }

    // ---------------------------------------------------------------- defaultdict

    private static PyClass BuildDefaultDictClass()
    {
        var cls = new PyClass("defaultdict", new List<PyClass>());
        const string dataKey = "__data__";
        const string factoryKey = "default_factory";

        PyDict D(object self) => (PyDict)((PyInstance)self).Dict[dataKey];
        void Add(string name, BuiltinFn fn) => cls.Dict[name] = new PyBuiltinFunction($"defaultdict.{name}", fn);

        Add("__init__", (_, a, _) =>
        {
            var inst = (PyInstance)a[0];
            inst.Dict[dataKey] = new PyDict();
            inst.Dict[factoryKey] = a.Length > 1 ? a[1] : PyNone.Instance;
            return PyNone.Instance;
        });
        Add("__getitem__", (interp, a, _) =>
        {
            var d = D(a[0]);
            if (d.TryGet(a[1], out var v))
                return v;
            var factory = ((PyInstance)a[0]).Dict[factoryKey];
            if (factory is PyNone)
                throw PyErr.KeyError(a[1]);
            var value = interp.Call(factory, Array.Empty<object>());
            d[a[1]] = value;
            return value;
        });
        Add("__setitem__", (_, a, _) =>
        {
            D(a[0])[a[1]] = a[2];
            return PyNone.Instance;
        });
        Add("__delitem__", (_, a, _) =>
        {
            if (!D(a[0]).Remove(a[1]))
                throw PyErr.KeyError(a[1]);
            return PyNone.Instance;
        });
        Add("__contains__", (_, a, _) => D(a[0]).ContainsKey(a[1]));
        Add("__len__", (_, a, _) => new BigInteger(D(a[0]).Count));
        Add("__iter__", (_, a, _) => new PyIterator(D(a[0]).Keys.ToList().GetEnumerator()));
        Add("keys", (_, a, _) => new PyList(D(a[0]).Keys));
        Add("values", (_, a, _) => new PyList(D(a[0]).Values));
        Add("items", (_, a, _) =>
            new PyList(D(a[0]).Entries.Select(e => (object)new PyTuple(new[] { e.Key, e.Value }))));
        Add("get", (_, a, _) => D(a[0]).TryGet(a[1], out var v) ? v : a.Length > 2 ? a[2] : PyNone.Instance);
        Add("pop", (_, a, _) =>
        {
            var d = D(a[0]);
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
            var d = D(a[0]);
            var last = d.LastEntry ?? throw PyErr.KeyError("popitem(): dictionary is empty");
            d.Remove(last.Key);
            return new PyTuple(new[] { last.Key, last.Value });
        });
        Add("setdefault", (_, a, _) =>
        {
            var d = D(a[0]);
            if (d.TryGet(a[1], out var v))
                return v;
            var def = a.Length > 2 ? a[2] : PyNone.Instance;
            d[a[1]] = def;
            return def;
        });
        Add("update", (interp, a, kwargs) =>
        {
            var d = D(a[0]);
            if (a.Length > 1)
            {
                if (a[1] is PyDict other)
                    d.Update(other);
                else
                    foreach (var pair in PyOps.Iterate(interp, a[1]))
                    {
                        var kv = PyOps.Iterate(interp, pair).ToList();
                        if (kv.Count != 2)
                            throw PyErr.ValueError("dictionary update sequence element is not a pair");
                        d[kv[0]] = kv[1];
                    }
            }
            if (kwargs is not null)
                foreach (var pair in kwargs)
                    d[pair.Key] = pair.Value;
            return PyNone.Instance;
        });
        Add("clear", (_, a, _) =>
        {
            D(a[0]).Clear();
            return PyNone.Instance;
        });
        return cls;
    }

    // ---------------------------------------------------------------- namedtuple

    // Delegates to Interp.ConvertToNamedTuple (the same generator `class Foo(NamedTuple):`/
    // functional `typing.NamedTuple(...)` already use) rather than a second, hand-maintained
    // implementation — the two had already drifted (this one was missing `_asdict` entirely, and
    // both were missing `_replace`, found via real rfc3986's own `uri.py`:
    // `class URIReference(namedtuple("URIReference", misc.URI_COMPONENTS), URIMixin):`).
    // ConvertToNamedTuple only ever reads `__annotations__`'s *keys* (field names), never the
    // annotation values, so a plain `namedtuple(name, fields)` call (no real type info) can just
    // fill them with a placeholder.
    public static object BuildNamedTuple(Interpretation.Interp interp, object[] a)
    {
        string typeName = (string)a[0];
        List<string> fields = a[1] switch
        {
            string s => s.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries).ToList(),
            _ => PyOps.Iterate(interp, a[1]).Select(x => (string)x).ToList(),
        };

        var cls = new PyClass(typeName, new List<PyClass>());
        var ann = new PyDict();
        foreach (var f in fields)
            ann[f] = PyNone.Instance;
        cls.Dict["__annotations__"] = ann;
        interp.ConvertToNamedTuple(cls);
        return cls;
    }

    /// <summary>Real Mapping/MutableMapping mixin classes, shared by identity between
    /// `collections.abc` and `typing` (real CPython: `typing.Mapping`/`typing.MutableMapping` are
    /// the exact same classes as their `collections.abc` counterparts, just generic-subscriptable —
    /// found the hard way via real httpx's own `Headers(typing.MutableMapping[str, str])`
    /// (`_models.py`): it subclasses the `typing` spelling, not `collections.abc`'s, so these two
    /// modules must hand out the *same* class objects or a class built against one sees none of the
    /// other's mixin methods). Stateless (the mixin methods only ever touch the instance they're
    /// called on via `__getitem__`/`__setitem__`/`__delitem__`/iteration), so — unlike this
    /// project's other, script-varying shared state — one process-wide instance is safe, the same
    /// category as `EnumModule.EnumClass`/`GenericAliasModule.GenericAliasClass`.</summary>
    public static readonly PyClass MappingClass = BuildMappingClass();
    public static readonly PyClass MutableMappingClass = BuildMutableMappingClass(MappingClass);

    /// <summary>
    /// collections.abc: plain placeholder classes, like the equivalent names already stubbed in
    /// `typing` (see MiscModules.CreateTyping) — just need to exist and be importable/subclassable.
    /// No isinstance/subclass-hook duck-typing (e.g. isinstance({}, Mapping) is not True here) unless
    /// a real scenario needs it. Mapping/MutableMapping are the real, shared classes above instead.
    /// </summary>
    public static PyModule CreateAbc()
    {
        var m = new PyModule("collections.abc");
        var d = m.Dict;
        foreach (var name in new[]
        {
            "Callable", "Hashable", "Iterable", "Iterator", "Reversible", "Generator",
            "Sized", "Container", "Collection", "Set", "MutableSet",
            "MappingView", "KeysView", "ItemsView", "ValuesView",
            "Sequence", "MutableSequence", "ByteString", "Awaitable", "Coroutine",
            "AsyncIterable", "AsyncIterator", "AsyncGenerator", "Buffer",
        })
        {
            d[name] = new PyClass(name, new List<PyClass>());
        }
        d["Mapping"] = MappingClass;
        d["MutableMapping"] = MutableMappingClass;
        return m;
    }

    // Real Mapping mixin method: `get(key, default=None)` via `self[key]`, catching KeyError.
    // Found via starlette's real `Headers(Mapping[str, str])` (datastructures.py) — Headers
    // overrides __getitem__/keys/values/items/__contains__/__eq__ itself, but relies on this one
    // mixin method from the real ABC for `headers.get("content-type")`-style lookups
    // (responses.py's FileResponse, reached serving a real static asset).
    private static PyClass BuildMappingClass()
    {
        var mapping = new PyClass("Mapping", new List<PyClass>());
        mapping.Dict["get"] = new PyBuiltinFunction("Mapping.get", (interp, a, kwargs) =>
        {
            object? def = a.Length > 2 ? a[2] : kwargs is not null && kwargs.TryGetValue("default", out var d2) ? d2 : PyNone.Instance;
            try
            {
                return interp.GetItem(a[0], a[1]);
            }
            catch (PyRaise ex) when (ex.Value.Class.IsSubclassOf(PyErr.KeyErrorClass))
            {
                return def!;
            }
        });
        // Real Mapping mixin: __contains__/keys/items/values, all built on the subclass's own
        // __iter__ (yielding keys) + __getitem__ — real CPython returns lazy KeysView/ItemsView/
        // ValuesView objects here; this returns a materialized list instead (same simplification
        // already used elsewhere in this project, e.g. email.message.Message's own keys()/items()).
        // Found via real requests' own `structures.py` (`CaseInsensitiveDict(MutableMapping)`,
        // whose `.items()` is called directly by `requests.models.merge_setting`), reachable from
        // `import requests`.
        mapping.Dict["__contains__"] = new PyBuiltinFunction("Mapping.__contains__", (interp, a, _) =>
        {
            try
            {
                interp.GetItem(a[0], a[1]);
                return true;
            }
            catch (PyRaise ex) when (ex.Value.Class.IsSubclassOf(PyErr.KeyErrorClass))
            {
                return false;
            }
        });
        mapping.Dict["keys"] = new PyBuiltinFunction("Mapping.keys", (interp, a, _) =>
            new PyList(PyOps.Iterate(interp, a[0])));
        mapping.Dict["items"] = new PyBuiltinFunction("Mapping.items", (interp, a, _) =>
            new PyList(PyOps.Iterate(interp, a[0]).Select(k => (object)new PyTuple(new[] { k, interp.GetItem(a[0], k) }))));
        mapping.Dict["values"] = new PyBuiltinFunction("Mapping.values", (interp, a, _) =>
            new PyList(PyOps.Iterate(interp, a[0]).Select(k => interp.GetItem(a[0], k))));
        return mapping;
    }

    // Real MutableMapping.pop/popitem/setdefault/clear — CPython's own mixin algorithms, built on
    // __getitem__/__setitem__/__delitem__/iteration. Found via real httpx's own `Headers.update()`
    // (`_models.py`): overrides `update` itself but relies on the inherited mixin for
    // `self.pop(key)`.
    private static PyClass BuildMutableMappingClass(PyClass mapping)
    {
        // Real CPython: MutableMapping derives from Mapping (inheriting the same mixin methods) —
        // must be built with Mapping already in its bases at construction time, since PyClass
        // computes its MRO once in the constructor (mutating .Bases afterward wouldn't update it).
        var mutableMapping = new PyClass("MutableMapping", new List<PyClass> { mapping });

        object popMarker = new();
        mutableMapping.Dict["pop"] = new PyBuiltinFunction("MutableMapping.pop", (interp, a, kwargs) =>
        {
            object def = a.Length > 2 ? a[2] : kwargs is not null && kwargs.TryGetValue("default", out var d2) ? d2 : popMarker;
            object value;
            try
            {
                value = interp.GetItem(a[0], a[1]);
            }
            catch (PyRaise ex) when (ex.Value.Class.IsSubclassOf(PyErr.KeyErrorClass))
            {
                if (ReferenceEquals(def, popMarker))
                    throw;
                return def;
            }
            interp.DelItem(a[0], a[1]);
            return value;
        });
        // Real MutableMapping.popitem(): pops an arbitrary (the first, via iteration order) item.
        mutableMapping.Dict["popitem"] = new PyBuiltinFunction("MutableMapping.popitem", (interp, a, _) =>
        {
            object key;
            try
            {
                key = PyOps.Iterate(interp, a[0]).First();
            }
            catch (InvalidOperationException)
            {
                throw PyErr.KeyError("popitem(): dictionary is empty");
            }
            object value = interp.GetItem(a[0], key);
            interp.DelItem(a[0], key);
            return new PyTuple(new[] { key, value });
        });
        // Real MutableMapping.setdefault(key, default=None): returns the existing value, or sets
        // and returns `default` if the key is missing.
        mutableMapping.Dict["setdefault"] = new PyBuiltinFunction("MutableMapping.setdefault", (interp, a, kwargs) =>
        {
            object def = a.Length > 2 ? a[2] : kwargs is not null && kwargs.TryGetValue("default", out var d2) ? d2 : PyNone.Instance;
            try
            {
                return interp.GetItem(a[0], a[1]);
            }
            catch (PyRaise ex) when (ex.Value.Class.IsSubclassOf(PyErr.KeyErrorClass))
            {
                interp.SetItem(a[0], a[1], def);
                return def;
            }
        });
        // Real MutableMapping.update(other=(), **kwds): a real Mapping (or anything with a real
        // `keys()`) is applied key-by-key via __getitem__/__setitem__; anything else is iterated as
        // (key, value) pairs, matching real CPython's own algorithm. Found via real requests' own
        // `structures.py` (`CaseInsensitiveDict(MutableMapping)`, whose own `__init__` calls
        // `self.update(data, **kwargs)`, relying on this exact inherited mixin method), reachable
        // from `import requests`.
        mutableMapping.Dict["update"] = new PyBuiltinFunction("MutableMapping.update", (interp, a, kwargs) =>
        {
            if (a.Length > 1 && a[1] is not PyNone)
            {
                object other = a[1];
                if (other is PyDict pd)
                {
                    foreach (var e in pd.Entries)
                        interp.SetItem(a[0], e.Key, e.Value);
                }
                else if (interp.TryCallMethod(other, "keys", Array.Empty<object>(), out var keysResult))
                {
                    foreach (var k in PyOps.Iterate(interp, keysResult))
                        interp.SetItem(a[0], k, interp.GetItem(other, k));
                }
                else
                {
                    foreach (var pair in PyOps.Iterate(interp, other))
                    {
                        var kv = PyOps.Iterate(interp, pair).ToArray();
                        interp.SetItem(a[0], kv[0], kv[1]);
                    }
                }
            }
            if (kwargs is not null)
                foreach (var (k, v) in kwargs)
                    interp.SetItem(a[0], k, v);
            return PyNone.Instance;
        });
        // Real MutableMapping.clear(): repeatedly popitem() until empty.
        mutableMapping.Dict["clear"] = new PyBuiltinFunction("MutableMapping.clear", (interp, a, _) =>
        {
            while (true)
            {
                try
                {
                    interp.CallMethod(a[0], "popitem", Array.Empty<object>());
                }
                catch (PyRaise ex) when (ex.Value.Class.IsSubclassOf(PyErr.KeyErrorClass))
                {
                    return PyNone.Instance;
                }
            }
        });
        return mutableMapping;
    }
}
