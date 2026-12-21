"""scipy.integrate: solve_ivp (Dormand-Prince 4(5)) and quad (Gauss-Kronrod 7-15)."""
import numpy as np

_C = [0, 1/5, 3/10, 4/5, 8/9, 1, 1]
_A = [[], [1/5], [3/40, 9/40], [44/45, -56/15, 32/9], [19372/6561, -25360/2187, 64448/6561, -212/729],
      [9017/3168, -355/33, 46732/5247, 49/176, -5103/18656], [35/384, 0, 500/1113, 125/192, -2187/6784, 11/84]]
_E = [71/57600, 0, -71/16695, 71/1920, -17253/339200, 22/525, -1/40]


class OdeResult:
    def __init__(self, t, y, nfev):
        self.t = t
        self.y = y
        self.nfev = nfev
        self.success = True
        self.message = 'The solver successfully reached the end of the integration interval.'


def solve_ivp(fun, t_span, y0, method='RK45', t_eval=None, rtol=1e-3, atol=1e-6, max_step=None, first_step=None):
    if method != 'RK45':
        raise ValueError('only method="RK45" is available')
    start, end = float(t_span[0]), float(t_span[1])
    y = np.array(y0, dtype=float)
    length = abs(end - start)
    if length == 0:
        raise ValueError('t_span needs two different times')
    sign = 1.0 if end > start else -1.0
    biggest = length / 10 if max_step is None else float(max_step)
    h = min(length / 1000 if first_step is None else float(first_step), biggest)

    every_step = t_eval is None
    targets = [end] if every_step else [float(t) for t in t_eval]
    times, states = [], []
    if every_step:
        times.append(start)
        states.append(y)
    i = 0
    while i < len(targets) and targets[i] == start:
        times.append(start)
        states.append(y)
        i += 1

    time = start
    k = [np.asarray(fun(time, y), dtype=float)] + [None] * 6
    steps, nfev = 0, 1
    while i < len(targets):
        steps += 1
        if steps > 1000000:
            raise RuntimeError('too many steps: the problem may be stiff')
        target = targets[i]
        step = min(h, biggest)
        lands = step >= abs(target - time) * (1 - 1e-12)
        if lands:
            step = abs(target - time)
        signed = sign * step
        for stage in range(1, 7):
            trial = y
            for j, a in enumerate(_A[stage]):
                if a != 0:
                    trial = trial + (signed * a) * k[j]
            k[stage] = np.asarray(fun(time + _C[stage] * signed, trial), dtype=float)
            nfev += 1
        e = 0
        for j in range(7):
            if _E[j] != 0:
                e = e + _E[j] * k[j]
        scale = np.maximum(atol, rtol * np.maximum(np.abs(y), np.abs(trial)))
        error = float(np.max(np.abs(signed * e) / scale))
        if error != error:
            raise RuntimeError('the solution is not a number')
        if error <= 1:
            time = target if lands else time + signed
            y = trial
            k[0] = k[6]
            if every_step or lands:
                times.append(time)
                states.append(y)
            if lands:
                i += 1
        factor = 5.0 if error == 0 else min(5.0, max(0.2, 0.9 * error ** -0.2))
        h = max(h, step * factor) if lands and error <= 1 else step * factor
        if h < 1e-14 * max(abs(time), length):
            raise RuntimeError('the step became too small at t = ' + str(time))
    return OdeResult(np.array(times), np.array(states).T, nfev)


_NODES = [0.991455371120812639, 0.949107912342758525, 0.864864423359769073, 0.741531185599394440,
          0.586087235467691130, 0.405845151377397167, 0.207784955007898468]
_KRONROD = [0.022935322010529225, 0.063092092629978553, 0.104790010322250184, 0.140653259715525919,
            0.169004726639267903, 0.190350578064785410, 0.204432940075298892, 0.209482141084727828]
_GAUSS = [0.129484966168869693, 0.279705391489276668, 0.381830050505118945, 0.417959183673469388]


def quad(func, a, b, epsabs=1.49e-8, epsrel=1.49e-8, limit=2000):
    a, b = float(a), float(b)

    def panel(x0, x1):
        c, h = 0.5 * (x0 + x1), 0.5 * (x1 - x0)
        middle = float(func(c))
        k, g = _KRONROD[7] * middle, _GAUSS[3] * middle
        for i in range(7):
            pair = float(func(c - h * _NODES[i])) + float(func(c + h * _NODES[i]))
            k += _KRONROD[i] * pair
            if i % 2 == 1:
                g += _GAUSS[i // 2] * pair
        return [abs((k - g) * h), x0, x1, k * h]

    panels = [panel(a + (b - a) * i / 10, a + (b - a) * (i + 1) / 10) for i in range(10)]
    while True:
        total = sum(p[3] for p in panels)
        bad = sum(p[0] for p in panels)
        if bad <= max(epsabs, epsrel * abs(total)) or len(panels) >= limit:
            return total, bad
        worst = max(range(len(panels)), key=lambda i: panels[i][0])
        _, x0, x1, _ = panels[worst]
        mid = 0.5 * (x0 + x1)
        panels[worst] = panel(x0, mid)
        panels.append(panel(mid, x1))


def cumulative_trapezoid(y, x=None, dx=1.0, initial=None):
    y = np.asarray(y, dtype=float)
    widths = np.diff(np.asarray(x, dtype=float)) if x is not None else np.full(len(y) - 1, float(dx))
    total = np.cumsum((y[1:] + y[:-1]) / 2 * widths)
    return total if initial is None else np.concatenate([np.array([float(initial)]), total])
