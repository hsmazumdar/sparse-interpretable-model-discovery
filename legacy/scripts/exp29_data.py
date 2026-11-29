"""Exp29: download SRBench ground-truth datasets from PMLB and build SRBench-style splits.

Protocol (cavalab/srbench commit 2aabbb60, experiment/evaluate_model.py + seeds.py):
  * train_test_split(train_size=0.75, test_size=0.25, random_state=seed)
  * optional subsample of the training set (max_train_samples), np.random.seed(seed)
  * target noise added to TRAINING targets only: y += N(0, noise*sqrt(mean(y^2)))
  * seeds = experiment/seeds.py SEEDS[0:n]
Data: https://github.com/EpistasisLab/pmlb datasets/<name>/<name>.tsv.gz + metadata.yaml
"""
import argparse, gzip, io, json, os, re, sys, urllib.request
import numpy as np, pandas as pd
from sklearn.model_selection import train_test_split

SEEDS = [23654, 15795, 860, 5390, 16850, 29910, 4426, 21962, 14423, 28020]
RAW = "https://raw.githubusercontent.com/EpistasisLab/pmlb/master/datasets/{0}/{1}"
LFS = "https://media.githubusercontent.com/media/EpistasisLab/pmlb/master/datasets/{0}/{1}"  # .tsv.gz are git-lfs objects
STATS = "https://raw.githubusercontent.com/EpistasisLab/pmlb/master/pmlb/all_summary_stats.tsv"

def fetch(url, path):
    if os.path.exists(path) and os.path.getsize(path) > 0:
        return
    tmp = path + ".part"
    with urllib.request.urlopen(url, timeout=120) as r, open(tmp, "wb") as f:
        f.write(r.read())
    os.replace(tmp, path)

def dataset_list(data_dir, max_feat, which):
    p = os.path.join(data_dir, "all_summary_stats.tsv")
    fetch(STATS, p)
    st = pd.read_csv(p, sep="\t")
    st = st[st["dataset"].str.startswith(("feynman_", "strogatz_"))]
    if which == "pilot":
        st = st[st["dataset"].str.startswith("strogatz_") | (st["n_features"] <= max_feat)]
    return st[["dataset", "n_instances", "n_features"]].values.tolist()

def get_formula(meta_text):
    # same rule as srbench symbolic_utils.get_sym_model: the description line containing '='
    desc = meta_text.split("description:")[1].split("\n", 1)[1] if "description:" in meta_text else meta_text
    lines = [l.strip().strip("'\"|") for l in meta_text.splitlines() if "=" in l and not l.strip().startswith(("url", "#"))]
    for l in lines:
        if "=" in l:
            return l.strip()
    return ""

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--data", default="/workspace/pruning_merge/srbench_data")
    ap.add_argument("--which", default="pilot", choices=["pilot", "all"])
    ap.add_argument("--max_feat", type=int, default=3)
    ap.add_argument("--seeds", type=int, default=5)
    ap.add_argument("--noise", default="0,0.01")
    ap.add_argument("--max_train", type=int, default=2000)
    a = ap.parse_args()
    os.makedirs(a.data, exist_ok=True)
    noises = [float(x) for x in a.noise.split(",")]
    rows = []
    for name, n, f in dataset_list(a.data, a.max_feat, a.which):
        d = os.path.join(a.data, "pmlb", name); os.makedirs(d, exist_ok=True)
        fetch(LFS.format(name, name + ".tsv.gz"), os.path.join(d, name + ".tsv.gz"))
        fetch(RAW.format(name, "metadata.yaml"), os.path.join(d, "metadata.yaml"))
        meta = open(os.path.join(d, "metadata.yaml")).read()
        df = pd.read_csv(os.path.join(d, name + ".tsv.gz"), sep="\t")
        feats = [c for c in df.columns if c != "target"]
        X = df[feats].values.astype(float); y = df["target"].values.astype(float)
        rows.append(dict(dataset=name, n=len(df), n_features=len(feats), features=feats, formula_line=get_formula(meta)))
        for seed in SEEDS[:a.seeds]:
            Xtr, Xte, ytr, yte = train_test_split(X, y, train_size=0.75, test_size=0.25, random_state=seed)
            np.random.seed(seed)
            if a.max_train > 0 and len(ytr) > a.max_train:
                idx = np.random.choice(np.arange(len(ytr)), size=a.max_train, replace=False)
                Xtr, ytr = Xtr[idx], ytr[idx]
            for tn in noises:
                out = os.path.join(a.data, "splits", name, "noise_%g" % tn, "seed_%d" % seed)
                if os.path.exists(os.path.join(out, "test.csv")):
                    continue
                os.makedirs(out, exist_ok=True)
                rng = np.random.RandomState(seed)
                yn = ytr.copy()
                if tn > 0:
                    yn = yn + rng.normal(0, tn * np.sqrt(np.mean(np.square(ytr))), size=len(ytr))
                cols = feats + ["target"]
                pd.DataFrame(np.column_stack([Xtr, yn]), columns=cols).to_csv(os.path.join(out, "train.csv"), index=False, float_format="%.17g")
                pd.DataFrame(np.column_stack([Xte, yte]), columns=cols).to_csv(os.path.join(out, "test.csv"), index=False, float_format="%.17g")
        print(name, len(df), len(feats), rows[-1]["formula_line"], flush=True)
    json.dump(rows, open(os.path.join(a.data, "datasets_%s.json" % a.which), "w"), indent=1)

if __name__ == "__main__":
    main()
