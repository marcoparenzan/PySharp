# PySharp — Usage

## Installation

### Prerequisites

- **.NET 11 SDK.** PySharp targets `net11.0` only.
- Internet access only for `pysharp install` (it downloads pure-Python wheels from PyPI).
- Windows for the `ctypes` module on system DLLs; the rest is cross-platform in principle (Linux and macOS are untested).

### As a global tool (`pysharp` on PATH)

From the suite installer:

```powershell
D:\Dev\Science\ScienceSharp\Install-Suite.ps1 -Tools
```

Or by hand, from the local feed:

```powershell
dotnet tool install --global PySharp --add-source D:\Dev\NuGetLocalFeed --prerelease
dotnet tool update  --global PySharp --add-source D:\Dev\NuGetLocalFeed --prerelease   # later
pysharp --version
```

From a checkout:

```powershell
cd src
dotnet pack PySharp/PySharp.csproj -c Release
dotnet tool install --global --add-source PySharp/bin/Release PySharp
```

A changed tool needs a new `<Version>` in `PySharp.csproj`, otherwise the NuGet cache keeps the old one.
Uninstall: `dotnet tool uninstall --global PySharp`.

### As a library

```powershell
dotnet add package PySharp.Interpreter --source D:\Dev\NuGetLocalFeed --prerelease
```

Companion packages: `PySharp.Numpy`, `.Pandas`, `.Matplotlib`, `.Cv2`, `.Pywt`, `.Torch`, `.Sqlite3`, `.Psycopg2`, `.Pyodbc`, `.Pip`.
Embedding (reference, run code, capture output, exchange data, inject .NET objects, trace hook) is documented in
[README.md](README.md#embedding-the-engine-in-a-net-app).

### Task cancellation reference

On `agent/py-task-cancellation`, Task.cancelling returns accepted requests minus
uncancel calls;uncancel clamps atzero anddoesnot undo alreadyrequested cancellation
under advertisedPython3.12 semantics. Cancel aftercompletion doesnot increment.
Run `python ops/TaskCancellationReference.py` withCPython3.11/3.12 forreference and
`dotnet test src/PySharp.Tests -c Release --filter FullyQualifiedName~TaskCancellationCountTests`
forfive lifecycle/signaturetests. No installedglobaltool updated.

### Typed array views from source

The source test suite also requires the sibling MatSharp checkout for test-only
cross-view coverage. Run `dotnet test src/PySharp.Tests -c Release` from PySharp.
This checks every declared NDSharp dtype and Mat/Python storage round-trips.

Use a project reference to `src/PySharpLib.Numpy/PySharpLib.Numpy.csproj` with the
sibling NDSharp checkout available; no updated package was produced.
`NumpyArrayViews.ToView<double>(pythonArray)` exports exact double storage.
`NumpyArrayViews.FromView(view, DType.Float64)` imports an ndarray without copying.
Inject its wrapper through `engine.SetVariable("shared", wrapper)` before `Run`;
each `Run` creates a new main module. Do not write shared storage during execution.
Scalar coercion, dtype conversion and original wrapper identity are not provided.

### In notebooks

JupyterSharp runs `pysharp` cells through the plugin `PySharp.JupyterSharp.Kernel` (`src/PySharp.JupyterSharp.Kernel`). Build it with
`dotnet run --file D:\Dev\Science\MathemaSharp\ops\BuildPySharpKernel.cs`, or use the packaged JupyterSharp VS Code extension, which bundles it.
From the NuGet feed, without this source tree: `ScienceSharp\Install-Kernels.ps1 -Kernels pysharp -Register`.
Cell state persists across cells; the last expression is echoed; DataFrames show as HTML; matplotlib figures show inline.

### Native libraries for `torch` and `cv2`

The default build (what the gate uses) bundles libtorch and OpenCV. The **VS Code extension and the `pysharp` tool package do not**, to keep them small (extension 43 MB instead of 153 MB; tool about 33 MB instead of 431 MB, and only win-x64, linux-x64 and osx-arm64). `dotnet pack -p:PySharpBundleNatives=true` on `src/PySharp` keeps everything in the tool package.
Install them once with `D:\Dev\Science\ScienceSharp\Install-Natives.ps1` (they go into the NuGet cache; `-Check` shows the state). TorchSharp finds libtorch there by
itself; the PySharp kernel plugin gives OpenCvSharp a resolver for the cache. Without them, a cell (or `pysharp run`, which exits with 1) that uses `torch` or `cv2` says what to run. OpenCV is Windows-only.
To build a plugin without the big natives yourself: `dotnet publish -p:PySharpExternalNatives=true` on `src/PySharp.JupyterSharp.Kernel`.

### In VS Code

| What | State |
| --- | --- |
| Run the current file | A task, `PySharp: run current file` ([.vscode/tasks.json](.vscode/tasks.json)), or Code Runner with `"python": "pysharp run"`. |
| Notebooks | Through the JupyterSharp extension, cell language `pysharp`. Works. |
| **PySharp extension** `marcoparenzan.pysharp` (in `vscode-extension/`) | Built, 0.1.0: `.pys` language with Python highlighting; Run File, Run Selection or Line, Start REPL, Install Package, status bar version. Diagnostics, IntelliSense and a debugger are not there. |

The official Python extension cannot use PySharp as its interpreter: it expects a real CPython it can introspect.

## Commands

```text
pysharp run <file.py> [args…]       run a script; the script's folder and ./site-packages go on sys.path
pysharp install <requirement>       install a pure-Python package into ./site-packages
                                    (PyPI name==version, a local .whl, or --find-links <folder>)
pysharp repl                        interactive REPL (multi-line input supported)
pysharp --help | --version
```

## First steps

```powershell
pysharp run hello.py
pysharp install paho-mqtt==2.1.0
pysharp repl
```

The language coverage, verified scenarios and known gaps are in [README.md](README.md#what-the-language-supports) and
[ROADMAP.md](ROADMAP.md). What is still undecided is in [OPENPOINTS.md](OPENPOINTS.md).

## Running scripts you do not fully trust

For a host that embeds the interpreter. Both limits are off by default. `PySharp.Interpreter` `2.6.1-net11-preview.8`
and newer:

```csharp
var engine = new PyEngine(output);
engine.Interp.AllowHostAccess = false;                   // only the modules that compute; no open
engine.Importer.SearchPaths.Add(scriptsFolder);          // the only folder .py files are imported from
engine.Interp.CallTimeLimit = TimeSpan.FromSeconds(2);   // for each call from the host
engine.Interp.AllowedModules.Add("sys");                 // grant one more module: it grants what the module does
```

With `AllowHostAccess = false`:

- imports are limited to `Interp.AllowedModules` (math, json, re, datetime, collections, itertools, numpy and the other
  modules that only compute) and to `.py` files under `Importer.SearchPaths`, whatever the script does to `sys.path`;
  these files obey the same limits;
- `open`, the file functions of pandas, matplotlib, cv2 and torch, and the database `connect` functions raise
  `PermissionError`;
- `__subclasses__` and .NET reflection types from host objects are refused.

A call over `CallTimeLimit` throws `PyTimeLimitException`, which the script cannot catch. The time is checked between
statements, calls, comprehension steps and each item a built-in function takes from an iterable, and it is the match
timeout of regular expressions. Under either limit, integers over a million bits are refused. One long operation on data
already in memory (padding or joining a huge string, a large array) is still not interrupted. Memory is not limited, and
what the methods of an object given by the host do is the host's business. This is not a sandbox for hostile code: for
that, run it in a separate process or container.

## What the host has to catch

`Run`, `RunAsync`, `RunModule` and `Call` throw:

| Exception | When |
| --- | --- |
| `PySyntaxError` | the source does not parse |
| `PyRaise` | any Python exception, including an internal .NET error (as `RuntimeError`, `OverflowError`, …) and too deep recursion or nesting (`RecursionError`), with or without limits |
| `PyTimeLimitException` | the call ran over `CallTimeLimit` |
| `OperationCanceledException` | the host cancelled |

Without the limits, a `PyRaise` made from a .NET error carries the original in `clr_exception`. A script can catch these
errors with `except`. An error PySharp does not turn into one of these is a defect: please report it.

## Build and test from source

```powershell
cd src
dotnet build PySharp.slnx -c Release
dotnet test PySharp.Tests -c Release       # 1507 passed, 13 skipped at the last gate (12 need PostgreSQL, 1 a model download)
```
