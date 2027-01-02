"""Classical electromagnetism: a thin layer over MathemaSharp.Electromagnetics, the library the C# notebooks use.

Every public function of the library is here as em.Class.Method(...), for example
em.Electrostatics.BallField(q, radius, r). Vectors are sequences of 3 numbers and come back as NumPy arrays; a point
charge is (q, x, y, z). Where a number is expected an array can be given, and an array comes back.

Where the library expects a field or another function, a Python function can be given: a field takes (x, y, z) and a
time dependent one (x, y, z, t), and returns one number or a vector; a function of numbers takes those numbers.
"""
import clr
import numpy as np

clr.AddReference("MathemaSharp.Electromagnetics")

from MathemaSharp.Electromagnetics import Bridge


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
    if callable(a) and not isinstance(a, _Class):
        return Bridge.Function(_for_net(a))
    if hasattr(a, 'item'):          # a NumPy scalar
        return a.item()
    return a


def _for_net(function):
    """The function as the library calls it: a list of numbers in, a list of numbers out."""
    def call(point):
        v = function(*point)
        if isinstance(v, (tuple, list)) or (isinstance(v, np.ndarray) and v.shape != ()):
            return [float(x) for x in v]
        return [float(v)]

    return call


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


class _Class:
    def __init__(self, name):
        self._name = name

    def __getattr__(self, method):
        full = self._name + '.' + method

        def call(*args):
            return _from_net(Bridge.Call(full, [_to_net(a) for a in args]))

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
RadiationReaction = _Class('RadiationReaction')
MovingMedia = _Class('MovingMedia')
MagneticMultipoles = _Class('MagneticMultipoles')
