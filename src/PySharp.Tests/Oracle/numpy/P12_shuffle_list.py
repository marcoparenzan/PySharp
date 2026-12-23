import numpy as np

rng = np.random.default_rng(1)
rows = [{"i": k, "s": "r%d" % k} for k in range(8)]
rng.shuffle(rows)
print([r["i"] for r in rows])
xs = list(range(10))
rng.shuffle(xs)
print(xs)
a = np.arange(10)
np.random.default_rng(1).shuffle(a)
print(a)
names = ["a", "b", "c", "d", "e"]
np.random.default_rng(5).shuffle(names)
print(names)
