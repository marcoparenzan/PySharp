// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

namespace PySharp.Tests.M24_Science;

/// <summary>axvline/axhline accept a pandas Timestamp and place it where plot places the same instant of a datetime Series
/// (course notebook NB7 marks failure times on a datetime axis).</summary>
public class MatplotlibDateLinesTests
{
    private static string Run(string body) => Py.Run(body).TrimEnd('\n');

    [Fact]
    public void Axvline_of_a_timestamp_lands_on_the_same_x_as_plot_of_the_series()
        => Assert.Equal("True True", Run("""
            import pandas as pd
            import matplotlib.pyplot as plt
            s = pd.to_datetime(pd.Series(["01/02/2024 10:00", "01/02/2024 10:05", "01/02/2024 10:10"]), format="%d/%m/%Y %H:%M")
            fig, ax = plt.subplots()
            ax.plot(s, [1, 2, 3])
            v = ax.axvline(s.iloc[1], color="r")
            h = ax.axhline(s.iloc[2])
            print(float(ax.lines[0].get_xdata()[1]) == float(v.get_xdata()[0]), end=" ")
            print(float(ax.lines[0].get_xdata()[2]) == float(h.get_ydata()[0]))
            """));
}
