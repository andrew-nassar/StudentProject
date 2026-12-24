import re, sys

log = open("test.log", encoding="utf-8", errors="replace").read()
fails = []
# xUnit console format: "  Failed Ns.Test [1 ms]\n  Error Message:\n   ...\n  Stack Trace:\n   ..."
pattern = re.compile(r"Failed (\S+) \[.*?\]\s*\n\s*Error Message:\s*\n(.*?)\n\s*Stack Trace:\s*\n(.*?)(?=\n\s*Failed |\n\s*Passed |\Z)", re.S)
for m in pattern.finditer(log):
    name, msg, stack = m.group(1), m.group(2).strip(), m.group(3).strip()
    fails.append((name, msg, stack))

def esc(s):
    return s.replace("%", "%25").replace("\r", "%0A").replace("\n", "%0A")

if not fails:
    print("::error::No structured failures parsed; tail of test.log follows")
    for line in log.splitlines()[-40:]:
        print(f"::error::{esc(line)}")
    sys.exit(0)

for name, msg, stack in fails[:25]:
    short = name.split(".")[-1]
    first_stack = next((l.strip() for l in stack.splitlines() if "at " in l), "")
    print(f"::error title={esc(short)}::{esc(msg[:400] + ' | ' + first_stack[:200])}")
