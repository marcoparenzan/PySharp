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


def kron(a, b):
    a, b = np.asarray(a), np.asarray(b)
    if a.ndim < 2 and b.ndim < 2:
        return np.outer(a, b).flatten()
    a, b = a.reshape(1, -1) if a.ndim < 2 else a, b.reshape(1, -1) if b.ndim < 2 else b
    (m, n), (p, q) = a.shape, b.shape
    return np.outer(a.flatten(), b.flatten()).reshape(m, n, p, q).swapaxes(1, 2).reshape(m * p, n * q)


def vdot(a, b):
    return np.sum(np.conj(np.asarray(a).flatten()) * np.asarray(b).flatten())


def triu(m, k=0):
    m = np.asarray(m)
    i, j = np.meshgrid(np.arange(m.shape[-2]), np.arange(m.shape[-1]), indexing='ij')
    return np.where(j - i >= k, m, 0 * m)


def tril(m, k=0):
    m = np.asarray(m)
    i, j = np.meshgrid(np.arange(m.shape[-2]), np.arange(m.shape[-1]), indexing='ij')
    return np.where(j - i <= k, m, 0 * m)


def vander(x, N=None, increasing=False):
    x = np.asarray(x).flatten()
    n = len(x) if N is None else N
    return column_stack([x ** (k if increasing else n - 1 - k) for k in range(n)])


def row_stack(arrays):
    return np.concatenate([np.asarray(a).reshape(1, -1) if np.asarray(a).ndim == 1 else np.asarray(a) for a in arrays], axis=0)


def matrix_power(a, n):
    a = np.asarray(a)
    if n < 0:
        a, n = np.linalg.inv(a), -n
    result = np.eye(a.shape[0], dtype=a.dtype)
    while n:
        if n & 1:
            result = result @ a
        n >>= 1
        if n:
            a = a @ a
    return result


def qr(a, mode='reduced'):
    """Householder QR."""
    a = np.asarray(a)
    a = a.astype(complex if a.dtype.kind == 'c' else float)
    m, n = a.shape
    r, q = a.copy(), np.eye(m, dtype=a.dtype)
    for k in range(min(m - 1, n)):
        x = r[k:, k].copy()
        length = np.linalg.norm(x)
        if length == 0:
            continue
        phase = x[0] / abs(x[0]) if abs(x[0]) > 0 else 1
        x[0] += phase * length
        x = x / np.linalg.norm(x)
        r[k:, :] -= 2 * np.outer(x, np.conj(x) @ r[k:, :])
        q[:, k:] -= 2 * np.outer(q[:, k:] @ x, np.conj(x))
        r[k + 1:, k] = 0
    if mode == 'complete':
        return q, r
    k = min(m, n)
    if mode == 'r':
        return r[:k, :]
    return q[:, :k], r[:k, :]


def cholesky(a):
    a = np.asarray(a)
    a = a.astype(complex if a.dtype.kind == 'c' else float)
    n = a.shape[0]
    low = np.zeros((n, n), dtype=a.dtype)
    for j in range(n):
        d = float(np.real(a[j, j] - np.sum(low[j, :j] * np.conj(low[j, :j]))))
        if d <= 0:
            raise np.linalg.LinAlgError('Matrix is not positive definite')
        low[j, j] = d ** 0.5
        for i in range(j + 1, n):
            low[i, j] = (a[i, j] - np.sum(low[i, :j] * np.conj(low[j, :j]))) / low[j, j]
    return low


def cond(x, p=None):
    x = np.asarray(x)
    if p is None or p == 2 or p == -2:
        s = np.linalg.svd(x, compute_uv=False)
        low, high = np.min(s), np.max(s)
        ratio = high / low if low > 0 else np.inf
        return ratio if p != -2 else low / high
    return np.linalg.norm(x, p) * np.linalg.norm(np.linalg.inv(x), p)


for _name, _function in [('kron', kron), ('vdot', vdot), ('tril', tril), ('triu', triu), ('vander', vander),
                         ('row_stack', row_stack)]:
    if not hasattr(np, _name):
        setattr(np, _name, _function)

for _name, _function in [('matrix_power', matrix_power), ('qr', qr), ('cholesky', cholesky), ('cond', cond)]:
    if not hasattr(np.linalg, _name):
        setattr(np.linalg, _name, _function)


# The native eigh and svd read the real part only: complex matrices go through Jacobi rotations here.
_eigh, _eigvalsh, _svd = np.linalg.eigh, np.linalg.eigvalsh, np.linalg.svd


def _jacobi(h):
    """Eigenvalues (ascending) and eigenvectors of a Hermitian matrix."""
    h = np.asarray(h) + 0j
    n = h.shape[0]
    a = [[complex(h[i, j]) if i >= j else complex(h[j, i]).conjugate() for j in range(n)] for i in range(n)]
    v = [[complex(i == j) for j in range(n)] for i in range(n)]
    size = sum(abs(x) ** 2 for row in a for x in row) ** 0.5
    for sweep in range(100):
        off = sum(abs(a[i][j]) ** 2 for i in range(n) for j in range(n) if i != j) ** 0.5
        if off <= 1e-15 * size:
            break
        for p in range(n - 1):
            for q in range(p + 1, n):
                r = abs(a[p][q])
                if r <= 1e-300:
                    continue
                phase = a[p][q] / r
                tau = (a[q][q].real - a[p][p].real) / (2 * r)
                t = (1 if tau >= 0 else -1) / (abs(tau) + (1 + tau * tau) ** 0.5)
                c = 1 / (1 + t * t) ** 0.5
                s = t * c * phase
                for i in range(n):
                    x, y = a[i][p], a[i][q]
                    a[i][p], a[i][q] = c * x - s.conjugate() * y, s * x + c * y
                    x, y = v[i][p], v[i][q]
                    v[i][p], v[i][q] = c * x - s.conjugate() * y, s * x + c * y
                for j in range(n):
                    x, y = a[p][j], a[q][j]
                    a[p][j], a[q][j] = c * x - s * y, s.conjugate() * x + c * y
    order = sorted(range(n), key=lambda k: a[k][k].real)
    return (np.array([a[k][k].real for k in order]),
            np.array([[v[i][k] for k in order] for i in range(n)]))


def eigh(a, UPLO='L'):
    return _jacobi(a) if _complex(a) else _eigh(a)


def eigvalsh(a, UPLO='L'):
    return _jacobi(a)[0] if _complex(a) else _eigvalsh(a)


def _complete(columns, m):
    """Orthonormal columns of length m, extended to a whole basis."""
    basis = list(columns)
    for k in range(m):
        if len(basis) == m:
            break
        e = np.array([complex(i == k) for i in range(m)])
        for twice in range(2):
            for b in basis:
                e = e - np.vdot(b, e) * b
        length = np.linalg.norm(e)
        if length > 1e-6:
            basis.append(e / length)
    return basis


def svd(a, full_matrices=True, compute_uv=True, hermitian=False):
    if not _complex(a):
        return _svd(a, full_matrices, compute_uv)
    a = np.asarray(a)
    m, n = a.shape
    if m < n:
        u, s, vt = svd(np.conj(a).T, full_matrices, True)
        return (np.conj(vt).T, s, np.conj(u).T) if compute_uv else s
    # One-sided Jacobi: rotate the columns until they are perpendicular; their lengths are the singular values.
    columns = [np.array(a[:, j]) + 0j for j in range(n)]
    v = [np.array([complex(i == j) for i in range(n)]) for j in range(n)]
    for sweep in range(100):
        rotated = False
        for p in range(n - 1):
            for q in range(p + 1, n):
                alpha = np.vdot(columns[p], columns[p]).real
                beta = np.vdot(columns[q], columns[q]).real
                gamma = complex(np.vdot(columns[p], columns[q]))
                r = abs(gamma)
                if r <= 1e-15 * (alpha * beta) ** 0.5 or r == 0:
                    continue
                rotated = True
                phase = gamma / r
                tau = (beta - alpha) / (2 * r)
                t = (1 if tau >= 0 else -1) / (abs(tau) + (1 + tau * tau) ** 0.5)
                c = 1 / (1 + t * t) ** 0.5
                s = t * c * phase
                for pair in (columns, v):
                    x, y = pair[p], pair[q]
                    pair[p], pair[q] = c * x - s.conjugate() * y, s * x + c * y
        if not rotated:
            break
    lengths = [float(np.linalg.norm(col)) for col in columns]
    order = sorted(range(n), key=lambda k: -lengths[k])
    s = np.array([lengths[k] for k in order])
    if not compute_uv:
        return s
    limit = 1e-12 * max(lengths + [1.0])
    u = _complete([columns[k] / lengths[k] for k in order if lengths[k] > limit], m)
    u = np.array(u if full_matrices else u[:n]).T
    vh = np.conj(np.array([v[k] for k in order]))
    return u, s, vh


np.linalg.eigh, np.linalg.eigvalsh, np.linalg.svd = eigh, eigvalsh, svd


def delete(arr, obj, axis=None):
    arr = np.asarray(arr)
    if axis is None:
        arr, axis = arr.flatten(), 0
    axis = axis + arr.ndim if axis < 0 else axis
    n = arr.shape[axis]
    if isinstance(obj, slice):
        removed = range(*obj.indices(n))
    else:
        index = np.asarray(obj)
        if index.dtype.kind == 'b':
            if index.size != n:
                raise ValueError(f'boolean mask of size {index.size} does not match the axis of size {n}')
            removed = [i for i, flag in enumerate(index.flatten().tolist()) if flag]
        elif index.size and index.dtype.kind not in 'iu':
            raise IndexError('arrays used as indices must be of integer (or boolean) type')
        else:
            removed = []
            for i in index.flatten().tolist():
                if not -n <= i < n:
                    raise IndexError(f'index {i} is out of bounds for axis {axis} with size {n}')
                removed.append(i + n if i < 0 else i)
    removed = set(removed)
    keep = np.array([i for i in range(n) if i not in removed], dtype=int)
    return arr[(slice(None),) * axis + (keep,)]


class _RClass:
    """np.r_[...]: slices and values joined along the first axis (the string directives are not supported)."""

    def __getitem__(self, key):
        parts = []
        for item in (key if isinstance(key, tuple) else (key,)):
            if isinstance(item, str):
                raise NotImplementedError('np.r_ with a string directive')
            if isinstance(item, slice):
                start = 0 if item.start is None else item.start
                step = 1 if item.step is None else item.step
                if isinstance(step, complex):
                    parts.append(np.linspace(start, item.stop, int(abs(step))))
                else:
                    parts.append(np.arange(start, item.stop, step))
            else:
                parts.append(np.atleast_1d(np.asarray(item)))
        return np.concatenate(parts)


np.delete = delete
np.r_ = _RClass()
