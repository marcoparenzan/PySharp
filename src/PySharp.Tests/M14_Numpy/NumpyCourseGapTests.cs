// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
namespace PySharp.Tests.M14_Numpy;

/// <summary>Gaps found by the time series course (P-25): np.r_, np.delete, datetime.strptime, tight_layout.</summary>
public class NumpyCourseGapTests
{
    static string Run(string code)
    {
        var output = new StringWriter();
        Py.NewEngine(output).Run(code);
        return output.ToString().Replace("\r", "").Trim();
    }

    [Fact]
    public void R_joins_values_slices_and_arrays()
        => Assert.Equal("[9, 0, 1, 2, 7, 8]\n[0.0, 0.5, 1.0]", Run("""
            import numpy as np
            print(np.r_[9, 0:3, np.array([7, 8])].tolist())
            print(np.r_[0:1:3j].tolist())
            """));

    [Fact]
    public void Delete_takes_indices_slices_masks_and_an_axis()
        => Assert.Equal("[0, 2, 3]\n[1, 2]\n[0, 1, 2]\n[[0, 2], [3, 5]]\n[0, 2]", Run("""
            import numpy as np
            a = np.arange(4)
            print(np.delete(a, 1).tolist())
            print(np.delete(a, [0, -1]).tolist())
            print(np.delete(a, slice(3, None)).tolist())
            print(np.delete(np.arange(6).reshape(2, 3), 1, axis=1).tolist())
            print(np.delete(np.arange(3), np.array([False, True, False])).tolist())
            """));

    [Fact]
    public void Datetime_strptime_reads_the_common_directives()
        => Assert.Equal("2027-01-02 13:05:09\n2027 3 4\n123000 59\n15\n1 day, 0:00:00\nbad\nextra", Run("""
            from datetime import datetime, timedelta
            print(datetime.strptime("2027-01-02 13:05:09", "%Y-%m-%d %H:%M:%S"))
            d = datetime.strptime("4 mar 2027", "%d %b %Y")
            print(d.year, d.month, d.day)
            d = datetime.strptime("20270228 .123", "%Y%m%d .%f")
            print(d.microsecond, d.timetuple().tm_yday)
            print(datetime.strptime("3 PM", "%I %p").hour)
            print(datetime.strptime("061", "%j") - datetime.strptime("060", "%j"))
            try:
                datetime.strptime("2027-02-30", "%Y-%m-%d")
            except ValueError:
                print("bad")
            try:
                datetime.strptime("2027x", "%Y")
            except ValueError:
                print("extra")
            """));

    [Fact]
    public void Tight_layout_accepts_mixed_subplot_grids()
        => Assert.Equal("ok", Run("""
            import matplotlib.pyplot as plt
            plt.figure(figsize=(8, 6))
            for spec in [(2, 1, 1), (2, 2, 3), (2, 2, 4)]:
                plt.subplot(*spec)
                plt.plot([1, 2, 3])
                plt.xlabel("x")
            plt.tight_layout()
            print("ok")
            """));
}
