"""Electric circuits: schematic drawings and DC, AC and transient analysis.

A thin layer over PlotSharp.Schematic and MathemaSharp.Circuits, the same libraries behind the
MatSharp functions of the same names. A netlist is a list of lines, for example
['V1 in 0 10', 'R1 in out 1k', 'C1 out 0 1u'].
"""
import clr
import numpy as np

clr.AddReference("MathemaSharp.Circuits")
clr.AddReference("PlotSharp")

from MathemaSharp.Circuits import Netlist, CircuitAnalysis, Integration
from PlotSharp import Schematic as _Renderer
from System import Double
from System.Collections.Generic import List


class Schematic:
    """A drawing; a notebook shows it when it is the value of a cell or is passed to display()."""

    def __init__(self, svg):
        self.svg = svg

    def _repr_html_(self):
        return self.svg


def schematic(lines, title=''):
    return Schematic(_Renderer.ToSvg('\n'.join(lines), title))


class Solution:
    """Result of an analysis: nodes and names list the nodes and the parts, the other fields are
    dictionaries indexed by those names."""

    def __init__(self, **fields):
        self.__dict__.update(fields)


def _netlist(lines):
    return Netlist.Parse(lines if isinstance(lines, str) else '\n'.join(lines))


def circuit_dc(lines):
    netlist = _netlist(lines)
    s = CircuitAnalysis.Dc(netlist)
    nodes = [k for k in s.NodeVoltages.Keys]
    names = [p.Name for p in netlist.Parts]
    return Solution(nodes=nodes, names=names,
                    v={k: s.NodeVoltages[k] for k in nodes},
                    voltage={p: s.Parts[p].Voltage for p in names},
                    current={p: s.Parts[p].Current for p in names},
                    power={p: s.Parts[p].Power for p in names})


def _complex(values):
    return np.array([complex(c.Real, c.Imaginary) for c in values])


def circuit_ac(lines, f):
    netlist = _netlist(lines)
    frequencies = List[Double]()
    for value in np.atleast_1d(f):
        frequencies.Add(float(value))
    s = CircuitAnalysis.Ac(netlist, frequencies)
    nodes = [k for k in s.NodeVoltages.Keys]
    names = [p.Name for p in netlist.Parts]
    return Solution(f=np.array(list(s.Frequency)), nodes=nodes, names=names,
                    v={k: _complex(s.NodeVoltages[k]) for k in nodes},
                    voltage={p: _complex(s.Voltages[p]) for p in names},
                    current={p: _complex(s.Currents[p]) for p in names})


def circuit_tran(lines, step, tend, method='trapezoidal'):
    methods = {'trapezoidal': Integration.Trapezoidal, 'euler': Integration.BackwardEuler}
    if method not in methods:
        raise ValueError("method must be 'trapezoidal' or 'euler'")
    netlist = _netlist(lines)
    s = CircuitAnalysis.Transient(netlist, float(step), float(tend), methods[method])
    nodes = [k for k in s.NodeVoltages.Keys]
    names = [p.Name for p in netlist.Parts]
    return Solution(t=np.array(list(s.Time)), nodes=nodes, names=names,
                    v={k: np.array(list(s.NodeVoltages[k])) for k in nodes},
                    voltage={p: np.array(list(s.Voltages[p])) for p in names},
                    current={p: np.array(list(s.Currents[p])) for p in names})
