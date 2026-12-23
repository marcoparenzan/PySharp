import pandas as pd
import numpy as np

df = pd.DataFrame({"a": range(10), "b": list("abcdefghij")})
print(df.sample(4, random_state=3))
print(df.sample(frac=0.3, random_state=0))
print(df.sample(6, replace=True, random_state=11))
print(df.sample(random_state=5))
print(df["b"].sample(3, random_state=7))
print(df.sample(3, random_state=np.random.default_rng(9)))
print(len(df.sample(frac=1.5, replace=True, random_state=2)))
try:
    df.sample(11, random_state=1)
except ValueError as e:
    print("ValueError:", e)
try:
    df.sample(2, frac=0.5)
except ValueError as e:
    print("ValueError:", e)

s = pd.Series(["a;b", "c", None, "d;e;f"], index=list("wxyz")).str.split(";")
e = s.explode()
print(e)
print(e.index.tolist(), e.tolist())
print(pd.Series([[1, 2], [], [3]], index=[10, 20, 30]).explode())
print(pd.Series([[1, 2], [], [3]], index=[10, 20, 30]).explode(ignore_index=True))
print(pd.Series([1, 2], name="q").explode())
print(e.value_counts().head(3))

h = df.assign(_hash=df["a"] * 2, _src="f")
print(h._hash.tolist(), h._src.iloc[0], h.shape)
