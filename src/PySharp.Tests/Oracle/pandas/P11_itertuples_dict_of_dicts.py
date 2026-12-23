import pandas as pd

df = pd.DataFrame({"asset": ["L1", "L2"], "value": [0.5, 0.75], "if": [1, 2], "_x": [3, 4], "my col": [5, 6]}, index=["r1", "r2"])
for r in df.itertuples():
    print(r)
for r in df.itertuples(index=False, name="Row"):
    print(r, r.asset, r.value)
for r in df.itertuples(name=None):
    print(r)
print([r.Index for r in df.itertuples()])

out = {"L1": {"availability": 0.9, "effectiveness": 0.8}, "L2": {"availability": 0.7, "effectiveness": 0.6}}
g = pd.DataFrame(out).T
print(g)
print(g.shape, list(g.columns), list(g.index))
print(pd.DataFrame({"a": {"x": 1, "y": 2}, "b": {"y": 5, "z": 6}}))
