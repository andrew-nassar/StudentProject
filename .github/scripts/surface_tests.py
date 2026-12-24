import re, sys

log = open("test.log", encoding="utf-8", errors="replace").read()

def esc(s):
    return s.replace("%", "%25").replace("\r", "%0A").replace("\n", "%0A")

# Split into per-test blocks
blocks = re.split(r"(?=\n\s*Failed \S+ \[)", log)
count = 0
for block in blocks:
    m = re.search(r"Failed (\S+) \[", block)
    if not m:
        continue
    name = m.group(1).split(".")[-1]
    msg_m = re.search(r"Error Message:\s*\n(.*?)\n\s*Stack Trace:", block, re.S)
    msg = msg_m.group(1).strip() if msg_m else "?"
    frames = [l.strip() for l in block.splitlines() if "at StudentProject" in l]
    frame = frames[0] if frames else ""
    out_lines = []
    if "Standard Output Messages" in block:
        out = block.split("Standard Output Messages", 1)[1]
        for line in out.splitlines():
            s = line.strip()
            if any(k in s for k in ("Exception", "error", "Error", "fail:", "InvalidOperation")) and len(s) > 3:
                out_lines.append(s)
            if len(out_lines) >= 2:
                break
    detail = " | ".join([msg[:1600]] + [l[:220] for l in out_lines])
    print(f"::error title={esc(name)}::{esc(detail)}")
    count += 1
    if count >= 25:
        break

if count == 0 and "Failed " in log:
    print("::error::No structured failures parsed")
    for line in log.splitlines()[-40:]:
        print(f"::error::{esc(line)}")
