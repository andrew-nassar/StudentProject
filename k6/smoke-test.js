import http from 'k6/http';
import { check, sleep } from 'k6';

// Smoke test against the real API envelope: { success, message, data }
// Requires a teacher account (env TEACHER_USERNAME / TEACHER_PASSWORD).

export const options = {
    thresholds: {
        http_req_failed: ['rate<0.01'],
        http_req_duration['p(95)']: ['<2000'],
    },
};

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5049';
const jar = new http.CookieJar();

function login() {
    const res = http.post(
        `${BASE_URL}/api/v1/auth/login`,
        JSON.stringify({
            username: __ENV.TEACHER_USERNAME || 'teacher1',
            password: __ENV.TEACHER_PASSWORD || 'TeacherPass123',
        }),
        { headers: { 'Content-Type': 'application/json' }, cookies: jar }
    );
    return check(res, { 'login 200': (r) => r.status === 200 && r.json().data.user.role === 'Teacher' })
        ? res.json().data.csrfToken
        : null;
}

export default function () {
    if (!login()) {
        sleep(1);
        return;
    }

    const students = http.get(`${BASE_URL}/api/v1/teacher/students?page=1&pageSize=20`, { cookies: jar });
    check(students, {
        'students 200': (r) => r.status === 200,
        'students envelope': (r) => r.json().success === true && r.json().data.items !== undefined,
        'students totalCount': (r) => r.json().data.totalCount !== undefined,
    });

    const videos = http.get(`${BASE_URL}/api/v1/teacher/videos?page=1&pageSize=20`, { cookies: jar });
    check(videos, {
        'videos 200': (r) => r.status === 200 && r.json().data.items !== undefined,
    });

    const me = http.get(`${BASE_URL}/api/v1/auth/me`, { cookies: jar });
    check(me, { 'me 200': (r) => r.status === 200 && r.json().data.role === 'Teacher' });

    sleep(1);
}
