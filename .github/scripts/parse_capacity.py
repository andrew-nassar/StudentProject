import json, sys

def load(path):
    with open(path) as f:
        return json.load(f)

def metric(summary, name):
    return summary.get("metrics", {}).get(name, {}).get("values", {})

mode = sys.argv[1] if len(sys.argv) > 1 else "capacity"

if mode == "capacity":
    path, vus, duration_s = sys.argv[2], int(sys.argv[3]), float(sys.argv[4])
    s = load(path)
    dur = metric(s, "http_req_duration")
    failed_raw = metric(s, "http_req_failed").get("rate")
    checks_pre = metric(s, "checks")
    _p, _f = checks_pre.get("passes", 0), checks_pre.get("fails", 0)
    failed = failed_raw if failed_raw is not None else ((_f / (_p + _f)) if (_p + _f) else 1.0)
    reqs = metric(s, "http_reqs").get("count", 0)
    checks = metric(s, "checks")
    passes, fails = checks.get("passes", 0), checks.get("fails", 0)
    p95 = dur.get("p(95)", float("nan"))
    avg = dur.get("avg", float("nan"))
    p99 = dur.get("p(99)", float("nan"))
    breach = p95 > 500 or failed > 0.01
    verdict = "BREACH" if breach else "PASS"
    print(f"{vus},{p95:.1f},{avg:.1f},{p99:.1f},{failed:.4f},{reqs},{reqs/duration_s:.1f},{passes},{fails},{verdict}")
    sys.exit(10 if breach else 0)
elif mode == "login":
    path, vus, duration_s = sys.argv[2], int(sys.argv[3]), float(sys.argv[4])
    s = load(path)
    checks = metric(s, "checks")
    passes, fails = checks.get("passes", 0), checks.get("fails", 0)
    attempts = passes + fails
    rate = (passes / attempts) if attempts else 0.0
    # successful logins are bounded by the 100/min/IP limiter
    print(f"login_burst vus={vus} duration={duration_s}s attempts={attempts} success={passes} rejected/other={fails} success_rate={rate:.3f}")
    sys.exit(0)
