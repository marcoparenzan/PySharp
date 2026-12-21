"""IPython.display: the rich outputs a notebook cell can show."""
import base64
import builtins
import struct
import numpy as np


def display(*objects):
    builtins.display(*objects)


class HTML:
    def __init__(self, data):
        self.data = data

    def _repr_html_(self):
        return self.data


class SVG(HTML):
    pass


class Audio:
    """A sound player for a mono signal. As in IPython the signal is scaled to its peak unless
    normalize=False, in which case it must lie between -1 and 1."""

    def __init__(self, data, rate=44100, normalize=True):
        x = np.asarray(data, dtype=float).flatten()
        peak = float(np.max(np.abs(x))) if len(x) else 0.0
        if normalize:
            if peak > 0:
                x = x / peak
        elif peak > 1:
            raise ValueError('with normalize=False the data must lie between -1 and 1')
        samples = [int(round(32767 * v)) for v in x.tolist()]
        body = struct.pack('<%dh' % len(samples), *samples)
        rate = int(rate)
        header = struct.pack('<4sI4s4sIHHIIHH4sI', b'RIFF', 36 + len(body), b'WAVE', b'fmt ', 16, 1, 1,
                             rate, 2 * rate, 2, 16, b'data', len(body))
        self.wav = header + body
        self.rate = rate

    def _repr_html_(self):
        return '<audio controls src="data:audio/wav;base64,' + base64.b64encode(self.wav).decode('ascii') + '"></audio>'
