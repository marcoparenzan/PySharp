// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

using PySharpLib.Importing;
using PySharpLib.Runtime;

namespace PySharpLib.Modules;

/// <summary>Registers all the stdlib modules implemented in C#.</summary>
public static class StdlibModules
{
    public static void RegisterAll(Importer importer)
    {
        ClrModule.Register(importer); // `import clr` + .NET namespaces (System...) as modules
        importer.RegisterBuiltin("__future__", _ =>
        {
            // stub: the future features are already the default behavior
            var m = new Runtime.PyModule("__future__");
            // Real CPython's full `__future__` feature list (all already the default behavior here,
            // so every name is just a real, importable marker object). `unicode_literals` found via
            // real python-dateutil's own `parser/_parser.py` (`from __future__ import
            // unicode_literals`), reachable once installed as pg8000's own dependency (ORM_PLAN.md).
            foreach (var feature in new[]
            {
                "nested_scopes", "generators", "division", "absolute_import", "with_statement",
                "print_function", "unicode_literals", "generator_stop", "annotations", "barry_as_FLUFL",
            })
                m.Dict[feature] = new Runtime.PyClass(feature, new List<PyClass>());
            return m;
        });
        importer.RegisterBuiltin("sys", interp => SysModule.Create(interp, importer));
        importer.RegisterBuiltin("time", _ => TimeModule.Create());
        importer.RegisterBuiltin("os", _ => OsModule.Create());
        importer.RegisterBuiltin("glob", _ => GlobModule.Create());
        importer.RegisterBuiltin("fnmatch", _ => FnmatchModule.Create());
        importer.RegisterBuiltin("shutil", _ => ShutilModule.Create());
        // xml.etree.ElementTree: .NET XmlReader tokenizer + Python Element/ElementTree (XmlEtreeModule).
        importer.RegisterBuiltin("_pysharp_xmlparse", _ => XmlEtreeModule.CreateParser());
        importer.RegisterSourceModule("xml", "", isPackage: true);
        importer.RegisterSourceModule("xml.etree", "", isPackage: true);
        importer.RegisterSourceModule("xml.etree.ElementTree", XmlEtreeModule.Source);
        // Real CPython: `os.path` is importable both as `os.path` (an attribute reached only after
        // `import os`) and as its own dotted module name (`import os.path` directly) — found via
        // real requests' own `certs.py`, reachable from `import requests`.
        importer.RegisterBuiltin("os.path", _ => (PyModule)OsModule.Create().Dict["path"]);
        importer.RegisterBuiltin("pathlib", _ => PathlibModule.Create());
        importer.RegisterBuiltin("errno", _ => MiscModules.CreateErrno());
        importer.RegisterBuiltin("platform", _ => MiscModules.CreatePlatform());
        importer.RegisterBuiltin("string", _ => MiscModules.CreateString());
        importer.RegisterBuiltin("uuid", _ => MiscModules.CreateUuid());
        importer.RegisterBuiltin("warnings", _ => MiscModules.CreateWarnings());
        importer.RegisterBuiltin("keyword", _ => MiscModules.CreateKeyword());
        importer.RegisterBuiltin("sysconfig", _ => MiscModules.CreateSysconfig());
        importer.RegisterBuiltin("typing", interp => MiscModules.CreateTyping(interp));
        importer.RegisterBuiltin("types", _ => MiscModules.CreateTypes());
        importer.RegisterBuiltin("dataclasses", _ => MiscModules.CreateDataclasses());
        importer.RegisterBuiltin("copy", _ => MiscModules.CreateCopy());
        importer.RegisterBuiltin("functools", interp => FunctoolsModule.Create(interp));
        importer.RegisterBuiltin("operator", _ => OperatorModule.Create());
        importer.RegisterBuiltin("struct", _ => StructModule.Create());
        importer.RegisterBuiltin("hashlib", _ => CryptoModules.CreateHashlib());
        importer.RegisterBuiltin("hmac", _ => CryptoModules.CreateHmac());
        importer.RegisterBuiltin("base64", _ => CryptoModules.CreateBase64());
        importer.RegisterBuiltin("binascii", _ => BinasciiModule.Create());
        importer.RegisterBuiltin("codecs", _ => CodecsModule.Create());
        importer.RegisterBuiltin("zlib", _ => ZlibModule.Create());
        importer.RegisterBuiltin("bisect", _ => BisectModule.Create());
        importer.RegisterBuiltin("unicodedata", _ => UnicodedataModule.Create());
        importer.RegisterBuiltin("netrc", _ => NetrcModule.Create());
        importer.RegisterBuiltin("atexit", _ => AtexitModule.Create());
        importer.RegisterBuiltin("importlib.resources", _ => ImportlibResourcesModule.Create());
        importer.RegisterBuiltin("urllib", _ => UrllibModule.Create());
        importer.RegisterBuiltin("urllib.parse", _ => UrllibModule.CreateParse());
        importer.RegisterBuiltin("urllib.request", _ => UrllibModule.CreateRequest());
        importer.RegisterBuiltin("json", _ => JsonModule.Create());
        importer.RegisterBuiltin("yaml", _ => YamlModule.Create());
        importer.RegisterBuiltin("itertools", _ => ItertoolsModule.Create());
        importer.RegisterBuiltin("weakref", _ => WeakrefModule.Create());
        importer.RegisterSourceModule("_pysharp_counter", CollectionsModule.CounterSource);
        importer.RegisterBuiltin("collections", interp => CollectionsModule.Create(interp));
        importer.RegisterBuiltin("collections.abc", _ => CollectionsModule.CreateAbc());
        importer.RegisterBuiltin("threading", _ => ThreadingModule.Create());
        importer.RegisterBuiltin("socket", interp => SocketModule.Create(interp));
        importer.RegisterBuiltin("ssl", _ => SslModule.Create());
        importer.RegisterBuiltin("select", _ => SelectModule.Create());
        importer.RegisterBuiltin("enum", _ => EnumModule.Create());
        importer.RegisterBuiltin("logging", _ => LoggingModule.Create());
        importer.RegisterBuiltin("ctypes", _ => CtypesModule.Create());
        importer.RegisterBuiltin("math", _ => MathModule.Create());
        importer.RegisterSourceModule("cmath", CMathModule.Source);
        importer.RegisterBuiltin("decimal", _ => DecimalModule.Create());
        importer.RegisterBuiltin("mathema", _ => MathemaModule.Create());
        importer.RegisterBuiltin("pysharp_signing", _ => SigningModule.Create());
        importer.RegisterBuiltin("datetime", _ => DateTimeModule.Create());
        importer.RegisterBuiltin("ipaddress", _ => IpAddressModule.Create());
        importer.RegisterBuiltin("re", _ => ReModule.Create());
        importer.RegisterBuiltin("colorsys", _ => ColorSysModule.Create());
        importer.RegisterBuiltin("shlex", _ => ShlexModule.Create());
        importer.RegisterBuiltin("contextvars", _ => ContextVarsModule.Create());
        importer.RegisterBuiltin("importlib", _ => ImportlibModule.Create(importer));
        importer.RegisterBuiltin("importlib.util", _ => ImportlibModule.CreateUtil(importer));
        importer.RegisterBuiltin("textwrap", _ => TextwrapModule.Create());
        importer.RegisterBuiltin("signal", interp => SignalModule.Create(interp));
        importer.RegisterBuiltin("concurrent", _ => ConcurrentModule.Create());
        importer.RegisterBuiltin("concurrent.futures", _ => ConcurrentModule.CreateFutures());
        importer.RegisterBuiltin("stat", _ => StatModule.Create());
        importer.RegisterBuiltin("subprocess", interp => SubprocessModule.Create(interp));
        importer.RegisterBuiltin("tempfile", _ => TempfileModule.Create());
        importer.RegisterBuiltin("http", interp => HttpModule.Create(interp));
        importer.RegisterBuiltin("http.client", _ => HttpModule.CreateClient());
        importer.RegisterBuiltin("http.cookies", interp => CookiesModule.Create(interp));
        importer.RegisterBuiltin("http.cookiejar", _ => HttpCookiejarModule.Create());
        importer.RegisterBuiltin("html", _ => HtmlModule.Create());
        importer.RegisterBuiltin("traceback", interp => TracebackModule.Create(interp));
        importer.RegisterBuiltin("email", _ => EmailModule.Create());
        importer.RegisterBuiltin("email.utils", _ => EmailModule.CreateUtils());
        importer.RegisterBuiltin("email.message", _ => EmailModule.CreateMessage());
        importer.RegisterBuiltin("email.errors", _ => EmailModule.CreateErrors());
        importer.RegisterBuiltin("mimetypes", _ => MimetypesModule.Create());
        importer.RegisterBuiltin("secrets", _ => SecretsModule.Create());
        importer.RegisterBuiltin("array", _ => ArrayModule.Create());
        importer.RegisterBuiltin("queue", _ => QueueModule.Create());
        importer.RegisterBuiltin("pickle", _ => PickleModule.Create());
        importer.RegisterBuiltin("io", _ => IoModule.Create());
        importer.RegisterBuiltin("asyncio", interp => AsyncioModule.Create(interp));
        importer.RegisterBuiltin("asyncio.base_events", _ => AsyncioModule.CreateBaseEvents());
        importer.RegisterBuiltin("contextlib", _ => ContextlibModule.Create());
        importer.RegisterBuiltin("abc", _ => AbcModule.Create());
        importer.RegisterBuiltin("inspect", _ => InspectModule.Create());
        // sqlite3/pyodbc/psycopg2 are no longer registered here: they now live in opt-in companion
        // assemblies (PySharp.Sqlite3/PySharp.Pyodbc/PySharp.Psycopg2) so this core library doesn't
        // force every embedder to carry Microsoft.Data.Sqlite/SqlClient/Npgsql. Call each package's
        // `*Registration.Register(importer)` explicitly if you need that database — see README.md.
        importer.RegisterBuiltin("random", _ => RandomModule.Create());
        importer.RegisterBuiltin("ast", _ => AstModule.Create());
        importer.RegisterBuiltin("numbers", _ => NumbersModule.Create());
        importer.RegisterBuiltin("heapq", _ => HeapqModule.Create());
        // numpy is no longer built in: it lives in the opt-in PySharp.Numpy companion (a binding over the
        // native NDSharp array library) — call `NumpyRegistration.Register(importer)` to enable it.
        importer.RegisterBuiltin("importlib.metadata", _ => ImportlibMetadataModule.Create(importer));
        importer.RegisterBuiltin("zipfile", _ => ZipfileModule.Create());
        importer.RegisterBuiltin("tarfile", _ => TarfileModule.Create());
        importer.RegisterBuiltin("calendar", _ => CalendarModule.Create());
        importer.RegisterBuiltin("encodings", _ => new PyModule("encodings"));
        importer.RegisterBuiltin("encodings.aliases", _ => EncodingsAliasesModule.Create());
        importer.RegisterBuiltin("encodings.idna", _ => EncodingsIdnaModule.Create());
        // `import builtins` gets the same module every name implicitly falls back to.
        importer.RegisterBuiltin("builtins", _ => importer.BuiltinsModule);
    }
}
