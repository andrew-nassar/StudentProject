"""Parse k6 v2.4 text summary (pinned version => stable format) from the stage log.

Text lines look like:
  http_req_duration..............: avg=3.63ms min=644.62µs med=1.57ms max=606.46ms p(90)=3.99ms p(95)=7.57ms p(99)=...
  http_req_failed................: 0.00%   ✓ 0        ✗ 1234
  http_reqs......................: 1234    20.566/s
  checks.........................: 100.00% ✓ 2468     ✗ 0
"""
import re, sys

def to_ms(value, unit):
    v = float(value)
    return {"ns": v / 1e6, "µs": v / 1e3, "us": v / 1e3, "ms": v, "s": v * 1e3}.get(unit, v)

def parse_duration_ms(text, metric):
    m = re.search(rf"^\s*{re.escape(metric)}\.+:.*$", text, re.M)
    if not m:
        return float("nan")
    line = m.group(0)
    def grab(key):
        mm = re.search(rf"{re.escape(key)}=([\d.]+)(ns|µs|us|ms|s)?", line)
        return to_ms(mm.group(1), mm.group(2) or "ms") if mm else float("nan")
    return grab

def parse_checks(text):
    m = re.search(r"checks_failed\.+: ([\d.]+)%\s+(\d+) out of (\d+)", text)
    if m:
        fails = int(m.group(2)); total = int(m.group(3))
        return total - fails, fails
    line = find_line(text, "checks")
    cm = re.search(r"✓\s*(\d+)\s*✗\s*(\d+)", line)
    return (int(cm.group(1)), int(cm.group(2))) if cm else (0, 0)

def find_line(text, metric):
    m = re.search(rf"^\s*{re.escape(metric)}\.+:.*$", text, re.M)
    return m.group(0) if m else ""

mode = sys.argv[1]

if mode == "capacity":
    log_path, vus, duration_s = sys.argv[2], int(sys.argv[3]), float(sys.argv[4])
    text = open(log_path, encoding="utf-8", errors="replace").read()
    grab = parse_duration_ms(text, "http_req_duration")
    if callable(grab):
        avg, p95, p99 = grab("avg"), grab("p(95)"), grab("p(99)")
    else:
        avg = p95 = p99 = float("nan")
    failed_line = find_line(text, "http_req_failed")
    fm = re.search(r"([\d.]+)%", failed_line)
    failed = float(fm.group(1)) / 100.0 if fm else float("nan")
    req_line = find_line(text, "http_reqs")
    rm = re.search(r":\s*(\d+)", req_line)
    reqs = int(rm.group(1)) if rm else 0
    passes, fails = parse_checks(text)
    if failed != failed:  # NaN -> derive from checks
        failed = (fails / (passes + fails)) if (passes + fails) else 1.0
    breach = (p95 == p95 and p95 > 500) or failed > 0.01
    verdict = "BREACH" if breach else "PASS"
    print(f"{vus},{p95:.1f},{avg:.1f},{p99:.1f},{failed:.4f},{reqs},{reqs/duration_s:.1f},{passes},{fails},{verdict}")
    sys.exit(10 if breach else 0)
elif mode == "login":
    log_path, vus, duration_s = sys.argv[2], int(sys.argv[3]), float(sys.argv[4])
    text = open(log_path, encoding="utf-8", errors="replace").read()
    passes, fails = parse_checks(text)
    attempts = passes + fails
    rate = (passes / attempts) if attempts else 0.0
    print(f"login_burst vus={vus} duration={duration_s}s attempts={attempts} success={passes} rejected/other={fails} success_rate={rate:.3f}")
    sys.exit(0)
