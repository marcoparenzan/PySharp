# PySharp — Open points

Suite-wide points are in [../ScienceSharp/OPENPOINTS.md](../ScienceSharp/OPENPOINTS.md). Older work lists: [TODO.md](TODO.md), [ROADMAP.md](ROADMAP.md).

| # | Point | Status |
| --- | --- | --- |
| P-26 | **A Python function is not converted to a .NET delegate (2027-01-02).** A script cannot pass a function where a .NET method takes a `Func<>`; only .NET method groups convert. Found with `electromagnetics`, which works around it inside the library (`Sampled`: collect the arguments, compute them in Python, repeat). | open |
| P-25 | **Gaps found by the time series course (2027-01-01).** Missing: `np.r_`, `np.delete`, `datetime.strptime`. Observed, not isolated: `plt.tight_layout()` raised "missing required argument" in a figure mixing subplot grids (`(2,1,1)` with `(2,2,3)`). The lessons work around all four. | open |
| P-24 | **Gaps found by the linear algebra course (2026-12-29).** Added: `quiver` (2D and 3D), `fill`, `Poly3DCollection` face colour lists; `kron`, `vdot`, `tril`, `triu`, `vander`, `row_stack`, `linalg.matrix_power`, `qr`, `cholesky`, `cond`; `.real`/`.imag` on float, int and bool, `float.conjugate`. Fixed: `eigh`, `eigvalsh` and `svd` of complex matrices were wrong. Versions: `PySharp.Interpreter` preview.13, `PySharp.Numpy` preview.12, `PySharp.Matplotlib` preview.11, kernel preview.15, `pysharp` preview.19. **Open:** `matplotlib.animation`; checked against the C# lessons and unit tests, not against NumPy. | done, remainder open |
| P-23 | **Science modules for the electronics course (2026-12-21).** `scipy` (subset), `circuits`, `cmath`, `IPython.display`, more numpy; see the release notes. **Open:** `scipy` is small and its results were checked against the MatSharp versions of the lessons and a few exact values, not against SciPy; no `std` of complex arrays; `np.random` streams differ from MATLAB, so Monte Carlo figures differ from the MatSharp lessons. | done, remainder open |
| P-22 | **Typed arrays and `params` from Python (2026-12-13, merged 2026-12-13).** The CLR bridge calls methods with a `params` array or span, so `Transpose()` and `Reshape(2, 3)` of `MathemaSharp.Arrays.NDArray<T>` work. `DataFrame.corr`/`cov` follow the pair order of pandas. | Merged and published 2026-12-13 |
| P-21 | **Stdlib gaps from the AzureIoTForge device agent (2026-11-11).** `datetime.now(tz)` and aware `isoformat`, `os.replace`, `hmac.compare_digest`, `Timer.join`, `bytes.fromhex`, the new `pysharp_signing` module (ECDSA P-256/P-384, RSA-PSS; no Ed25519), `!=` derived from `__eq__`, `open()` on a locked file raising `OSError`/`PermissionError`. Suite: 1700 passed, 13 skipped, 0 failed (log `pysharp-test-20261111.log`). Source and feed version `2.5.1-net11-preview.10` (packed 2026-11-11 after the last source edit). **Open:** `importlib.util.spec_from_file_location`/`module_from_spec`, `importlib.reload`, `urllib.request.urlopen`. | done, remainder open |
| P-17 | Task.cancelling/uncancel andpre-start cancellation fixed fordeclaredPython3.12 (1546passed/13skipped,5newtests);FastAPI/anyio restored. 3.13+pending-cancel rescission,completeasyncio semantics andpost-changegate notclaimed yet. | verified scoped fix |
| P-20 | **`PySharpLib` references `MathemaSharp.Core` (2026-11-07).** The math module no longer keeps its own numerics: `erf` (it was Abramowitz-Stegun, about 1e-7), the new `erfc`, `gamma`, `lgamma` (it was `Log(Abs(Gamma(x)))`), `expm1` and `log1p` (they were `Exp(x) - 1` and `Log(1 + x)`, which lose every digit below 1e-16) are `MathemaSharp.Core.SpecialFunctions`; `hypot` folds `GenericMath.Hypot` (no overflow in the squares). The errors are CPython's: `gamma` and `lgamma` at a pole raise `ValueError`, an out-of-range result raises `OverflowError`, `log1p(x <= -1)` raises `ValueError`. Checked against real CPython by `Oracle/math/M1_special_functions` (57 lines, exact) and the whole suite (1674 passed, 13 skipped). Also fixed here: `format(float('inf'), '.12g')` printed `Infinity`. **Not done** (still local in PySharpLib): `statistics`, `random`, the complex type, `decimal` (backed by `System.Decimal`) and `mathema` (reflection, from before .NET 11 was required). Packing PySharp now needs `MathemaSharp.Core` of a matching version in the feed (version `2.6.1-net11-preview.4`, not packed). | done, remainder open |
| P-19 | **Kernel renamed (2026-11-06).** `JupyterSharp.Kernels.PySharp` is now `PySharp.JupyterSharp.Kernel` (project, folder, namespace, package id; tests `PySharp.JupyterSharp.Kernel.Tests`, 8 pass, 1 skipped): the library implements its kernel, JupyterSharp only loads plugins (the host finds them by folder, so the assembly name does not matter). Updated: `PySharp.slnx`, JupyterSharp `build/package-extension.ps1`, the `ops/*PySharpKernel*.cs` scripts of MathemaSharp, the living documents. The old package `JupyterSharp.Kernels.PySharp` in the feed is obsolete; the next pack publishes `PySharp.JupyterSharp.Kernel`. The pending `namespace PySharp.JupyterSharp` hides `JupyterSharp.*` inside the project: use `global::JupyterSharp...` where a name is written in full. | done |
| P-18 | **numpy reductions on the shared kernels (common-core step 2)**, are now in NDSharp (`KernelPath`, which references `MathemaSharp.Kernels`; PySharp.Numpy just calls NDSharp), cover every real dtype including float16, any axes, any layout, `dtype=`, and also `argmax`/`argmin`, `any`/`all`, `count_nonzero`, `diff`, `median`, `quantile` and the whole `nan*` family. Open: `ptp`, `cov`, `sort` and the rest still run only in the NDSharp engine; the equivalence tests compare with NDSharp, not with CPython/NumPy (not installed here). | open |
| P-16 | Common-core step 0: NumpyArrayViews host adapter implemented and unit/in-interpreter tested. Source NDSharp dependency replaces numpy package pin; 28 dtype byte checks and Mat/Python storage round-trip passed; complete ecosystem gate and cross-language arithmetic corpus pending. Shared writes require synchronization; Base/Tag identity not transferred. | partial |
| P-1 | **VS Code extension** `marcoparenzan.pysharp` 0.1.0 is built and installed (run file, selection, REPL, install package, status bar). Open: diagnostics from `pysharp` errors, IntelliSense, debugger, and a click-through test in VS Code (only the command-building code is unit-tested, 8 tests). | partly done |
| P-2 | The kernel plugin `PySharp.JupyterSharp.Kernel` is not packed into the feed, and references `JupyterSharp.Kernels.Abstractions` `0.3.1-net11-preview.2` while the host is at `.3`. | open |
| P-3 | `pysharp` was updated globally from 2.5.0 to `2.5.1-net11-preview.4` on 2026-10-30. Note: `pysharp --version` prints the assembly version `2.5.1.0`, not the package version. | done |
| P-4 | libtorch and OpenCV natives are no longer bundled in the VS Code extension (`PySharpExternalNatives=true` in `PySharp.JupyterSharp.Kernel.csproj`); `ScienceSharp\Install-Natives.ps1` restores them into the NuGet cache. The default build (the gate's) still bundles them. | done on Windows |
| P-5 | The repo has uncommitted changes (renames, deletions in `NDSharp.Frame.Tests`, README and ROADMAP edits). Needs a commit plan. | open |
| P-6 | 13 tests are skipped: 12 need a PostgreSQL server, 1 downloads pretrained weights. Skips are reported, not counted as passed. | accepted |
| P-7 | `README.md` still has a long block of integration notes at the top (the "Science source-plot integration profile"). It should move to ARCHITECTURE.md. | open |
| P-8 | The README and several plan files still say "JupyterNet" (historical). The current name is JupyterSharp. | open |
| P-9 | `ctypes` on system DLLs works on Windows only. Linux and macOS are untested for the whole interpreter. | open |
| P-10 | Language gaps are tracked in the `Xfail` corpus (`PySharp.Tests/Corpus/CorpusTests.cs`) and in [ROADMAP.md](ROADMAP.md). | tracked |
| P-11 | `config.json` with a device key must stay out of git (`.gitignore`); end-to-end X.509 auth test not done. | open |
| P-12 | Extract `PySharpLib` as a standalone NuGet library and verify it pulls nothing from the host (from TODO.md). | open |
| P-13 | On first `import torch`, TorchSharp copies about 250 MB of native files from the NuGet cache into a `cpu` folder next to its `TorchSharp.dll`, which is inside the extension folder. That is TorchSharp's own mechanism (its "consolidate native binaries" step); it does not change the package size but doubles the disk use per installed extension version. | known |
| P-14 | OpenCV natives exist only for Windows: `NDSharp.Image` references only `OpenCvSharp4.runtime.win`. On Linux and macOS `import cv2` cannot work, and the kernel says so instead of asking for an install. | open |
| P-15 | The package versions in `ScienceSharp\Install-Natives.ps1` (libtorch-cpu 2.10.0, TorchSharp 0.107.0, OpenCvSharp4.runtime.win 4.11.0.20250507) are written by hand and must follow `PySharpLib.Torch.csproj` and `NDSharp.Image`. | open |

## Fixed: exceptions across many frames (2026-12-17)

`except`, `finally` and `__exit__` ran inside a .NET `catch` or `finally` block, where the stack of the error is still
in use: `except RecursionError` could not catch, and about a thousand recursive `try` blocks ended the process with a
stack overflow. Now no Python code runs inside those blocks (`DeepExceptionTests`). Run the tests in Release too: the
overflow appeared only there.

## Open: CodeSharp adapter

- Interrupting a running script (cancellation token into the interpreter) is not possible yet; the adapter does not claim `LanguageCapabilities.Cancellation`.

## Script limits (2026-12-17)

- `AllowHostAccess` and `CallTimeLimit`: see USAGE.md. Not covered: memory, one long native operation, process
  isolation. A module added to `AllowedModules` (or registered by a new plug-in) must call `DemandHostAccess` before it
  reaches the computer. The limits have tests, not an independent security review.
- Second pass (2026-12-17), by the same author, with hostile scripts: deep nesting ended the host process, native loops,
  regular expressions and huge integers ignored the time limit, and internal .NET errors reached the host. Fixed, with
  tests. Still open: single operations on large data, memory, and a review by someone else.

## Course notebooks (2026-12-23, branch `agent/course-notebooks-20261223`, uncommitted)

- Added for the Utopia Forge course notebooks (10/10 run on the `pysharp` kernel): `sqlite3` in the kernel, `xml.etree.ElementTree`, `dataclasses` (`replace`, `field`, `asdict`, `astuple`, frozen hash), `set`/`dict.keys` ordering, `inspect.getsource` on classes, `Counter` as a dict subclass, user `__eq__`/`__hash__` as keys, stable `sorted(reverse=True)`, `float.__round__`, `re.Match.lastindex/lastgroup`, pandas `sample`/`explode`/`itertuples`/`agg(axis=1)`/dict-of-dicts, numpy `Generator.weibull/lognormal/binomial` and in-place `shuffle(list)`, matplotlib `Legend.remove` and `axvline(Timestamp)`.
- Closed 2026-12-23 (Numpy `.11`): legacy `np.random.seed/rand/randn/random/uniform/normal/standard_normal/randint/choice/shuffle/permutation` and `RandomState(seed)` draw numpy's exact values for an integer seed (Oracle `P13_legacy_random`). Not covered: seeding with an array, `choice(p=, replace=False)`, `randint` with a dtype narrower than 32 bits (NotImplementedError), other legacy distributions.
- Still open: `DataFrame.sample(weights=)` and `axis=1` raise `NotImplementedError`; no object/string ndarrays; pandas HTML does not truncate with `max_colwidth` and pivots lose `columns.name`; the packages still need a new `-net11-preview.n` version before packing (NDSharp also changed).

Published 2026-12-23 on the public feed: `PySharp.Interpreter 2.6.1-net11-preview.12`, `PySharp.Numpy .10`, `PySharp.Pandas .7`, `PySharp.Matplotlib .10`, `PySharp.JupyterSharp.Kernel 0.1.1-net11-preview.13`, `PySharp 2.5.1-net11-preview.17` (with NDSharp `2.8.1-net11-preview.7`).
