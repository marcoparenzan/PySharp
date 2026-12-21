"""scipy.optimize: brentq (bracketing root finder) and fsolve (Newton with a numeric Jacobian)."""
import numpy as np


def brentq(f, a, b, args=(), xtol=2e-12, rtol=8.9e-16, maxiter=200):
    lo, hi = float(a), float(b)
    flo, fhi = float(f(lo, *args)), float(f(hi, *args))
    if flo == 0:
        return lo
    if fhi == 0:
        return hi
    if (flo > 0) == (fhi > 0):
        raise ValueError('f(a) and f(b) must have different signs')
    root = lo if abs(flo) < abs(fhi) else hi
    for i in range(maxiter):
        if abs(hi - lo) <= 4 * 2.220446049250313e-16 * max(abs(root), 1e-300):
            break
        x = hi - fhi * (hi - lo) / (fhi - flo)
        if i % 3 == 2 or not min(lo, hi) < x < max(lo, hi):
            x = 0.5 * (lo + hi)
        fx = float(f(x, *args))
        if fx != fx:
            raise ValueError('the function returned nan')
        root = x
        if fx == 0:
            break
        if (fx > 0) == (flo > 0):
            lo, flo = x, fx
        else:
            hi, fhi = x, fx
    return root


def fsolve(func, x0, args=(), xtol=1.49e-8, maxfev=200):
    x = np.atleast_1d(np.array(x0, dtype=float)).copy()
    n = len(x)

    def value(p):
        return np.atleast_1d(np.array(func(p, *args), dtype=float))

    f = value(x)
    for _ in range(maxfev):
        jac = np.zeros((n, n))
        for j in range(n):
            d = 1.49e-8 * max(1.0, abs(float(x[j])))
            moved = x.copy()
            moved[j] += d
            jac[:, j] = (value(moved) - f) / d
        dx = np.linalg.solve(jac, -f)
        # halve the step while it makes the residual worse
        scale = 1.0
        while scale > 1e-4:
            trial = x + scale * dx
            ft = value(trial)
            if np.linalg.norm(ft) <= np.linalg.norm(f):
                break
            scale /= 2
        x, f = x + scale * dx, value(x + scale * dx)
        if np.linalg.norm(scale * dx) <= xtol * (np.linalg.norm(x) + xtol):
            return x
    raise RuntimeError('fsolve did not converge')
