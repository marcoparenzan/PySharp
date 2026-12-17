using PySharpLib;
using PySharpLib.Interpretation;
using PySharpLib.Runtime;
using Xunit;

namespace PySharp.Tests;

/// <summary>Exceptions that cross many frames: a stack overflow here ends the whole process, so it must not happen.</summary>
public sealed class DeepExceptionTests
{
    private static string Run(string code)
    {
        var output = new StringWriter();
        new PyEngine(output).Run(code);
        return output.ToString().Replace("\r\n", "\n");
    }

    private static async Task<string> RunAsync(string code)
    {
        var output = new StringWriter();
        await new PyEngine(output).RunAsync(code);
        return output.ToString().Replace("\r\n", "\n");
    }

    private const string DeepNesting = "x = []\nfor i in range(200000):\n    x = [x]\n";

    [Theory]
    [InlineData("try:\n    repr(x)\nexcept RecursionError:\n    print('ok')\n")]
    [InlineData("def f():\n    try:\n        repr(x)\n    except (ValueError, RecursionError) as e:\n        print('ok')\n    finally:\n        print('done')\nf()\n")]
    public void TheScriptCatchesRecursionErrorFromTheStackGuard(string code) => Assert.StartsWith("ok\n", Run(DeepNesting + code));

    [Theory]
    [InlineData("def f():\n    try:\n        f()\n    except ValueError:\n        pass\n")]
    [InlineData("def f():\n    try:\n        f()\n    finally:\n        len([])\n")]
    [InlineData("def f():\n    try:\n        f()\n    except RecursionError:\n        raise\n")]
    [InlineData("class C:\n    def __enter__(self):\n        return self\n    def __exit__(self, *a):\n        return False\ndef f():\n    with C():\n        f()\n")]
    public void EndlessRecursionThroughHandlersEndsInRecursionError(string definition)
        => Assert.Equal("ok\n", Run(definition + "try:\n    f()\nexcept RecursionError:\n    print('ok')\n"));

    [Fact]
    public async Task TheSameHoldsForRunAsync()
        => Assert.Equal("ok\n", await RunAsync(
            "def f():\n    try:\n        f()\n    except ValueError:\n        pass\ntry:\n    f()\nexcept RecursionError:\n    print('ok')\n"));

    [Fact]
    public void TheTimeLimitCrossesManyTryBlocks()
    {
        var engine = new PyEngine(TextWriter.Null);
        engine.Interp.CallTimeLimit = TimeSpan.FromMilliseconds(300);
        Assert.Throws<PyTimeLimitException>(() => engine.Run(
            "def f(n):\n    try:\n        if n:\n            f(n - 1)\n        while True:\n            pass\n    finally:\n        pass\nf(900)\n"));
    }

    [Fact]
    public void FinallyAndElseKeepTheirOrder()
        => Assert.Equal("body\nelse\nfinally\n1\ncaught\nfinally\n2\n", Run("""
            def f(fail):
                try:
                    if fail:
                        raise KeyError('k')
                    print('body')
                except KeyError:
                    print('caught')
                    return 2
                else:
                    print('else')
                    return 1
                finally:
                    print('finally')
            print(f(False))
            print(f(True))
            """));

    [Fact]
    public void WithSeesTheExceptionAndCanSuppressIt()
        => Assert.Equal("exit KeyError\nafter\nexit None\n3\n", Run("""
            class C:
                def __enter__(self):
                    return self
                def __exit__(self, kind, value, tb):
                    print('exit', kind.__name__ if kind else None)
                    return True
            with C():
                raise KeyError('k')
            print('after')
            def f():
                with C():
                    return 3
            print(f())
            """));
}
