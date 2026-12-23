// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

namespace PySharp.Tests.M6_Stdlib;

/// <summary>re.Match.lastindex / lastgroup (used by tokenizers built on alternations of named groups).</summary>
public class ReLastGroupTests
{
    private static string Run(string body) => Py.Run(body).TrimEnd('\n');

    [Fact]
    public void Alternation_of_named_groups_reports_the_matching_one()
        => Assert.Equal("a 42 1\nb abc 2", Run("""
            import re
            t = re.compile(r"\s*(?:(?P<a>\d+)|(?P<b>[a-z]+))")
            for text in ("42", "abc"):
                m = t.match(text)
                print(m.lastgroup, m.group(m.lastgroup), m.lastindex)
            """));

    [Fact]
    public void No_group_matched_gives_none_and_unnamed_gives_no_name()
        => Assert.Equal("None None\n1 None", Run("""
            import re
            m = re.match(r"abc", "abc")
            print(m.lastindex, m.lastgroup)
            m = re.match(r"(a)bc", "abc")
            print(m.lastindex, m.lastgroup)
            """));
}
