"""scipy.signal: lfilter and the windows."""
import numpy as np
from scipy.signal import windows


def lfilter(b, a, x):
    """The difference equation a0 y[n] = b0 x[n] + b1 x[n-1] + ... - a1 y[n-1] - ..."""
    b = [float(v) for v in np.atleast_1d(b)]
    a = [float(v) for v in np.atleast_1d(a)]
    n = max(len(a), len(b))
    b = [v / a[0] for v in b] + [0.0] * (n - len(b))
    a = [v / a[0] for v in a] + [0.0] * (n - len(a))
    z = [0.0] * n
    out = []
    for value in [float(v) for v in np.asarray(x).flatten()]:
        y = b[0] * value + z[0]
        for i in range(1, n):
            z[i - 1] = b[i] * value + z[i] - a[i] * y
        out.append(y)
    return np.array(out)
