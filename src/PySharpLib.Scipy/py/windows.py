"""scipy.signal.windows: hann, hamming, blackman."""
import numpy as np


def _phase(M, sym):
    return 2 * np.pi * np.arange(M) / (M - 1 if sym else M)


def hann(M, sym=True):
    return 0.5 - 0.5 * np.cos(_phase(M, sym)) if M > 1 else np.ones(M)


def hamming(M, sym=True):
    return 0.54 - 0.46 * np.cos(_phase(M, sym)) if M > 1 else np.ones(M)


def blackman(M, sym=True):
    if M <= 1:
        return np.ones(M)
    p = _phase(M, sym)
    return 0.42 - 0.5 * np.cos(p) + 0.08 * np.cos(2 * p)
