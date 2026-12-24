"""Emit a compact set of ::notice::/::error:: lines from load-test result files.
Stays under GitHub's 50-annotations-per-check-run cap."""
import glob, os, re
from collections import Counter

def esc(s):
    return s.replace("%", "%25").replace("\r", "%0A").replace("\n", "%0A")

def notice(tag, text):
    print(f"::notice {tag}::{esc(text[:300])}")

def read(p):
    try:
        return open(p, encoding="utf-8", errors="replace").read()
    except FileNotFoundError:
        return ""

# Capacity rows + verdict + login (highest priority)
for line in read("results/capacity.csv").splitlines():
    if line and not line.startswith("vus,"):
        notice("capacity", line)
for f in ("results/verdict.txt", "results/login-burst.txt"):
    for line in read(f).splitlines():
        if line.strip():
            notice(f, line.strip())
seed = read("results/seed.log")
for line in seed.splitlines():
    if "Seeded:" in line or "Sessions issued" in line or "teachers=" in line and "students=" in line:
        notice("seed", line.strip())

# Per-stage: check breakdown lines + headline metrics
for path in sorted(glob.glob("results/stage-*.log")):
    stage = os.path.basename(path).replace("stage-", "").replace(".log", "")
    text = read(path)
    lines = text.splitlines()
    for i, line in enumerate(lines):
        ls = line.strip()
        if "↳" in ls:
            prev = lines[i - 1].strip() if i > 0 else ""
            notice(f"stage{stage}-check", f"{prev} {ls}"[-260:])
    for pat, tag in [(r"http_req_failed\.+:.*", "failed"), (r"checks_failed\.+:.*", "checks_failed"),
                     (r"http_req_duration\.+:.*p\(95\)=[\d.]+(?:ms|µs|s).*", "duration"), (r"iterations\.+:.*", "iterations")]:
        m = re.search(pat, text)
        if m:
            notice(f"stage{stage}-{tag}", m.group(0).strip())

# Login burst log headline
text = read("results/login-burst.log")
m = re.search(r"checks_failed\.+:.*", text)
if m:
    notice("login-burst", m.group(0).strip())

# API log diagnostics
api = read("results/api.log")
if api:
    locked = api.count("database is locked")
    busy = api.lower().count("sqlite_busy") + api.lower().count("database is locked")
    unhandled = api.count("Unhandled error")
    types = Counter(re.findall(r"(\w+Exception)", api))
    top = ", ".join(f"{k}x{v}" for k, v in types.most_common(3))
    notice("api-log", f"unhandled={unhandled} locked={locked} busy={busy} top_exceptions=[{top}]")
    for line in api.splitlines():
        if "Unhandled error" in line:
            notice("api-log-first", line.strip()[:280])
            break

# System info essentials
sysi = read("results/system-info.txt")
for line in sysi.splitlines():
    ls = line.strip()
    if ls.startswith(("nproc:", "Mem:", "Model name", "CPU(s)", "date:")):
        notice("system", ls)
