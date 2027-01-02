"""Classical electromagnetism: a thin layer over MathemaSharp.Electromagnetics, the library the C# notebooks use.

Every public function of the library is here as em.Class.Method(...), for example
em.Electrostatics.BallField(q, radius, r). Vectors are sequences of 3 numbers and come back as NumPy arrays; a point
charge is (q, x, y, z). Where a number is expected an array can be given, and an array comes back.

Where the library expects a field or another function, a Python function can be given: a field takes (x, y, z) and a
time dependent one (x, y, z, t), and returns one number or a vector; a function of numbers takes those numbers. The
library cannot call it back, so it is evaluated at the points the computation asks for and the computation is repeated.
"""
import clr
import numpy as np

clr.AddReference("MathemaSharp.Electromagnetics")

from MathemaSharp.Electromagnetics import Bridge, Sampled


class Object:
    """A curve, a surface or another object of the library, to be passed back to it."""

    def __init__(self, net):
        self.net = net


class Field(Object):
    """A field or a potential: call it at one point or at an array of points (..., 3)."""

    def __call__(self, points, t=0.0):
        p = np.asarray(points, dtype=float)
        values = np.array(list(Bridge.Evaluate(self.net, p.reshape(-1).tolist(), float(t))))
        if values.size == p.size:
            return values.reshape(p.shape)
        return values[0] if p.ndim == 1 else values.reshape(p.shape[:-1])


def _to_net(a):
    if isinstance(a, Object):
        return a.net
    if isinstance(a, np.ndarray):
        return a.tolist()
    if isinstance(a, (list, tuple)):
        return [_to_net(x) for x in a]
    if isinstance(a, (bool, int, float, str)):
        return a
    if hasattr(a, 'item'):          # a NumPy scalar
        return a.item()
    return a


def _from_net(x):
    if x is None or isinstance(x, (bool, int, float, str)):
        return x
    kind = Bridge.Kind(x)
    if kind == 'number':
        return x
    if kind == 'list':
        items = [_from_net(v) for v in x]
        if all(isinstance(v, (bool, int, float)) for v in items):
            return np.array(items)
        if items and all(isinstance(v, np.ndarray) and v.shape == items[0].shape for v in items):
            return np.array(items)
        return tuple(items)
    if kind == 'field':
        return Field(x)
    return Object(x)


def _is_function(a):
    return callable(a) and not isinstance(a, (Object, _Class))


def _values(function, point):
    v = function(*point)
    if isinstance(v, (bool, int, float)):
        return [float(v)]
    return [float(x) for x in v]


def _call(name, args):
    sampled = [(Sampled(), a) for a in args if _is_function(a)]
    if not sampled:
        return Bridge.Call(name, [_to_net(a) for a in args])
    stand_ins = iter(s for s, _ in sampled)
    net = [next(stand_ins) if _is_function(a) else _to_net(a) for a in args]
    for _ in range(5000):
        result = Bridge.Call(name, net)
        complete = True
        for stand_in, function in sampled:
            missing = stand_in.Missing()
            if len(missing):
                complete = False
                stand_in.Add([_values(function, list(point)) for point in missing])
        if complete:
            return result
    raise RuntimeError(name + ': the points asked of the function never settle')


class _Class:
    def __init__(self, name):
        self._name = name

    def __getattr__(self, method):
        full = self._name + '.' + method

        def call(*args):
            return _from_net(_call(full, args))

        return call


class _BoundaryValues(_Class):
    def Relax(self, v, fixed, tolerance, omega, max_sweeps=20000):
        """Relaxes the grid v in place, as in C#; returns the number of sweeps."""
        grid, sweeps = self.Relaxed(v, fixed, tolerance, omega, max_sweeps)
        v[:] = grid
        return sweeps


Electrostatics = _Class('Electrostatics')
Capacitance = _Class('Capacitance')
BoundaryValues = _BoundaryValues('BoundaryValues')
Dielectrics = _Class('Dielectrics')
Conduction = _Class('Conduction')
MagneticMatter = _Class('MagneticMatter')
Magnetostatics = _Class('Magnetostatics')
Induction = _Class('Induction')
ChargeDynamics = _Class('ChargeDynamics')
FieldEnergy = _Class('FieldEnergy')
Maxwell = _Class('Maxwell')
Waves = _Class('Waves')
Waveguides = _Class('Waveguides')
Radiation = _Class('Radiation')
Relativity = _Class('Relativity')
Fields = _Class('Fields')
Trajectories = _Class('Trajectories')
Curves = _Class('Curves')
Loops = _Class('Loops')
Surfaces = _Class('Surfaces')
VectorCalculus = _Class('VectorCalculus')
Coordinates = _Class('Coordinates')
FieldLines = _Class('FieldLines')
Constants = _Class('Constants')
Harmonics = _Class('Harmonics')
MagneticScalar = _Class('MagneticScalar')
SurfaceCurrents = _Class('SurfaceCurrents')
Machines = _Class('Machines')
LagrangianMechanics = _Class('LagrangianMechanics')
