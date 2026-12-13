import concurrent.futures
import json
import os
import statistics
import time
import urllib.request

base = os.environ.get('JELAJAH_STAGE_URL', 'http://127.0.0.1:3300')
requested = int(os.environ.get('JELAJAH_SMOKE_REQUESTS', '24'))
assert base.startswith(('http://127.0.0.1:', 'http://localhost:')), 'This smoke test is only for loopback staging.'
assert 1 <= requested <= 120

def check(_):
    start = time.perf_counter()
    with urllib.request.urlopen(base + '/api/v1/train-stations', timeout=8) as r:
        assert r.status == 200 and len(json.load(r)) >= 4
    return 1000 * (time.perf_counter() - start)

with concurrent.futures.ThreadPoolExecutor(max_workers=6) as pool:
    timings = list(pool.map(check, range(requested)))
p95 = sorted(timings)[-max(1, len(timings)//20)]
print(f'{requested} requests, concurrency 6, 0 errors, median {statistics.median(timings):.0f} ms, sample p95 {p95:.0f} ms')
