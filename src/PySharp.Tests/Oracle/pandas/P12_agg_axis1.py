import pandas as pd
df = pd.DataFrame({"a":[1,2,3],"b":["x","y","z"]})
print(df.agg("|".join, axis=1).tolist() if False else df.astype(str).agg("|".join, axis=1).tolist())
print(df.agg(lambda r: str(r["a"])+r["b"], axis=1).tolist())
