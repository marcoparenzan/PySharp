// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

namespace PySharp.Tests.M24_Science;

/// <summary><c>ax.legend().remove()</c> (course notebook NB7: pandas plots add a legend that the notebook then hides).</summary>
public class MatplotlibLegendRemoveTests
{
    private static string Run(string body) => Py.Run(body).TrimEnd('\n');

    [Fact]
    public void Removing_the_legend_detaches_it_from_its_axes()
        => Assert.Equal("True None True", Run("""
            import matplotlib.pyplot as plt
            fig, ax = plt.subplots()
            ax.plot([1, 2, 3], label="a")
            lg = ax.legend()
            print(ax.get_legend() is not None, end=" ")
            lg.remove()
            print(ax.get_legend(), end=" ")
            ax.legend()
            print(ax.get_legend() is not None)
            """));

    [Fact]
    public void Removing_twice_is_a_no_op_like_matplotlib()
        => Assert.Equal("None", Run("""
            import matplotlib.pyplot as plt
            fig, ax = plt.subplots()
            ax.plot([1, 2], label="a")
            lg = ax.legend()
            lg.remove()
            lg.remove()
            print(ax.get_legend())
            """));
}
