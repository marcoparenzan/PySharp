"""Functions of numpy written in Python over the native ones, and complex versions of solve, inv, det,
matrix_rank, cumsum and cumprod (the native routines handle real numbers only)."""
import numpy as np


def _complex(*arrays):
    return any(np.asarray(a).dtype.kind == 'c' for a in arrays)


_solve, _inv, _det, _rank = np.linalg.solve, np.linalg.inv, np.linalg.det, np.linalg.matrix_rank


def _embed(a):
    top = np.concatenate([a.real, -a.imag], axis=1)
    bottom = np.concatenate([a.imag, a.real], axis=1)
    return np.concatenate([top, bottom], axis=0)


def solve(a, b):
    if not _complex(a, b):
        return _solve(a, b)
    a, b = np.asarray(a) + 0j, np.asarray(b) + 0j
    n = a.shape[0]
    x = _solve(_embed(a), np.concatenate([b.real, b.imag], axis=0))
    return x[:n] + 1j * x[n:]


def inv(a):
    if not _complex(a):
        return _inv(a)
    return solve(a, np.eye(np.asarray(a).shape[0]))


def det(a):
    if not _complex(a):
        return _det(a)
    rows = [[complex(v) for v in row] for row in np.asarray(a).tolist()]
    n, result = len(rows), complex(1, 0)
    for k in range(n):
        pivot = max(range(k, n), key=lambda i: abs(rows[i][k]))
        if rows[pivot][k] == 0:
            return complex(0, 0)
        if pivot != k:
            rows[k], rows[pivot] = rows[pivot], rows[k]
            result = -result
        result *= rows[k][k]
        for i in range(k + 1, n):
            factor = rows[i][k] / rows[k][k]
            for j in range(k, n):
                rows[i][j] -= factor * rows[k][j]
    return result


def matrix_rank(a, tol=None):
    if not _complex(a):
        return _rank(a) if tol is None else _rank(a, tol)
    a = np.asarray(a)
    return (_rank(_embed(a)) if tol is None else _rank(_embed(a), tol)) // 2


np.linalg.solve, np.linalg.inv, np.linalg.det, np.linalg.matrix_rank = solve, inv, det, matrix_rank

_cumsum, _cumprod = np.cumsum, np.cumprod


def cumsum(a, axis=None):
    if not _complex(a):
        return _cumsum(a) if axis is None else _cumsum(a, axis)
    a = np.asarray(a)
    if axis is None:
        return _cumsum(a.real) + 1j * _cumsum(a.imag)
    return _cumsum(a.real, axis) + 1j * _cumsum(a.imag, axis)


def cumprod(a, axis=None):
    if not _complex(a):
        return _cumprod(a) if axis is None else _cumprod(a, axis)
    if axis is not None:
        raise NotImplementedError('cumprod of complex numbers along an axis')
    out, total = [], complex(1, 0)
    for v in np.asarray(a).flatten():
        total *= complex(v)
        out.append(total)
    return np.array(out)


_trapz, _isclose, _allclose, _prod = np.trapz, np.isclose, np.allclose, np.prod


def trapz(y, x=None, dx=1.0, axis=-1):
    if not _complex(y):
        return _trapz(y, x, dx) if axis == -1 else _trapz(y, x, dx, axis)
    y = np.asarray(y)
    return _trapz(y.real, x, dx) + 1j * _trapz(y.imag, x, dx)


def isclose(a, b, rtol=1e-05, atol=1e-08, equal_nan=False):
    if not _complex(a, b):
        return _isclose(a, b, rtol, atol, equal_nan)
    a, b = np.asarray(a) + 0j, np.asarray(b) + 0j
    return np.abs(a - b) <= atol + rtol * np.abs(b)


def allclose(a, b, rtol=1e-05, atol=1e-08, equal_nan=False):
    if not _complex(a, b):
        return _allclose(a, b, rtol, atol, equal_nan)
    return bool(np.all(isclose(a, b, rtol, atol)))


def prod(a, axis=None):
    if not _complex(a):
        return _prod(a) if axis is None else _prod(a, axis)
    if axis is not None:
        raise NotImplementedError('prod of complex numbers along an axis')
    total = complex(1, 0)
    for v in np.asarray(a).flatten().tolist():
        total *= v
    return total


np.trapz, np.trapezoid, np.isclose, np.allclose, np.prod = trapz, trapz, isclose, allclose, prod


def polyval(p, x):
    scalar = np.isscalar(x)
    x = np.asarray(x)
    y = x * 0.0
    for c in np.asarray(p).flatten():
        y = y * x + c
    return y.item() if scalar else y


def roots(p):
    p = [v for v in np.asarray(p).flatten().tolist()]
    while p and p[0] == 0:
        p.pop(0)
    zeros = 0
    while p and p[-1] == 0:
        p.pop()
        zeros += 1
    n = len(p) - 1
    found = []
    if n > 0:
        companion = np.zeros((n, n))
        companion[0, :] = -np.array(p[1:], dtype=float) / p[0]
        for i in range(1, n):
            companion[i, i - 1] = 1
        found = np.linalg.eigvals(companion).tolist()
    return np.array(found + [0.0] * zeros)


def poly(seq):
    seq = np.asarray(seq)
    if seq.ndim == 2:
        seq = np.linalg.eigvals(seq)
    c = [complex(1, 0)]
    for r in seq.flatten().tolist():
        c = [a - r * b for a, b in zip(c + [0], [0] + c)]
    if max(abs(v.imag) for v in c) <= 1e-10 * max(abs(v) for v in c):
        return np.array([v.real for v in c])
    return np.array(c)


def polyfit(x, y, deg):
    x = np.asarray(x, dtype=float)
    a = np.zeros((len(x), deg + 1))
    for k in range(deg + 1):
        a[:, k] = x ** (deg - k)
    scale = np.sqrt(np.sum(a * a, axis=0))
    return np.linalg.lstsq(a / scale, np.asarray(y, dtype=float), rcond=None)[0] / scale


def interp(x, xp, fp, left=None, right=None):
    scalar = np.isscalar(x)
    x = np.atleast_1d(np.asarray(x, dtype=float))
    xp, fp = np.asarray(xp, dtype=float), np.asarray(fp, dtype=float)
    n = len(xp)
    i = np.clip(np.searchsorted(xp, x, side='right'), 1, n - 1)
    x0, x1, y0, y1 = xp[i - 1], xp[i], fp[i - 1], fp[i]
    y = y0 + (y1 - y0) * (x - x0) / np.where(x1 == x0, 1, x1 - x0)
    y = np.where(x < xp[0], fp[0] if left is None else left, y)
    y = np.where(x >= xp[-1], fp[-1] if right is None else np.where(x > xp[-1], right, fp[-1]), y)
    return float(y[0]) if scalar else y


def logspace(start, stop, num=50, base=10.0):
    return base ** np.linspace(start, stop, num)


def append(arr, values, axis=None):
    if axis is None:
        return np.concatenate([np.asarray(arr).flatten(), np.asarray(values).flatten()])
    return np.concatenate([np.asarray(arr), np.asarray(values)], axis=axis)


def ix_(*sequences):
    n = len(sequences)
    out = []
    for k, seq in enumerate(sequences):
        seq = np.asarray(seq)
        shape = [1] * n
        shape[k] = len(seq)
        out.append(seq.reshape(shape))
    return tuple(out)


def flatnonzero(a):
    return np.nonzero(np.asarray(a).flatten())[0]


def column_stack(arrays):
    return np.concatenate([np.asarray(a).reshape(-1, 1) if np.asarray(a).ndim == 1 else np.asarray(a) for a in arrays], axis=1)


_repeat = np.repeat


def repeat(a, repeats, axis=None):
    a = np.asarray(a)
    if np.isscalar(repeats):
        return _repeat(a, repeats) if axis is None else _repeat(a, repeats, axis)
    counts = np.asarray(repeats).flatten().tolist()
    if axis is None:
        a, axis = a.flatten(), 0
    if len(counts) == 1:
        return _repeat(a, int(counts[0]), axis)
    if len(counts) != a.shape[axis]:
        raise ValueError("operands could not be broadcast together: one repeat count per element is needed")
    index = np.array([i for i, n in enumerate(counts) for _ in range(int(n))], dtype=int)
    if axis % a.ndim == 0:
        return a[index]
    return a.swapaxes(0, axis)[index].swapaxes(0, axis)


def unwrap(p, discont=None, axis=-1):
    out, shift, previous = [], 0.0, None
    limit = np.pi if discont is None else max(discont, np.pi)
    for v in np.asarray(p, dtype=float).flatten().tolist():
        if previous is not None:
            d = v - previous
            if abs(d) >= limit:
                m = (d + np.pi) % (2 * np.pi) - np.pi
                if m == -np.pi and d > 0:
                    m = np.pi
                shift += m - d
        previous = v
        out.append(v + shift)
    return np.array(out)


for _name, _function in [('cumsum', cumsum), ('cumprod', cumprod), ('polyval', polyval), ('roots', roots),
                         ('poly', poly), ('polyfit', polyfit), ('interp', interp), ('logspace', logspace),
                         ('append', append), ('ix_', ix_), ('flatnonzero', flatnonzero),
                         ('column_stack', column_stack), ('unwrap', unwrap),
                         ('repeat', repeat)]:
    if _name in ('cumsum', 'cumprod', 'repeat') or not hasattr(np, _name):
        setattr(np, _name, _function)
