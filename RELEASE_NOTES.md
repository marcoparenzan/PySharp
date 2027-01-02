# Release Notes — PySharp

Versions follow the development milestones. Dates are completion dates.

---

## Unreleased — gaps found by the time series course

- `PySharp.Interpreter` 2.6.1-net11-preview.16, `PySharp.Numpy` 2.5.1-net11-preview.13, `PySharp.Matplotlib` 2.5.1-net11-preview.12.
- `np.r_`, `np.delete`, `datetime.strptime` (CPython's rules), `datetime.timetuple`, `slice.indices`; `__name__` of a class can be assigned.
- `plt.tight_layout()` works on figures that mix subplot grids (`NDSharp.Plot` 2.6.3-net11-preview.10).


## Unreleased — current FastAPI and anyio

- `PySharp.Interpreter` 2.6.1-net11-preview.15, `pysharp` 2.5.1-net11-preview.21, kernel 0.1.1-net11-preview.19, `PySharp.Electromagnetics` 0.1.0-net11-preview.4.
- **FastAPI 0.125.0** (the last release that accepts pydantic 1) with Starlette 0.50.0 and the current anyio, up from 0.99.1 and 0.27.0. FastAPI 0.126 and later need pydantic 2, whose core is written in Rust: PySharp cannot run it.
- **Language:** PEP 646, `tuple[*Ts]`, `x[a, *b]` and `*args: *Ts`; a `TypeVarTuple` can be unpacked.
- **Classes:** `type.__new__` keeps a real metaclass, class keywords such as `total=False` reach it, and a metaclass with `__call__ = dict` is honoured (typing_extensions' `TypedDict`).
- **Standard library:** `functools.cached_property`, `inspect.unwrap`, `bytes.lstrip` and `rstrip`, a `chars` argument for `bytes.strip` (it was ignored), `typing._eval_type` wraps the string arguments of `list[...]` and `dict[...]`.

## Unreleased — Python functions as .NET delegates

- `PySharp.Interpreter`: a Python callable passed where a delegate is expected is converted (P-26).

## Unreleased — electromagnetics module

- New `PySharp.Electromagnetics` 0.1.0-net11-preview.3 (`electromagnetics`), registered in the notebook kernel 0.1.1-net11-preview.18.
- Python functions can be passed as fields; `em.BoundaryValues.Relax` updates the grid in place.

## Unreleased — gaps found by the linear algebra course

Found while writing Python versions of its 247 lessons. Versions: `PySharp.Interpreter` 2.6.1-net11-preview.13, `PySharp.Numpy` 2.5.1-net11-preview.12, `PySharp.Matplotlib` 2.5.1-net11-preview.11, `PySharp.JupyterSharp.Kernel` 0.1.1-net11-preview.15, `pysharp` 2.5.1-net11-preview.19.

- **matplotlib:** `quiver` (2D and 3D), `fill`, a list of face colours in `Poly3DCollection`.
- **numpy:** `kron`, `vdot`, `tril`, `triu`, `vander`, `row_stack`; `linalg.matrix_power`, `qr`, `cholesky`, `cond`.
- **Fixed:** `linalg.eigh`, `eigvalsh` and `svd` of complex matrices gave wrong results.
- **Language:** float, int and bool have `.real` and `.imag`; float has `conjugate()`. Covered by `M14_Numpy/NumberPartsTests.cs`.

## Unreleased — modules for science notebooks

Found while writing PySharp versions of the 149 lessons of the electronics course. Covered by `M24_Science/ScienceModulesTests.cs`.

- **`scipy`** (new package `PySharp.Scipy`, written in Python): `integrate.solve_ivp` (Dormand-Prince), `quad`, `cumulative_trapezoid`; `optimize.brentq`, `fsolve`; `linalg.expm`; `signal.lfilter` and `signal.windows` (`hann`, `hamming`, `blackman`). This is a small subset of SciPy.
- **`circuits`** (new package `PySharp.Circuits`): `schematic`, `circuit_dc`, `circuit_ac`, `circuit_tran` over MathemaSharp.Circuits and PlotSharp.
- **`cmath`** added.
- **numpy:** complex `solve`, `inv`, `det`, `matrix_rank`, `cumsum`, `cumprod`; `polyval`, `roots`, `poly`, `polyfit`, `interp`, `logspace`, `append`, `ix_`, `flatnonzero`, `column_stack`, `unwrap`; `repeat` with one count per element.
- **`complex()`** of complex arguments was wrong (the imaginary part was dropped); `complex ** int` and `number ** complex` now work.
- **matplotlib:** `colorbar` accepts the result of `contourf`; `legend` on long lines is no longer quadratic (NDSharp.Plot 2.6.3-net11-preview.8).
- **Kernel:** `IPython.display` (`display`, `HTML`, `SVG`, `Audio`).

## Unreleased — stdlib gaps found by a long-running IoT device agent

Found while running the AzureIoTForge device agent (DPS + MQTT + twin + hot-swappable payload) under PySharp. All are plain CPython behaviour; covered by `M6_Stdlib/DeviceRuntimeGapsTests.cs`.

- **`datetime.now(tz)`** honoured `tz` never: it always returned naive local time, so `datetime.now(timezone.utc)` was wrong by the local offset. It now returns an aware datetime in `tz`'s offset.
- **`datetime.isoformat()` / `str()`** of an aware datetime (tzinfo is a `timezone`) now append the offset (`+00:00`); naive datetimes are unchanged.
- **`os.replace`** added (overwrites an existing destination, like `os.rename` here).
- **`hmac.compare_digest`** added (constant-time, bytes or ASCII str).
- **`threading.Timer.join([timeout])`** added.

- **`bytes.fromhex` / `bytearray.fromhex`** added (ASCII whitespace allowed between byte pairs; `ValueError` with the position on a bad digit or odd length, like CPython).
- **`pysharp_signing`** (new PySharp-specific builtin, like `mathema`; CPython has no asymmetric crypto in its stdlib): `generate_keypair(alg)`, `sign(alg, private_pem, data)`, `verify(alg, public_pem, data, signature) -> bool`. Algorithms `ecdsa-p256-sha256`, `ecdsa-p384-sha384`, `rsa-pss-sha256`; PEM keys; ECDSA signatures are IEEE P1363 (r||s); `verify` returns False for a bad signature and raises `ValueError` for an unknown algorithm or an unusable key. Backed by .NET `System.Security.Cryptography`; tests in `M6_Stdlib/SigningModuleTests.cs` include .NET⇄PySharp interop in both directions. Ed25519 is not offered (not in the stable BCL).

- **`!=` follows `==` when a type defines only `__eq__`** (fix): Enum/IntEnum/IntFlag members and classes that define `__eq__` without `__ne__` gave `!=` the structural comparison instead of inverting `__eq__`, so `E.A == 0` and `E.A != 0` were both true (an inverted `rc != MQTT_ERR_SUCCESS` check in paho-mqtt). Covered by `M6_Stdlib/NotEqualDerivedFromEqTests.cs`.

- **`open()` failing on a locked file raises a catchable `OSError`** (fix): an I/O failure such as a file another handle holds (Windows sharing/lock violation) escaped as an unhandled .NET `IOException` that ended the whole process, so no `except OSError` could catch it. It is now `PermissionError` (`[WinError 32]`) for sharing and lock violations and `OSError` otherwise, like CPython. Found when three AzureIoTForge device agents polled files a worker process was replacing; one died after ~4 minutes. Covered by `M6_Stdlib/OpenIoErrorTests.cs`.

Not changed (workarounds exist, larger work): `importlib.util.spec_from_file_location`/`module_from_spec`, `importlib.reload`, `urllib.request.urlopen`.

---

## v1.0.0 — 2026-07-24

First functionally complete version. A Python 3.x interpreter written from scratch in C# (.NET 10)
that runs paho-mqtt and talks to Azure IoT Hub, **tested end-to-end against a real hub**.

### Main achievement

- `import paho.mqtt.client` works: paho-mqtt **2.1.0**, downloaded from PyPI by the mini-pip, runs
  entirely inside the interpreter.
- **E2E test against a real Azure IoT Hub** — all operations verified from both sides:
  - **D2C** (device→cloud): telemetry sent;
  - **C2D** (cloud→device): message received and decoded;
  - **Device twin GET** and **reported properties** (accepted, status 204);
  - **Desired properties** push (patch received → applied → confirmation reported, verified on the
    hub side).
- MQTT connection over **TLS 8883** with **SAS** authentication (proven e2e) and **X.509**
  (implemented and unit-tested).

### Included milestones

| # | Content | Tests |
|---|---|---|
| M0 | Solution skeleton (4 projects + xUnit) | — |
| M1 | Lexer (numbers, strings, f-strings, bytes, INDENT/DEDENT) | 26 |
| M2 | Parser + AST + dumper (expressions, statements, decorators, comprehensions) | 30 |
| M3 | Core evaluator (BigInteger arithmetic, collections, control flow, LEGB) | 33 |
| M4 | Functions, classes (C3 MRO, super, dunders, property), exceptions, generators | 48 |
| M5 | Import system (packages, relative imports, `sys.modules`) | 12 |
| M6 | .NET-backed stdlib (socket, ssl, threading, struct, json, hmac, …) | 17 |
| M7 | Mini-pip (PyPI JSON API, wheels, sha256) + paho-mqtt import | 3 |
| M8 | ctypes-lite (native DLLs via `NativeLibrary` + `calli` thunk) | 7 |
| M9 | Azure IoT Hub sample (SAS + X.509, D2C/C2D/twin) | 5 |

### Available stdlib modules

`sys`, `os`, `time`, `platform`, `errno`, `io`, `warnings`, `copy`, `socket`, `ssl`, `select`,
`threading`, `struct`, `hashlib`, `hmac`, `base64`, `string`, `urllib`(+`parse`,`request`), `json`,
`collections`, `enum`, `functools`, `math`, `ctypes`, plus the `typing`, `dataclasses`, `__future__`
stubs.

### Operational notes

- The listen window for C2D/desired should be kept wide (~90s) to absorb the hub's delivery latency.
- Fix required for the e2e: paho on Python 3.12 calls `ssl.match_hostname` as a fallback when
  `context.check_hostname` is falsy → exposed `check_hostname`/`verify_mode` as real `SSLContext`
  attributes (CPython default) and added `ssl.match_hostname` as a no-op (host validation is already
  done by `SslStream` during the handshake).

---

## Quality and robustness (post-M9)

Introduced a **conformance corpus** based on RustPython's test snippets (85 files, MIT). Running it
inside PySharp fixed real bugs:

- anti-recursion guard in `repr` (avoids StackOverflow on cyclic structures);
- `BigInteger→int` saturation in slices and controlled shortcut/overflow in powers (avoids two CLR
  crashes with huge indices/exponents, e.g. `2**100`);
- `Env.TryGet` now honors `global`/`nonlocal` on reads too (scoping bug);
- `max()`/`min()` with no arguments raise `TypeError` (not `ValueError`).

Added in this phase the `math`, `io` (StringIO/BytesIO), `functools` modules and the `slice()`,
`locals()`, `globals()` builtins, plus numerous conformance fixes (`range` equality/slicing, `set`
comparisons, multi-iterable `map`/`zip`, `{expr=}` f-strings, etc.).

Test status: **519 green** (unit + 31 supported corpus + 52 documented xfail corpus).

---

## Scenario-driven evolution (post-v1.0.0)

Development continues **by scenarios** — real runnable scripts that drive interpreter evolution (see
[ROADMAP.md](ROADMAP.md)). Highlights since v1.0.0:

- **HTTP API (sync, FastAPI-shaped)**: a hand-rolled synchronous web micro-framework over the
  `socket` module, with path parameters, JSON bodies, and type-hint-driven validation/injection.
  Drove function introspection in the interpreter: populated `__annotations__` (including `'return'`),
  `__code__.co_varnames`/`co_argcount`, and `__name__` on builtin functions.
- **MQTT subscribe**: a real round-trip against a public broker, with no interpreter changes.
- **JSON + YAML (de)serialization**: added a C# `yaml` module (`safe_load`/`safe_dump`, a practical
  PyYAML subset).
- **CLI + global tool**: the console host now uses Spectre.Console.Cli and is packaged as a .NET
  global tool (`pysharp` on PATH).
- **`async`/`await` + `asyncio` (scenario 2a/2b)**: coroutines are now a language feature and there
  is a working `asyncio` event loop (see below).
- **.NET (CLR) interop for embedding**: host apps can inject .NET objects/types into the script
  scope and use them idiomatically from Python (see below).
- **Multi-line REPL**: the `pysharp repl` now accepts blocks, triple-quoted strings and bracketed
  expressions across lines (CPython-style continuation).

Test status at the latest checkpoint: **628 green**.

### Multi-line REPL input

The interactive REPL now reads multi-line input like CPython's: it keeps prompting with `...` while
the input is incomplete (open triple-quoted string, unbalanced `()`/`[]`/`{}`, or a trailing `\`),
and a compound block (`def`/`class`/`if`/`for`/`while`/`try`/`with`/`async`/decorator) is terminated
by a blank line. The completeness logic is the public, testable helper
[InteractiveInput](src/PySharpLib/InteractiveInput.cs) (`IsIncomplete`/`StartsBlock`; 32 tests in
[M13_Repl](src/PySharp.Tests/M13_Repl/)). The REPL also prints a full traceback on errors now.

### .NET object injection (embedding interop)

Hosting the interpreter, you can now expose host objects to the script with
`engine.SetVariable(name, obj)` and use them idiomatically from Python:

- instance & static **method calls** with overload resolution (by arity and marshalled arg types);
- **property** and **field** read/write; **indexers** (`obj[key]`); **construction** of an injected
  `Type` (`Point(3, 4)`); **iteration** over any `IEnumerable`; calling an injected delegate
  (`Func<>`/`Action<>`) as a function;
- automatic **marshalling** both ways (Python `int`↔`BigInteger`/`int`/`long`/…, `float`↔`double`,
  `str`↔`string`, `None`↔`null`, `list`↔arrays/`List<T>`; other objects wrapped transparently).

Implemented in [Clr.cs](src/PySharpLib/Runtime/Clr.cs) (`ClrObject`/`ClrType`/`ClrMethod` +
`ClrMarshal`/`ClrBinder`), wired into the interpreter's attribute/call/index/iterate dispatch.
See the README "Injecting .NET objects" section; covered by 18 tests in
[M11_Interop](src/PySharp.Tests/M11_Interop/). Out of scope for now: `ref`/`out` params,
generic-method inference, events, and passing Python callables as .NET delegates.

### Tracebacks, variable inspection and a trace hook (debugging groundwork)

Exceptions now carry **where** and **what state**. `PyRaise.Traceback` is the call stack captured as
the exception unwinds — each `PyFrameInfo` gives function/file/line and `Locals()` (the variables in
scope at that level). `PyErr.FormatTraceback` renders the CPython-shaped string, and the `pysharp`
console host now prints the **full stack** instead of a single line. For live observation,
`Interp.Trace` fires **Line/Call/Return/Exception** events (synchronous, zero cost when unset) — the
foundation for a **VS Code debugger** (breakpoints/stepping, Variables and Call Stack panes). See the
README sections 6–7, [Frames.cs](src/PySharpLib/Runtime/Frames.cs), and the 9 tests in
[M12_Debug](src/PySharp.Tests/M12_Debug/). Cross-thread frames (generators/coroutines) are not yet
stitched into one stack; the DAP adapter itself is still to be built (see TODO.md).

### Async/await and asyncio (scenario 2a/2b) — key FastAPI groundwork

The heaviest prerequisite of the FastAPI scenario — native asynchrony — is in place:

- **Language core.** `async def`, `await`, `async for` and `async with` now parse and execute. A
  coroutine runs its body on a dedicated thread and suspends at every `await` on a pending Future
  through a semaphore handshake — the same technique as generators — so only one coroutine runs at a
  time: cooperative single-threading, exactly like CPython (no data races on Python objects).
  `await` of a coroutine delegates like `yield from`, exceptions propagate across `await`, and
  `async with`/`async for` drive `__aenter__`/`__aexit__`/`__aiter__`/`__anext__`
  (`StopAsyncIteration` added).
- **`asyncio` module.** A .NET-backed event loop (ready queue + timer heap + cross-thread wake-ups)
  with `Future`/`Task`, `run`, `sleep`, `gather` (incl. `return_exceptions`), `create_task`,
  `ensure_future`, `wait_for`, `get_running_loop`/`get_event_loop`, and **asynchronous socket I/O**
  (`loop.sock_accept`/`sock_recv`/`sock_sendall`) offloaded to the thread pool and rejoined via
  `call_soon`.
- **Proof.** [samples/async_api.py](samples/async_api.py): a fully asynchronous "FastAPI-shaped" HTTP
  server where each connection is its own Task and a slow handler does **not** block the others.
  Verified end-to-end (`curl` on all routes + a real TCP request from an xUnit test) and covered by
  22 new tests in [M10_Async](src/PySharp.Tests/M10_Async/).
- **Still out of scope at the time:** async generators (`yield` inside `async def`), async
  synchronization primitives (`asyncio.Lock`/`Event`/`Queue`/`Semaphore`), and the remaining FastAPI
  stack (`re`/`datetime`/`inspect`, an ASGI server, pydantic — `pydantic-core` is compiled in Rust).
  **All of these are done now — see the next section.**

### FastAPI (scenario 2) — complete (2026-08-10)

The **key scenario** of the roadmap: a real, unmodified `FastAPI()` app — full CRUD, typed path/query
params, real pydantic request-body validation, `HTTPException`, WebSockets, graceful shutdown — served
live over real HTTP entirely by PySharp, zero framework code modified.

- **pydantic v1** (chosen over v2 to avoid the `pydantic-core` Rust wall): `import pydantic` succeeds;
  a `BaseModel` subclass constructs, validates real field types, raises real `ValidationError`, and
  serializes via `.dict()`/`.json()`. Required real (simplified) **custom-metaclass support** in
  `ExecClassDef` — the first scenario where "custom metaclasses are ignored" (a deliberate prior
  simplification) actually blocked something. A 30-pattern real-world robustness sweep then probed
  field types/validators/`Config` options well beyond any one sample app's needs.
- **starlette 1.4.1 + anyio** (both real, unmodified, from PyPI): real ASGI request dispatch, routing,
  exception handling (default + custom), static files, WebSockets (including real async-generator-
  backed streaming helpers), and lifespan events — all verified against real, unmodified packages.
- **`samples/asgi_server.py`**: a real, minimal, reusable ASGI/3 HTTP server over PySharp's own async
  socket I/O — real RFC 6455 WebSocket handshake/framing/fragmentation, and real `signal.signal()`
  (SIGINT/SIGTERM)-backed graceful shutdown.
- **`samples/fastapi_demo.py`**: the live target app, run as a background process and driven entirely
  with real `curl` over real HTTP/1.1 — every route matched hand-derived expected output exactly.
- **New language/runtime capability landed along the way** (general-purpose, not FastAPI-specific):
  real `match`/`case` structural pattern matching (PEP 634); real **async generators** (a new
  `PyAsyncGenerator`, hybridizing yield- and await-suspension); a real recursion-depth guard
  (`RecursionError` at CPython's default limit, on a real 64MB-stack thread); real `__slots__`-backed
  per-instance storage separate from an instance's regular attribute dict; three real, generically
  important concurrency bugs found and fixed (`Importer.ImportAbsolute` holding its lock across a
  recursive *execute*, and two non-thread-safe dictionaries corrupting under real parallel test
  execution).
- Dozens of real interpreter/stdlib gaps found and fixed round by round — full phased blow-by-blow in
  `FASTAPI_PLAN.md`.

---

## v1.1.0 — 2026-08-11

A real, from-scratch **`numpy`-shaped shim** — scenario 12 of the roadmap. Real numpy is a compiled
CPython C extension a from-scratch interpreter cannot load, so this is a reimplementation of numpy's
*observable behavior* (construction, dtypes, indexing, broadcasting, reductions, ufuncs, shape
manipulation, linear algebra, interop), verified throughout against real numpy's own documented
semantics — not a wrapper around the real library.

### Main achievement

- `import numpy as np` works, with `float64`/`int64`/`bool` dtypes and real arithmetic promotion
  (`float64` > `int64` > `bool`, true division always `float64`).
- Real construction (`array`/`zeros`/`ones`/`full`/`empty`/`arange`/`linspace`/`eye`/`identity`,
  `dtype=`, `astype`), indexing/slicing, broadcasting, reductions (`sum`/`mean`/`std`/`argmin`/
  `cumsum`/…), ufuncs (`sqrt`/`exp`/`log`/trig/`round`/`clip`/…), shape manipulation (`reshape`/
  `ravel`/`transpose`/`concatenate`/`stack`/`np.newaxis`/…), basic linear algebra (`dot`/`matmul`/
  `@`, `np.linalg.norm`, `trace`/`diagonal`), a seedable `np.random`, and a two-way `.NET` array
  interop bridge (`to_clr()`/`np.array(clr_array)`).
- **Real strided views**: basic indexing (`a[1:3]`), `.T`/`transpose()`, `reshape`/`ravel` (when the
  source is contiguous), `expand_dims`, and `squeeze` share the source array's buffer instead of
  copying — mutating a slice or a transpose mutates the original, matching real numpy's own actual
  behavior. Boolean masking (`a[mask]`) and `flatten()` still always copy, also matching real numpy.
- Two genuine core-interpreter fixes found along the way: `Interp.CompareExpr` now returns a single
  comparison's raw dunder result instead of always collapsing to `bool` (`arr1 < arr2` returns a real
  array); `PyOps.PyEquals` no longer treats `NaN == NaN` as `True` via a reference-identity fast path
  that was wrong specifically for `double` (IEEE 754 says `NaN != NaN` even for the same object).
- `samples/numpy_demo.py`: a realistic end-to-end session (construct, index, view, broadcast, reduce,
  mask, matmul, random), run and verified via the console host.

### Tests

120+ new tests in [src/PySharp.Tests/M14_Numpy](src/PySharp.Tests/M14_Numpy/), covering every phase
of NUMPY_PLAN.md's 12-phase plan against real, known numpy semantics.

---

## ORM support (SQLAlchemy) — scenario 13 — 2026-08-13

The real, unmodified **SQLAlchemy 2.0.51** now runs live against this project's own real `sqlite3`
module: `declarative_base()`, a mapped class, `Base.metadata.create_all(engine)` (real `CREATE TABLE`
DDL), `Session.add()`/`.commit()` (a full real INSERT flush, including the `insertmanyvalues`/
RETURNING-clause machinery), and `session.execute(select(...)).scalars().all()`/`session.get(...)` —
verified end to end with a full insert-then-query round trip against a real SQLite in-memory
database.

- **New, substantial language capabilities landed along the way** (general-purpose, not
  SQLAlchemy-specific): real `class Foo(dict/list/set/str/int): ...` subclassing (instances behave as
  the real builtin — arithmetic, `[]`, iteration, real methods, value-based hashing/equality with the
  plain builtin); real `__slots__` descriptor semantics (per-class data descriptors that shadow
  inherited attributes); PEP 487 `__init_subclass__`; the general descriptor protocol (`__get__`/
  `__set__` on arbitrary user classes, and on plain functions/builtins themselves — `func.__get__` is
  the real mechanism behind "a function becomes a bound method through a class"); real Python name
  mangling (`__name` → `_ClassName__name`); metaclass `__init__` dispatch and metaclass-level
  binary/comparison operator overloading; `instance.__dict__ = newdict` whole-namespace replacement.
- **~30 real, general interpreter/stdlib gaps** found and fixed round by round (full blow-by-blow in
  `ORM_PLAN.md`) — none SQLAlchemy-specific, each independently reachable by other real packages too.
  Notably: `co_varnames`'s ordering now matches real CPython's actual layout (kwonly names before
  `*args`, not after); a function's `__code__` is now a stable, identity-cached object; `abc.ABCMeta`
  now has a real `type` base, so custom metaclasses built on it (a common real pattern — pydantic's
  own `ModelMetaclass` uses the exact same shape) are correctly recognized.
- Verified live via [src/PySharp.Tests/M22_Orm](src/PySharp.Tests/M22_Orm/) against the real,
  unmodified package. A pure-Python Postgres dialect (`pg8000`) is the natural next step.

---

## Postgres (real DB-API + real SQLAlchemy round trip) — 2026-08-15

A real, unmodified **`psycopg2`-shaped shim over Npgsql** (SQL_PLAN.md Phase 2) — `connect`/
`Connection`/`Cursor`, real `%s`/`%(name)s` placeholder rewriting, psycopg2's own autocommit=False
transaction model (Postgres has fully transactional DDL, unlike sqlite3's own DDL-vs-DML heuristic),
and the PEP 249 exception hierarchy — verified live against a real Azure Database for PostgreSQL
instance ([samples/postgres_demo.py](samples/postgres_demo.py), 11 tests in
[Psycopg2Tests.cs](src/PySharp.Tests/M6_Stdlib/Psycopg2Tests.cs)).

Real, unmodified SQLAlchemy 2.0.51 now round-trips against the same server too (ORM_PLAN.md's
Postgres phase), driven through the shim above via `postgresql+psycopg2://`: connection setup, real
DDL (`create_all`/`drop_all`, including a real `has_table()` reflection round trip), a full
`session.add()`/`.commit()` INSERT flush through SQLAlchemy 2.0's own `insertmanyvalues` sentinel/
batching machinery, and `session.execute(select(...))`/`session.get(...)` all produce exactly the
expected real values ([OrmPostgresSmokeTests.cs](src/PySharp.Tests/M22_Orm/OrmPostgresSmokeTests.cs)).
Getting there surfaced several more general, non-Postgres-specific interpreter fixes: a genuine
concurrency bug (`threading.Condition` wrapped .NET's thread-affine `Monitor` directly, breaking
under this interpreter's own thread-per-generator execution model — rewritten to the same
semaphore-based algorithm real CPython's own `Condition` uses), a general zero-arg `super()` fix (the
implicit `__class__` cell is now recorded at function-definition time, so it survives being wrapped
by *any* decorator, not just this project's own known `staticmethod`/`classmethod`/`property`
shapes), and — the wall that finally blocked a real `session.commit()` — a severe bug where
`SomeClass.__hash__` (unbound, class-level access) always hashed the class where the lookup happened
instead of whatever it was actually called on, silently breaking the real `__hash__ = Operators.
__hash__` idiom every SQLAlchemy `Column` relies on. Full list in ORM_PLAN.md Phase 3.

---

## ctypes: real CFUNCTYPE/WINFUNCTYPE callbacks (CTYPES_PLAN.md Phase 2) — 2026-08-15

Native code can now call back into a real Python function through `ctypes.CFUNCTYPE`/`WINFUNCTYPE` —
the last item the native-libraries cross-cutting scenario was missing. Scoped to scalar/pointer-sized
argument and return types, the same practical-subset choice already made for structs/pointers
(Phase 1) — covers every common real Windows callback shape (`EnumWindows`, `qsort` comparators,
`WNDPROC`, …). Verified against a real Windows API needing a real callback, not just "doesn't
crash": `user32!EnumWindows` calls the Python callback once per real top-level window (a positive,
observable count), and returning `False` from the very first call is confirmed to stop enumeration
at exactly one call — both directions of the marshalling round trip independently verified.

Two real, general bugs found and fixed along the way, neither ctypes-specific: `Marshal.
GetFunctionPointerForDelegate` rejects any delegate type constructed from a generic definition (even
a fully closed `Func<IntPtr, IntPtr, int>`) — fixed by building a genuinely new, non-generic delegate
type at runtime via `System.Reflection.Emit.TypeBuilder` instead (the standard native-callback
recipe), cached per signature; and a switch *expression* mixing several distinct numeric-typed arms
silently widens every arm to a common type (here `double`) before the method's own `object` return
type ever applies — a real, general C# footgun that boxed an `"i4"`-coded value as `System.Double`
instead of `System.Int32` and crashed the generated trampoline's own unboxing, fixed by casting each
arm to `(object)` explicitly.

---

## ASP.NET Core hosting PySharp (scenario 11) — 2026-08-15

The reverse direction from every other scenario: not PySharp running Python code that implements a
server, but a real ASP.NET Core (Kestrel) host **embedding PySharp as a .NET library**, calling into
real Python plugin `.py` files from real C# minimal-API request handlers —
[samples/AspNetPySharpHost](samples/AspNetPySharpHost/). A small `PythonPluginHost` loads/caches each
plugin as a real `PyModule` and calls a named function directly per request; a `reload` endpoint drops
the cache entry, proving real hot-reload (edit the `.py` file, no host restart, no C# recompile) — two
plugins (string formatting/`datetime`, and a tiered-discount pricing rule) demonstrate real business
logic living outside the compiled binary.

Two more real, general bugs found along the way, neither ASP.NET-specific: `ClrMarshal.Unwrap` had the
exact same footgun as the ctypes callback bug above, but via a ternary this time — `bi >= long.MinValue
&& bi <= long.MaxValue ? (long)bi : bi` widened both arms to `BigInteger` (since `long` converts
implicitly *to* `BigInteger`), so the "fits in long" branch silently never took effect; confirmed live
as a plugin's `len(...)` result reflection-serializing as `{"isPowerOfTwo":false,...}` instead of a
plain JSON number, fixed with an explicit `(object)` cast on each arm. Also added
`ClrMarshal.ToPlainObject`, a new general embedding capability: recursively converts an arbitrary
Python return value (`dict`/`list`/`tuple`/`set`, nested) into a plain, JSON-serializable .NET object
graph — needed by any host that calls into Python without knowing the return shape ahead of time, not
just this one.

Verified live via `WebApplicationFactory`'s real in-process HTTP pipeline — 6 tests, deliberately
isolated into their own test project/assembly
([src/PySharp.Tests.AspNetHosting](src/PySharp.Tests.AspNetHosting/)) rather than living in
`PySharp.Tests`, after `WebApplicationFactory`'s own thread-pool needs were found to intermittently
hang the whole run when sharing a process with `PySharp.Tests`' 1300+ tests (many of which dedicate a
real foreground OS thread per in-flight generator/coroutine). Full write-up in
ASPNET_HOSTING_PLAN.md.

---

## v2.0.0 — split DB driver dependencies out of `PySharp.Interpreter` — 2026-08-26

**Breaking change** for embedders: `PySharpLib`/`PySharp.Interpreter` no longer carries
`Microsoft.Data.Sqlite`, `Microsoft.Data.SqlClient`, or `Npgsql` as dependencies, so referencing it
alone no longer makes `import sqlite3`/`import pyodbc`/`import psycopg2` work. Each DB module moved
into its own opt-in companion package — `PySharp.Sqlite3`, `PySharp.Pyodbc`, `PySharp.Psycopg2` — that
an embedder references only if it actually needs that database, then wires in with one explicit call
(`XyzRegistration.Register(engine.Importer)`) instead of getting it unconditionally for free. The
`pysharp` CLI tool itself is unaffected — it now references all three companion packages and registers
them at startup, so `pysharp run`/`pysharp repl` keep `sqlite3`/`pyodbc`/`psycopg2` working exactly as
before.

The problem: anyone embedding the interpreter just to run plain Python — no database at all — was
forced to drag in three heavyweight ADO.NET driver packages (including native SQLite binaries) purely
because three optional stdlib shims happened to live in the same assembly as the core interpreter.
Since the three modules were already cleanly 1:1 with their driver package (no cross-use), splitting
them out was a mechanical, low-risk move: each module's `.cs` file relocated to its own project
unchanged, with a small `*Registration` class replacing what used to be an unconditional
`StdlibModules.RegisterAll` entry. One real, general visibility gap found along the way:
`Interp.GetPseudoBaseClass` (used by `psycopg2`'s int-subclass bind-parameter handling) was `internal`,
which compiled fine when the module lived inside `PySharpLib` itself but broke once it moved to a
separate assembly — widened to `public`, a harmless surface expansion (it's a read-only lookup of
well-known builtin pseudo-base classes).

All six published packages (`PySharp`, `PySharp.Interpreter`, `PySharp.Pip`, and the three new ones)
bump to `2.0.0` together, keeping this project's existing convention of lockstep version numbers even
though only `PySharp.Interpreter`'s own dependency contract actually changed.

---

## Compatibility

- **Runtime**: .NET 10 (`net10.0`).
- **Target language version**: a subset of Python 3.12.
- **paho-mqtt**: pinned to 2.1.0, MQTT 3.1.1 to IoT Hub.

---

## v2.1.0 — 2026-10-02

**numpy moves out of the interpreter into a native .NET library** — scenario 13 (running the cvintro
course notebooks), Phase 1 of [NOTEBOOKS_PLAN.md](NOTEBOOKS_PLAN.md).

- New package **`NDSharp`** (`src/NDSharp`, no Python dependency): typed n-dimensional arrays with numpy
  semantics — 12 dtypes and numpy's exact promotion table (NEP 50 weak Python scalars), strided views,
  broadcasting, ufuncs, multi-axis reductions with numpy's pairwise float summation, advanced indexing,
  batched `matmul`, and a port of numpy's `arrayprint` (`repr`/`str`).
- New package **`PySharp.Numpy`** (`src/PySharpLib.Numpy`): the Python-facing binding (`ndarray`, `dtype`,
  numpy scalar types, in-place operators, numpy exception classes). Opt-in, like the DB companions:
  `NumpyRegistration.Register(importer)`. **Breaking:** `numpy` is no longer built into `PySharp.Interpreter`.
- The old shim (boxed elements, `double`-only arithmetic, 3 dtypes) is removed. Behavior changes that follow
  from being faithful to numpy 2.x: whole-column array printing, `np.arange(5)` is `int64`, `int` literals no
  longer widen `uint8` arrays, `float(arr)` needs a 0-d array, `np.exp` of ints is float64, errors are
  `AxisError`/`UFuncTypeError`.
- PySharpLib gained three small generic hooks: `PyInstance.Native`, `IPyNumberLike` (numpy scalars work
  where `int`/`float` are expected) and `PyClass.InstanceCheck`.
- Verification: 261 NDSharp tests and 126 golden snippets, all with expected output produced by real
  CPython + numpy 2.5.3 (`tools/oracle`).

### v2.1.0 (continued) — numpy Phase 2: the rest of the surface the cvintro notebooks use

- `numpy.random.default_rng` is **bit-identical to numpy** (PCG64 + SeedSequence, Lemire bounded integers,
  Floyd/shuffle exactly as numpy), including `uint8`/`int32` integer draws with numpy's buffering.
- New: `sort/argsort/unique/bincount/median/percentile/diff/gradient/cross/convolve/cov/corrcoef`, `mgrid`, `s_`,
  ufunc `.at/.reduce/.accumulate/.outer`, `numpy.linalg` (`inv/solve/det/eigh/svd/lstsq/pinv/matrix_rank`),
  `complex64`/`complex128` and `numpy.fft`.
- Interpreter: imaginary literals (`1j`, `2.5J`) now lex and parse.
- All new behavior is verified against real numpy 2.5.3: NDSharp 291 tests, 5 new golden snippet files.

### v2.1.0 (continued) — torch and torchvision

- New package **`PySharp.Torch`** (`src/PySharpLib.Torch`): `import torch` over TorchSharp-cpu 0.107 (libtorch 2.10, the same kernels as PyTorch 2.10).
  Tensors and ~200 ops from one table shared by `torch.x(...)` and `tensor.x(...)`, indexing, in-place ops, autograd, `torch.Size`, torch-style `repr`
  with `grad_fn`. `torch.nn` (Module, layers, MultiheadAttention, TransformerEncoder), `torch.optim` (SGD/Adam/AdamW/RMSprop/Adagrad), `lr_scheduler`,
  `utils.data` and `nn.functional` are Python source embedded in the assembly (`Importer.RegisterSourceModule`). `torch.load` reads both the zip and the
  legacy checkpoint formats; `torch.hub.load_state_dict_from_url` shares real torch's cache.
- `torchvision` (also in `PySharp.Torch`): the pure-Python code of torchvision 0.25 copied by `tools/oracle/gen_torchvision.py` - resnet/mobilenet,
  `segmentation.fcn_resnet50`, `detection.fasterrcnn_resnet50_fpn` / `maskrcnn_resnet50_fpn`, `ops`, `transforms` (tensor inputs) - with native C# `nms` and
  `roi_align`; `cv2.FaceDetectorYN` (YuNet) in `PySharp.Cv2`.
- Interpreter/stdlib: `tarfile`, a reader for real pickle files (protocols 0-5, Python-2 files, numpy arrays), `fnmatch`, `urllib.request.urlretrieve`,
  `os.fspath`, `Path.home()/cwd()`, `open()` takes Path objects, `inspect.signature` follows `__wrapped__`, `functools.wraps` keeps an already overridden
  `__name__`, `copy.deepcopy` honors `__deepcopy__`, `slice.start/stop/step`, `range` as array input, `np.pad` edge/reflect/symmetric/wrap.
- Fixed: runtime-native values (slices, ranges, iterators) were wrapped as .NET objects when globals were carried from one notebook cell to the next.
- Verification against the real libraries: seeded RNG (incl. `DataLoader` shuffling), `repr`, `nn.Linear/Conv/BatchNorm`, Adam/SGD trajectories,
  transformer layers (`Oracle/torch`); pretrained resnet18, FCN, Faster/Mask R-CNN and YuNet outputs (`Oracle/torchvision`, opt-in because they download
  46-170 MB of weights: `PYSHARP_ORACLE_PRETRAINED=1`).
- **Packaging:** all `PySharp.*` and `NDSharp.*` packages are 2.1.0 (lockstep). The `pysharp` global tool now carries torch's native libraries (~410 MB package).
- All 61 cvintro notebooks run every cell (`NOTEBOOKS_RUN.md`, 424/424 cells, Release runner).

### v2.1.0 (continued) — matplotlib

- New packages **`NDSharp.Plot`** + **`PySharp.Matplotlib`**: `import matplotlib.pyplot as plt` — Figure/Axes model rendered by SkiaSharp
  (PNG), 56 colormaps generated from real matplotlib, DejaVu Sans embedded. Ports matplotlib's tick locator/formatter, margins, GridSpec,
  colorbar split, `tight_layout` and mplot3d projection; verified numerically against matplotlib 3.11.2 (`Oracle/matplotlib`).
- The JupyterNet PySharp kernel shows figures inline (at `plt.show()` and at the end of each cell).
- All 30 tier-A cvintro notebooks (lessons 01–30) now run every cell with real rendering (`NOTEBOOKS_RUN.md`).

### v2.1.0 (continued) — cv2 and pywt

- New packages **`NDSharp.Image`** + **`PySharp.Cv2`**: `import cv2` over OpenCV 4.11 (through OpenCvSharp) — ~100 functions, all
  1717 constants, `KeyPoint`/`DMatch`, SIFT, BFMatcher, StereoBM, Stitcher, calibration/pose estimation. Output is identical to
  real cv2 on the golden snippets (`src/PySharp.Tests/Oracle/cv2`), including JPEG bytes.
- New packages **`NDSharp.Wavelets`** + **`PySharp.Pywt`**: `import pywt` (dwt/idwt/dwt2/idwt2, all discrete wavelets).
- numpy: `np.frombuffer`, `gradient` with coordinates, complex `matmul`, array-valued `Generator.normal/uniform`,
  `multivariate_normal`; `zlib.crc32/adler32`; `round()` honors `__round__`.
- `tools/NotebookRunner`: runs the cvintro notebooks cell by cell and reports failures (`NOTEBOOKS_RUN.md`).

---

## v2.6.0 — `PyEngine.RunAsync`: Python that waits instead of blocking a thread — 2026-10-23

For hosts with a single thread (a browser running .NET as WebAssembly), where a Python `sleep` that blocks would
freeze the page and `Run` cannot start (it needs a thread). Details in [ARCHITECTURE.md](ARCHITECTURE.md) §12d.

- **`await engine.RunAsync(source)`** runs the script on the caller's thread. A call to a .NET method that returns a
  `Task`/`ValueTask` (`host.sleep(0.1)` with `public Task sleep(double s)`) and `time.sleep` are **awaited**
  instead of blocking; the awaited result becomes the Python value, an exception becomes the Python exception
  (`OperationCanceledException` → `KeyboardInterrupt`).
- Implemented as a second evaluator (`InterpAsync.cs`) over the same AST that re-implements only statements and
  expressions that can contain a call and delegates the rest to the synchronous evaluator; `Run` is unchanged.
- **Limits**: a wait inside a class body, `__init__`, a comprehension, an f-string, `match`, a decorator or a callback of a
  builtin does not suspend; generators and coroutines (`yield`, `async def`) still use threads.
- Small supporting changes: `Interp` is `partial`; `ClrBinder.InvokeMethodRaw`; `PyBuiltinFunction.AsyncFn`.
- 14 new tests (`RunAsyncTests`). **Packaging:** only `PySharp.Interpreter` is 2.6.0 (the other packages stay at 2.5.0).

---

## v2.5.0 — .NET packages installable with the mini-pip — 2026-10-22

A package can now ship a .NET library inside a wheel and be installed independently of PySharp (first user: the
`screen9` package of the Screen9 engine, whose Gorillas sample runs with `pysharp run`).

- **`clr` module** (pythonnet style): `clr.AddReference(path or name)` loads an assembly and its namespaces become
  importable modules (`from Screen9 import PCCanvas`); the core library (`from System import TimeSpan`) is importable
  without it; dependencies are resolved from the referenced DLL's folder; `clr.GetClrType`.
- **.NET exceptions are Python exceptions**: `ArgumentException` → `ValueError`, `InvalidOperationException` →
  `RuntimeError`, IO → `OSError`/`FileNotFoundError`/`PermissionError`, `OperationCanceledException` →
  `KeyboardInterrupt`, …, with the original as `e.clr_exception` (before, they escaped the script uncaught).
- **Binder**: trailing optional parameters may be omitted (C# defaults, `= default` structs, enums); a .NET method
  passes where a delegate is expected; `obj[x, y]` binds to multi-argument indexers; .NET arrays support `len`,
  indexing and negative indices.
- **Mini-pip**: `pysharp install file.whl`, `pysharp install name --find-links DIR` (highest or requested version,
  names normalized as pip does, before PyPI); installing over an older version removes its `RECORD` files.
- **CLI**: `pysharp run script.py --flag x` passes everything after the script to `sys.argv`, options included.
- 15 new tests (interop, `clr`, local wheels). **Packaging:** all `PySharp.*` and `NDSharp.*` packages are 2.5.0.

---

## v2.4.0 — pandas Phase 9

- **Nullable dtypes and `pd.NA`**: `Int8`–`Int64`, `UInt8`–`UInt64`, `Float32/64`, `boolean`, `string` (Series, DataFrame, `pd.array`, `convert_dtypes`, `astype`), Kleene logic, masked reductions, sort/`value_counts`/groupby/describe/info, `.str` on `string`.
- `describe(include=/exclude=)`, `select_dtypes`, `interpolate` (`linear`/`index`/`values`/`time`, `limit`, `limit_direction`, `limit_area`).
- `resample(origin=, offset=, kind='period')`; Period frequencies with a multiple (`'2M'`); business-day periods (`'B'`) are not supported.
- **numpy `datetime64` / `timedelta64` arrays** (units `D`…`ns`), so `.values` of a datetime column and datetime frames now convert.
- **Packaging:** all `PySharp.*` and `NDSharp.*` packages are 2.4.0 (lockstep); the 17 packages are in the local feed.

---

## v2.3.0 — pandas (complete)

**`import pandas as pd` on PySharp** — scenario 14 ([PANDAS_PLAN.md](PANDAS_PLAN.md)). Same method as numpy / cv2 / torch: a native .NET library with no Python
dependency, a thin binding, and verification against the real library. Target semantics are **pandas 3.0** (default `str` dtype, always-on copy-on-write).

- New packages **`NDSharp.Frame`** (immutable typed columns, `Index`/`RangeIndex`/MultiIndex, `Series`, `DataFrame`, the formatter, groupby/merge/reshape/CSV
  engines) and **`PySharp.Pandas`** (`pd.Series`, `pd.DataFrame`, `pd.Index`, `pd.MultiIndex`, `pd.read_csv`, `pd.merge`, `pd.concat`, `pd.pivot_table`, ...).
  Register with `PandasRegistration.Register(importer)`; the `pysharp` CLI, the JupyterNet kernel and the notebook runner do.
- **Printing is pandas'**: `repr`/`str` of Series, DataFrame, Index and MultiIndex are ports of `io/formats/format.py` (float trimming and scientific switch,
  `max_rows`/`min_rows`/`max_columns`/`width`, column dropping and wrapping, sparsified MultiIndex levels, `info()`, `describe()`, `to_string`, `to_html`).
- **Selection and assignment**: `[]`, attribute access, `loc`/`iloc`/`at`/`iat` (labels, positions, masks, slices, MultiIndex partial keys), enlargement,
  `drop`, `rename`, `assign`, `insert`, `set_index`, `reset_index`, `sort_values`, `sort_index`, `astype`.
- **Computation**: operators with index alignment and pandas' dtype rules, reductions that reproduce numpy's pairwise sums digit for digit, missing data
  (`fillna`, `dropna`, `where`, `replace`, ...), `apply`/`map`/`agg`, the `.str` accessor, `rolling`/`expanding` (pandas' Kahan-compensated algorithms ported),
  `rank`, `corr`/`cov`, numpy ufuncs on Series/DataFrame.
- **Shaping and IO**: `groupby` (agg, named aggregation, transform, apply, filter, cumulative ops), `merge`/`join`/`concat`, `pivot_table`, `pivot`, `melt`,
  `crosstab`, `stack`/`unstack`, `get_dummies`, `read_csv`/`to_csv`, `to_dict`/`from_dict`/`from_records`.
- **Plotting**: `df.plot()` / `df.plot.<line|bar|barh|hist|scatter|area>()` / `df.hist()` draw through `PySharp.Matplotlib` and follow pandas' defaults.
- **JupyterNet**: a cell whose last statement is an expression now shows its value like Jupyter does (DataFrames as HTML tables, other objects by `repr`), and
  `display(obj)` is available; pandas shows up to 20 columns in a notebook. See [JupyterNet/docs/pandas-in-notebooks.md](../JupyterNet/docs/pandas-in-notebooks.md).
- **Interpreter/numpy fixes found on the way**: `str(KeyError('x'))` is `'x'`; `np.random.default_rng().normal` uses numpy's exact ziggurat table (the old
  recomputed table differed in the last bit for most draws); `Conv.Converters` / `Conv.UfuncWrappers` / `Conv.DeferToOther` let other bindings take part in
  numpy interop.
- **Verification**: 30 golden snippets under `Oracle/pandas` (about 3000 lines of expected output produced by real pandas 3.0.6) plus the four samples
  `pandas_demo.py`, `pandas_analysis_demo.py`, `pandas_report_demo.py`, `pandas_rolling_demo.py`, whose output is byte-identical to CPython + pandas;
  18 native tests in `NDSharp.Frame.Tests`.
- **Packaging:** all `PySharp.*` and `NDSharp.*` packages are 2.3.0 (lockstep, 2.2.0 shipped the first four pandas phases); the 17 packages are in the local feed.
- **JSON, ewm, pie/box**: `to_json`/`read_json` (pandas' ujson encoding rules), `ewm(...).mean/std/var`, `plot.pie` and `plot.box`.
- **Categorical data**: `category` dtype (ordered or not), `pd.Categorical`, `pd.CategoricalDtype`, the `.cat` accessor, `pd.cut`/`pd.qcut` with `Interval` categories, categorical `groupby` (`observed=`), `value_counts` with unused categories, `CategoricalIndex`.
- **Datetime and time series**: `datetime64`/`timedelta64` columns and indexes, `Timestamp`/`Timedelta`/`NaT`, `pd.to_datetime`/`to_timedelta`/`date_range`/`timedelta_range`, date offsets, the `.dt` accessor, partial-string indexing, `resample`/`asfreq`/`shift(freq=)`/time-window `rolling`, `pd.Grouper(freq=)`, `read_csv(parse_dates=)` and date formats in `to_csv`/`to_json`, `df.plot()` with a datetime index.
- numpy: `Generator.choice(p=...)`. `datetime` objects now print microseconds like CPython; Python floats answer `.round()` / `.item()` / `.is_integer()` (np.float64 stand-in).
- **Time zones and periods**: tz-aware datetimes (`tz_localize`/`tz_convert`, DST-aware `date_range`/offsets/resample, `utc=True`, offset strings), `Period`/`PeriodIndex`/`period_range` with fiscal frequencies, `to_period`/`to_timestamp`.
- **`query`/`eval`/`pd.eval`** and **`plot.kde`**; numpy `Generator.exponential`/`gamma`/`poisson` (bit-exact with numpy).
- The Index repr wraps and justifies exactly like pandas (`format_object_summary` ported).
- Known gaps (see the plan): nullable dtypes, `describe(include=...)`, `interpolate`, multiple-of-unit and business-day periods.

