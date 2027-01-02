using PySharpLib;
using PySharpLib.Interpretation;
using PySharpLib.Runtime;
using Xunit;

namespace PySharp.Tests;

public sealed class ExecutionLimitsTests
{
    private static PyEngine Restricted(TextWriter? output = null)
    {
        var engine = new PyEngine(output ?? TextWriter.Null);
        engine.Interp.AllowHostAccess = false;
        return engine;
    }

    [Theory]
    [InlineData("import os")]
    [InlineData("import sys")]
    [InlineData("import subprocess")]
    [InlineData("import socket")]
    [InlineData("import shutil")]
    [InlineData("import pathlib")]
    [InlineData("import tempfile")]
    [InlineData("import ctypes")]
    [InlineData("import clr")]
    [InlineData("import System")]
    [InlineData("from System.IO import File")]
    [InlineData("import importlib")]
    [InlineData("import urllib.request")]
    [InlineData("import pickle")]
    [InlineData("import inspect")]
    [InlineData("import asyncio")]
    [InlineData("from os import environ")]
    [InlineData("m = __import__('os')")]
    [InlineData("exec('import os')")]
    [InlineData("eval(\"__import__('os')\")")]
    [InlineData("__import__('C:/temp/evil')")]
    [InlineData("__import__('..evil')")]
    public void RestrictedScriptCannotImportWhatReachesTheComputer(string code)
    {
        var error = Assert.Throws<PyRaise>(() => Restricted().Run(code));
        Assert.Contains("not allowed by the host", error.Message);
    }

    [Theory]
    [InlineData("open('x.txt', 'w')")]
    [InlineData("import builtins\nbuiltins.open('x.txt')")]
    public void RestrictedScriptCannotOpenFiles(string code)
    {
        var error = Assert.Throws<PyRaise>(() => Restricted().Run(code));
        Assert.Contains("not allowed by the host", error.Message);
    }

    [Theory]
    [InlineData("x = object.__subclasses__()")]
    [InlineData("class A:\n    pass\nx = A.__subclasses__()")]
    [InlineData("x = getattr(Exception, '__subclasses__')()")]
    public void RestrictedScriptCannotWalkTheClasses(string code)
    {
        new PyEngine(TextWriter.Null).Run("import subprocess, socket"); // another engine of the same host
        var error = Assert.Throws<PyRaise>(() => Restricted().Run(code));
        Assert.Contains("not allowed by the host", error.Message);
    }

    [Fact]
    public void RestrictedScriptStillComputes()
    {
        var output = new StringWriter();
        Restricted(output).Run("""
            import math, json, re, datetime, collections, itertools, random, decimal, io
            from functools import reduce
            print(math.sqrt(16), json.dumps([1]), reduce(lambda a, b: a + b, [1, 2, 3]))
            """);
        Assert.Equal("4.0 [1] 6", output.ToString().Trim());
    }

    [Fact]
    public void AModuleLoadedBeforeTheLimitIsStillRefused()
    {
        var engine = new PyEngine(TextWriter.Null);
        engine.Run("import os");
        engine.Interp.AllowHostAccess = false;
        Assert.Throws<PyRaise>(() => engine.Run("import os"));
    }

    [Fact]
    public void TheHostCanAllowAModule()
    {
        var engine = Restricted();
        engine.Interp.AllowedModules.Add("sys");
        engine.Run("import sys");
    }

    [Fact]
    public void DiskModulesComeOnlyFromTheHostFolders()
    {
        var folder = Directory.CreateTempSubdirectory("pysharp-limits-").FullName;
        try
        {
            var listed = Directory.CreateDirectory(Path.Combine(folder, "listed")).FullName;
            var other = Directory.CreateDirectory(Path.Combine(folder, "other")).FullName;
            File.WriteAllText(Path.Combine(listed, "seen.py"), "value = 7\n");
            File.WriteAllText(Path.Combine(listed, "sneaky.py"), "import os\n");
            File.WriteAllText(Path.Combine(other, "hidden.py"), "value = 1\n");
            var engine = Restricted();
            engine.Importer.SearchPaths.Add(listed);
            engine.Interp.AllowedModules.Add("sys");

            engine.Run("import seen\nassert seen.value == 7");
            Assert.Throws<PyRaise>(() => engine.Run("import sneaky")); // the host's own file obeys the limit too
            Assert.Throws<PyRaise>(() => engine.Run($"import sys\nsys.path.append(r'{other}')\nimport hidden"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("pandas", "import pandas as pd\npd.read_csv('x.csv')")]
    [InlineData("pandas", "import pandas as pd\npd.DataFrame({'a': [1]}).to_csv('x.csv')")]
    [InlineData("sqlite3", "import sqlite3\nsqlite3.connect(':memory:')")]
    public void AnAllowedAddOnModuleStillCannotReachFiles(string module, string code)
    {
        var engine = Restricted();
        PySharpLib.Numpy.NumpyRegistration.Register(engine.Importer);
        PySharpLib.Pandas.PandasRegistration.Register(engine.Importer);
        PySharpLib.Sqlite3.Sqlite3Registration.Register(engine.Importer);
        engine.Interp.AllowedModules.Add(module);
        var error = Assert.Throws<PyRaise>(() => engine.Run(code));
        Assert.Contains("not allowed by the host", error.Message);
    }

    [Theory]
    [InlineData("plt.plot([1, 2], marker='@@'); plt.savefig(io.BytesIO())", "marker style")]
    [InlineData("plt.get_cmap('nope')", "cmap")]
    public void PlottingErrorsReachPythonAsValueError(string statement, string message)
    {
        var output = new StringWriter();
        var engine = Restricted(output);
        PySharpLib.Numpy.NumpyRegistration.Register(engine.Importer);
        PySharpLib.Matplotlib.MatplotlibRegistration.Register(engine.Importer);
        engine.Interp.AllowedModules.Add("matplotlib");
        engine.Interp.AllowedModules.Add("io");
        engine.Run($"import io\nimport matplotlib.pyplot as plt\ntry:\n    {statement}\nexcept ValueError as e:\n    print(e)");
        Assert.Contains(message, output.ToString());
    }

    [Fact]
    public void RestrictedScriptCanUseNumpy()
    {
        var output = new StringWriter();
        var engine = Restricted(output);
        PySharpLib.Numpy.NumpyRegistration.Register(engine.Importer);
        engine.Run("import numpy as np\nprint(int(np.arange(4).sum()))");
        Assert.Equal("6", output.ToString().Trim());
    }

    [Fact]
    public void NoAttributeOfTheAllowedModulesIsADotNetNull()
    {
        var engine = Restricted();
        PySharpLib.Numpy.NumpyRegistration.Register(engine.Importer);
        PySharpLib.Pandas.PandasRegistration.Register(engine.Importer);
        PySharpLib.Sqlite3.Sqlite3Registration.Register(engine.Importer);
        PySharpLib.Matplotlib.MatplotlibRegistration.Register(engine.Importer);
        foreach (var module in new[] { "pandas", "sqlite3", "matplotlib", "socket", "datetime", "pathlib", "os" })
            engine.Interp.AllowedModules.Add(module);
        var nulls = new List<string>();
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);

        void Walk(PyDict members, string path, int level)
        {
            foreach (var (key, value) in members.Entries.ToList())
            {
                var name = $"{path}.{key}";
                if (value is null) nulls.Add(name);
                else if (level < 3 && seen.Add(value))
                {
                    if (value is PyModule m) Walk(m.Dict, name, level + 1);
                    else if (value is PyClass c) Walk(c.Dict, name, level + 1);
                    else if (value is PyInstance i) Walk(i.Dict, name, level + 1);
                }
            }
        }

        foreach (var name in engine.Interp.AllowedModules)
            Walk(engine.Importer.ImportAbsolute(engine.Interp, name).Dict, name, 1);

        Assert.Empty(nulls);
    }

    [Fact]
    public void TheMissingTokenOfContextVarsIsAnObject()
        => Restricted().Run("import contextvars\ntype(contextvars.Token.MISSING)");

    [Theory]
    [InlineData("x = []\nfor i in range(2000000):\n    x = [x]\nrepr(x)")]
    [InlineData("a = []\nb = []\nfor i in range(2000000):\n    a = [a]\n    b = [b]\na == b")]
    [InlineData("import json\nx = []\nfor i in range(2000000):\n    x = [x]\njson.dumps(x)")]
    [InlineData("import copy\nx = []\nfor i in range(2000000):\n    x = [x]\ncopy.deepcopy(x)")]
    [InlineData("x = ()\nfor i in range(2000000):\n    x = (x,)\nd = {x: 1}")]
    [InlineData("t = int\nfor i in range(2000000):\n    t = (t,)\nisinstance(1, t)")]
    [InlineData("exec('x = ' + '(' * 100000 + '1' + ')' * 100000)")]
    public void DeepNestingRaisesInsteadOfEndingTheProcess(string code)
    {
        // without any limit: a stack overflow would take the host with it. The depth is far beyond what 64 MB of stack holds, however small the
        // optimised frames are
        var error = Assert.Throws<PyRaise>(() => new PyEngine(TextWriter.Null).Run(code));
        Assert.Contains("RecursionError", error.Message);
    }

    [Theory]
    [InlineData("x = sum(range(10**11))")]
    [InlineData("x = list(range(10**10))")]
    [InlineData("x = sorted(range(10**10))")]
    [InlineData("x = max(range(10**11), key=lambda v: v)")]
    [InlineData("x = reversed(range(10**10))")]
    [InlineData("import re\nre.match('(a+)+$', 'a' * 40 + '!')")]
    public void NativeLoopsAndRegexesStopAtTheTimeLimit(string code)
    {
        var engine = new PyEngine(TextWriter.Null);
        engine.Interp.CallTimeLimit = TimeSpan.FromMilliseconds(300);
        Assert.Throws<PyTimeLimitException>(() => engine.Run(code));
    }

    [Theory]
    [InlineData("x = 10 ** 10 ** 9")]
    [InlineData("x = pow(10, 10 ** 9)")]
    [InlineData("import math\nx = math.factorial(10 ** 6)")]
    [InlineData("x = 1 << 10 ** 9")]
    [InlineData("x = 3\nfor i in range(64):\n    x = x * x")]
    public void HugeIntegersAreRefusedUnderALimit(string code)
    {
        var error = Assert.Throws<PyRaise>(() => Restricted().Run(code));
        Assert.Contains("integer too large", error.Message);
    }

    [Theory]
    [InlineData("-")]
    [InlineData("not ")]
    public void ALongChainOfOperatorsDoesNotEndTheProcess(string operation)
    {
        try { new PyEngine(TextWriter.Null).Run($"exec('x = ' + '{operation}' * 100000 + '1')"); }
        catch (PyRaise) { } // RecursionError is as good as a result
    }

    [Fact]
    public void UnexpectedDotNetErrorsArePythonErrors()
    {
        var output = new StringWriter();
        Restricted(output).Run("try:\n    x = 'a' * 10**10\nexcept Exception as e:\n    print('caught')");
        Assert.Equal("caught", output.ToString().Trim());
        Assert.Throws<PyRaise>(() => Restricted().Run("x = 'a' * 10**10"));
    }

    [Fact]
    public void RecursionInsideExceptHandlersDoesNotEndTheProcess()
    {
        var engine = new PyEngine(TextWriter.Null);
        engine.Interp.CallTimeLimit = TimeSpan.FromSeconds(2);
        const string code = "def f():\n    try:\n        f()\n    except RecursionError:\n        f()\nf()";
        var error = Record.Exception(() => engine.Run(code));
        Assert.True(error is PyRaise or PyTimeLimitException, error?.GetType().Name);
    }

    [Fact]
    public void RecursiveGeneratorsHaveTheSameDepthLimit()
    {
        var error = Assert.Throws<PyRaise>(() => Restricted().Run("def g(n):\n    yield from g(n + 1)\nnext(g(0))"));
        Assert.Contains("recursion", error.Message);
    }

    public sealed class HostObject { public int Value => 5; }

    [Theory]
    [InlineData("t = host.GetType()")]
    public void HostObjectsDoNotHandOutReflection(string code)
    {
        var engine = Restricted();
        engine.SetVariable("host", new HostObject());
        engine.Run("assert host.Value == 5");
        var error = Assert.Throws<PyRaise>(() => engine.Run(code));
        Assert.Contains("reflection", error.Message);
    }

    [Theory]
    [InlineData("while True:\n    pass")]
    [InlineData("for i in range(10**12):\n    pass")]
    [InlineData("x = [0 for i in range(10**12)]")]
    [InlineData("x = sum(i for i in range(10**12))")]
    [InlineData("try:\n    while True:\n        pass\nexcept:\n    pass")]
    [InlineData("try:\n    while True:\n        pass\nexcept BaseException:\n    pass")]
    [InlineData("while True:\n    try:\n        x = 1\n    finally:\n        continue")]
    [InlineData("def g():\n    while True:\n        pass\n    yield 1\nnext(g())")]
    [InlineData("exec('while True: pass')")]
    [InlineData("import time\ntime.sleep(60)")]
    public void CallThatRunsTooLongIsStoppedAndCannotBeCaught(string code)
    {
        var engine = new PyEngine(TextWriter.Null);
        engine.Interp.CallTimeLimit = TimeSpan.FromMilliseconds(300);
        Assert.Throws<PyTimeLimitException>(() => engine.Run(code));
    }

    [Fact]
    public async Task TheLimitHoldsForRunAsync()
    {
        var engine = new PyEngine(TextWriter.Null);
        engine.Interp.CallTimeLimit = TimeSpan.FromMilliseconds(300);
        await Assert.ThrowsAsync<PyTimeLimitException>(async () => await engine.RunAsync("while True:\n    pass"));
    }

    [Fact]
    public void EveryCallFromTheHostGetsItsOwnTime()
    {
        var engine = new PyEngine(TextWriter.Null);
        engine.Interp.CallTimeLimit = TimeSpan.FromMilliseconds(300);
        Assert.Throws<PyTimeLimitException>(() => engine.Run("while True:\n    pass"));
        Thread.Sleep(350);
        engine.Run("x = 1");
    }

    [Fact]
    public void EverythingIsAllowedByDefault()
    {
        var engine = new PyEngine(TextWriter.Null);
        engine.Run("import os, sys, subprocess");
        Assert.True(engine.Interp.AllowHostAccess);
        Assert.Null(engine.Interp.CallTimeLimit);
    }
}
