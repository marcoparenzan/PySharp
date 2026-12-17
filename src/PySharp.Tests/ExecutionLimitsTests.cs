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

    [Fact]
    public void RestrictedScriptCanUseNumpy()
    {
        var output = new StringWriter();
        var engine = Restricted(output);
        PySharpLib.Numpy.NumpyRegistration.Register(engine.Importer);
        engine.Run("import numpy as np\nprint(int(np.arange(4).sum()))");
        Assert.Equal("6", output.ToString().Trim());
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
