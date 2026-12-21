"""scipy.linalg: the matrix exponential (scaling and squaring with a Pade approximant of order 13)."""
import math
import numpy as np

_B = [64764752532480000, 32382376266240000, 7771770303897600, 1187353796428800, 129060195264000,
      10559470521600, 670442572800, 33522128640, 1323241920, 40840800, 960960, 16380, 182, 1]


def expm(A):
    A = np.array(A)
    if A.ndim != 2 or A.shape[0] != A.shape[1]:
        raise ValueError('expm needs a square matrix')
    n = A.shape[0]
    norm = float(np.max(np.sum(np.abs(A), axis=0)))
    s = max(0, int(math.ceil(math.log2(norm / 5.37)))) if norm > 5.37 else 0
    A = A / 2.0 ** s
    b = _B
    I = np.eye(n)
    A2 = A @ A
    A4 = A2 @ A2
    A6 = A2 @ A4
    U = A @ (A6 @ (b[13] * A6 + b[11] * A4 + b[9] * A2) + b[7] * A6 + b[5] * A4 + b[3] * A2 + b[1] * I)
    V = A6 @ (b[12] * A6 + b[10] * A4 + b[8] * A2) + b[6] * A6 + b[4] * A4 + b[2] * A2 + b[0] * I
    X = np.linalg.solve(V - U, V + U)
    for _ in range(s):
        X = X @ X
    return X
