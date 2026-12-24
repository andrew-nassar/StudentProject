// Steady-state authenticated workload for capacity measurement.
// Sessions are pre-issued by tools/LoadSeed (see .github/workflows/load-test.yml),
// so this measures API throughput, not the login endpoint (covered separately
// by k6/login-burst.js). Each VU uses a distinct account.
import http from 'k6/http';
import { check, sleep } from 'k6';
import { SharedArray } from 'k6/data';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5049';
const sessions = new SharedArray('sessions', () => JSON.parse(open(__ENV.SESSIONS_PATH || './k6/sessions-data.json')));
const teachers = [];
const students = [];
for (const s of sessions) (s.role === 'Teacher' ? teachers : students).push(s);
const teacherSeats = Math.min(teachers.length, parseInt(__ENV.TEACHER_SEATS || '5', 10));

function pickSession() {
    const vu = __VU; // 1-based
    if (vu <= teacherSeats) return teachers[(vu - 1) % teachers.length];
    return students[(vu - teacherSeats - 1) % students.length];
}

export const options = {
    thresholds: {
        http_req_failed: ['rate<0.01'],
        http_req_duration: ['p(95)<500'],
    },
};

export default function () {
    const s = pickSession();
    const params = { headers: { Cookie: `sp_session=${s.token}`, Accept: 'application/json' } };
    let path;
    if (s.role === 'Teacher') {
        path = __ITER % 3 === 0 ? '/api/v1/teacher/students?page=1&pageSize=20'
             : __ITER % 3 === 1 ? '/api/v1/teacher/videos?page=1&pageSize=20'
             : '/api/v1/auth/me';
    } else {
        path = __ITER % 5 === 0 ? '/api/v1/auth/me' : '/api/v1/student/videos';
    }
    const res = http.get(`${BASE_URL}${path}`, params);
    const checkName = s.role === 'Teacher'
        ? (path.includes('/students') ? 'teacher students 200' : path.includes('/videos') ? 'teacher videos 200' : 'teacher me 200')
        : (path.includes('/me') ? 'student me 200' : 'student videos 200');
    check(res, { [checkName]: (r) => r.status === 200 });
    sleep(0.5);
}
