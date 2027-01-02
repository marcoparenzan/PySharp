// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

using PySharpLib;

namespace PySharp.Tests.ClrFixtures
{
    public delegate double Shape(double x, double y);

    public static class Callbacks
    {
        public static int Apply(Func<int, int> f, int x) => f(x);
        public static double Evaluate(Shape f) => f(3, 4);
        public static void Each(int[] values, Action<int> act) { foreach (var v in values) act(v); }
        public static double Sum(Func<double, double[]> f) => f(2).Sum();
        public static string Text(Func<string> f) => f();
        public static object? Anything(Func<object?> f) => f();
        public static string Which(Func<int, int> one) => "one";
        public static string Which(Func<int, int, int> two) => "two";
        public static int OnThread(Func<int, int> f) => Task.Run(() => f(20)).Result;
        public static Func<int, int>? Kept;
        public static void Keep(Func<int, int> f) => Kept = f;
        public static int CallKept(int x) => Kept!(x);
        public static int[] Sorted(int[] values, Comparison<int> order) { var copy = (int[])values.Clone(); Array.Sort(copy, order); return copy; }
    }
}

namespace PySharp.Tests.M11_Interop
{
    /// <summary>Python callables passed where .NET expects a delegate.</summary>
    public class ClrDelegateTests
    {
        private static string Run(string source)
        {
            var writer = new StringWriter();
            var path = typeof(ClrFixtures.Callbacks).Assembly.Location.Replace("\\", "/");
            new PyEngine(writer).Run($"import clr\nclr.AddReference(\"{path}\")\nfrom PySharp.Tests.ClrFixtures import Callbacks\n" + source);
            return writer.ToString().TrimEnd('\n');
        }

        [Fact]
        public void Lambdas_functions_and_closures()
            => Assert.Equal("6 15 12", Run("""
                def triple(x):
                    return x * 3
                offset = 10
                print(Callbacks.Apply(lambda x: x + 1, 5), Callbacks.Apply(triple, 5), Callbacks.Apply(lambda x: x + offset, 2))
                """));

        [Fact]
        public void Bound_methods_instances_builtins_and_classes()
            => Assert.Equal("7 14 5 3.0", Run("""
                class Add:
                    def __init__(self, n):
                        self.n = n
                    def add(self, x):
                        return x + self.n
                    def __call__(self, x):
                        return x * self.n
                print(Callbacks.Apply(Add(2).add, 5), Callbacks.Apply(Add(2), 7), Callbacks.Apply(abs, -5), Callbacks.Anything(lambda: float(3)))
                """));

        [Fact]
        public void Named_delegates_actions_and_converted_results()
            => Assert.Equal("5.0 [1, 2, 3] 6.0 ok", Run("""
                seen = []
                Callbacks.Each([1, 2, 3], seen.append)
                print(Callbacks.Evaluate(lambda x, y: (x * x + y * y) ** 0.5), seen, Callbacks.Sum(lambda x: (x, 2 * x)), Callbacks.Text(lambda: "ok"))
                """));

        [Fact]
        public void The_number_of_parameters_chooses_the_overload()
            => Assert.Equal("one two", Run("print(Callbacks.Which(lambda a: a), Callbacks.Which(lambda a, b: a))"));

        [Fact]
        public void A_delegate_can_be_kept_sorted_with_and_called_on_another_thread()
            => Assert.Equal("21 9 [3, 2, 1]", Run("""
                Callbacks.Keep(lambda x: x * x)
                print(Callbacks.OnThread(lambda x: x + 1), Callbacks.CallKept(3), list(Callbacks.Sorted([2, 3, 1], lambda a, b: b - a)))
                """));

        [Fact]
        public void An_exception_raised_in_the_function_reaches_the_script_as_it_is()
            => Assert.Equal("KeyError 'missing'", Run("""
                def fail(x):
                    raise KeyError("missing")
                try:
                    Callbacks.Apply(fail, 1)
                except KeyError as e:
                    print("KeyError", e)
                """));

        [Fact]
        public void A_wrong_result_and_a_wrong_number_of_parameters_are_type_errors()
            => Assert.Equal("result\nparameters\nasync", Run("""
                async def later(x):
                    return x
                for name, f in (("result", lambda x: "text"), ("parameters", lambda a, b, c: 0), ("async", later)):
                    try:
                        Callbacks.Apply(f, 1)
                    except TypeError:
                        print(name)
                """));
    }
}
