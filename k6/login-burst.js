// Login-endpoint burst: distinct student account per attempt.
// Quantifies the effective login ceiling under the per-IP rate limiter
// (all VUs share one source IP - like students behind one school NAT).
import http from 'k6/http';
import { check } from 'k6';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5049';

export default function () {
    const idx = (((__VU - 1) * 1000 + __ITER) % 10000) + 1;
    const res = http.post(
        `${BASE_URL}/api/v1/auth/login`,
        JSON.stringify({ username: `student${idx}`, password: 'StudentPass123' }),
        { headers: { 'Content-Type': 'application/json', Accept: 'application/json' } }
    );
    check(res, { 'login 200': (r) => r.status === 200 });
}
