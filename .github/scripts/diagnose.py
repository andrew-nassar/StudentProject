"""Emit ::notice:: annotations from load-test results.
Split into two steps (core|stages) because GitHub caps annotations per step.
Usage: diagnose.py core|stages
"""
import glob, os, re, sys
from collections import Counter

mode = sys.argv[1] if len(sys.argv) > 1 else "core"

def esc(s):
    return s.replace("%", "%25").replace("\r", "%0A").replace("\n", "%0A")

def notice(tag, text):
    print(f"::notice {tag}::{esc(text[:300])}")

def read(p):
    try:
        return open(p, encoding="utf-8", errors="replace").read()
    except FileNotFoundError:
        return ""

if mode == "core":
    sysi = read("results/system-info.txt")
    picked = []
    for line in sysi.splitlines():
        ls = line.strip()
        if ls.startswith(("nproc:", "Mem:", "Model name")):
            picked.append(ls)
    if picked:
        notice("system", " | ".join(picked[:3]))
    for line in read("results/capacity.csv").splitlines():
        if line and not line.startswith("vus,"):
            notice("capacity", line)
    verdict = " ".join(l.strip() for l in read("results/verdict.txt").splitlines() if l.strip())
    if verdict:
        notice("verdict", verdict)
    for line in read("results/login-burst.txt").splitlines():
        if line.strip():
            notice("login-burst", line.strip())
else:  # stages
    stages = sorted(glob.glob("results/stage-*.log"),
                    key=lambda p: int(re.search(r"stage-(\d+)", p).group(1)) if re.search(r"stage-(\d+)", p) else 0)
    if stages:
        path = stages[-1]  # highest stage that ran
        stage = re.search(r"stage-(\d+)", path).group(1)
        lines = read(path).splitlines()
        emitted = 0
        for i, line in enumerate(lines):
            if "↳" in line and emitted < 6:
                prev = lines[i - 1].strip() if i > 0 else ""
                notice(f"stage{stage}-check", f"{prev} {line.strip()}"[-260:])
                emitted += 1
    api = read("results/api.log")
    if api:
        locked = api.count("database is locked")
        unhandled = api.count("Unhandled error")
        types = Counter(re.findall(r"(\w+Exception)", api))
        top = ", ".join(f"{k}x{v}" for k, v in types.most_common(3))
        notice("api-log", f"unhandled={unhandled} locked={locked} top_exceptions=[{top}]")
        for line in api.splitlines():
            if "Unhandled error" in line:
                notice("api-log-first", line.strip()[:280])
                break
    seed = read("results/seed.log")
    for line in seed.splitlines():
        if line.strip().startswith("Seeded:"):
            notice("seed", line.strip())
            break
