// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

namespace PySharp.Tests.M6_Stdlib;

/// <summary>What recent releases of FastAPI, Starlette and anyio need from the runtime.</summary>
public class ModernLibrarySupportTests
{
    private static string Run(string body) => Py.Run(body).TrimEnd('\n');

    [Fact]
    public void A_cached_property_computes_once()
        => Assert.Equal("computing\n6\n6", Run("""
            from functools import cached_property
            class C:
                @cached_property
                def value(self):
                    print("computing")
                    return 6
            c = C()
            print(c.value)
            print(c.value)
            """));

    [Fact]
    public void Inspect_unwrap_follows_the_wrapped_chain()
        => Assert.Equal("True", Run("""
            import inspect
            from functools import wraps
            def base():
                pass
            def deco(f):
                @wraps(f)
                def inner():
                    return f()
                return inner
            print(inspect.unwrap(deco(deco(base))) is base)
            """));

    [Fact]
    public void Bytes_strip_family_takes_an_optional_set_of_bytes()
        => Assert.Equal("b'a  '\nb'  a'\nb'a'\nb'b/'", Run("""
            print(b"  a  ".lstrip())
            print(b"  a  ".rstrip())
            print(b"xxaxx".strip(b"x"))
            print(b"//b/".lstrip(b"/"))
            """));

    [Fact]
    public void Built_in_generics_get_forward_references_only_through_eval_type()
        => Assert.Equal("str\nForwardRef\nForwardRef", Run("""
            from typing import Optional, _eval_type
            alias = list["Node"]
            print(type(alias.__args__[0]).__name__)
            print(type(_eval_type(alias, None, None).__args__[0]).__name__)
            nested = _eval_type(Optional[dict[str, "Node"]], None, None)
            print(type(nested.__args__[0].__args__[1]).__name__)
            """));

    [Fact]
    public void A_metaclass_given_to_type_new_runs_for_derived_classes_with_their_keywords()
        => Assert.Equal("make E False\n{'a': 1}", Run("""
            class Meta(type):
                def __new__(mcs, name, bases, ns, total=True):
                    print("make", name, total)
                    return type.__new__(Meta, name, (dict,), ns)
                __call__ = dict

            Base = type.__new__(Meta, "Base", (), {})

            class E(Base, total=False):
                pass

            print(E(a=1))
            """));
    [Fact]
    public void A_renamed_class_prints_its_new_name()
        => Assert.Equal("Y\nY\n<class 'Y'>", Run("""
            class X:
                pass
            X.__name__ = "Y"
            print(X.__name__)
            print(X().__class__.__name__)
            print(str(X).replace("__main__.", ""))
            """));
}
