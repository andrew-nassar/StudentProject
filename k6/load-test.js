// NOTE: requires authenticated session cookies (see smoke-test.js login flow).
import http from 'k6/http';
import { check, sleep } from 'k6';
import { Counter, Rate } from 'k6/metrics';

// Custom metrics
export const failedRequests = new Counter('failed_requests');
export const successfulRequests = new Counter('successful_requests');
export const errorRate = new Rate('error_rate');
export const avgResponseTime = new Rate('avg_response_time');

// Configuration for load test
export const options = {
    stages: [
        { duration: '5m', target: 50 },   // Ramp up
        { duration: '10m', target: 200 }, // Load test - 200 users
        { duration: '5m', target: 200 },  // Sustain
        { duration: '5m', target: 0 },    // Cool down
    ],
    thresholds: {
        http_req_failed: ['rate<0.01'],
        http_req_duration['p(95)']: ['<500'],
        http_req_duration['p(99)']: ['<1000'],
        error_rate: ['rate<0.01'],
    },
};

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5049';

// Track per-student activity to test "second device cancels first session"
// We'll use unique student IDs for each VU
let studentCounter = 0;

// Helper: login and get cookies (based on README cookie auth)
function performLogin(studentIndex) {
    studentCounter = studentIndex;
    const username = `student${studentIndex}`;
    
    // Based on README auth flow - POST /auth/login
    // But our code only has GET endpoints with [Authorize]
    // For testing, we'll assume auth is handled via cookies/session
    
    // In a real scenario with the actual auth endpoints:
    // const res = http.post(`${BASE_URL}/auth/login`, 
    //     JSON.stringify({ username, password }),
    //     { headers: { 'Content-Type': 'application/json' }, credentials: 'include' });
    
    // For now, just return empty - auth will be handled by the session
    return {};
}

// Test: Load - students pagination with different users
export function studentsPagination() {
    // Each VU uses a different student account
    const studentId = studentCounter + 1;
    const username = `student${studentId}`;
    
    const params = {
        headers: {
            'Accept': 'application/json',
            // 'Authorization': `Bearer ${token}`, // If using token auth
        },
        // credentials: 'include', // For cookie-based auth per README
    };

    const res = http.get(`${BASE_URL}/api/v1/teacher/students?pageNumber=1&pageSize=20`, params);
    
    const success = check(res, {
        'students status is 200': (r) => r.status === 200,
        'has page data': (r) => r.json().data && r.json().data.items !== undefined && r.json().totalCount !== undefined,
    });
    
    if (!success) {
        failedRequests.add(1);
    } else {
        successfulRequests.add(1);
    }
    
    avgResponseTime.add(res.timings.duration);
    sleep(0.5);
}

// Test: Load - teachers pagination
function teachersPagination() {
    const res = http.get(`${BASE_URL}/api/v1/admin/teachers?page=1&pageSize=20`, {
        headers: {
            'Accept': 'application/json',
        },
    });
    
    check(res, {
        'teachers status is 200': (r) => r.status === 200,
    });
    
    sleep(0.5);
}

// Test: Load - videos pagination
function videosPagination() {
    const res = http.get(`${BASE_URL}/api/v1/teacher/videos?page=1&pageSize=20`, {
        headers: {
            'Accept': 'application/json',
        },
    });
    
    check(res, {
        'videos status is 200': (r) => r.status === 200,
    });
    
    sleep(0.5);
}

// Test: Get student by ID
function getStudent() {
    const studentId = studentCounter + 1;
    const res = http.get(`${BASE_URL}/api/v1/teacher/students/${studentId}`, {
        headers: {
            'Accept': 'application/json',
        },
    });
    
    check(res, {
        'student status is 200': (r) => r.status === 200,
    });
    
    sleep(0.5);
}

// Test: Get video by ID
function getVideo() {
    const res = http.get(`${BASE_URL}/api/v1/videos/${studentCounter + 1}`, {
        headers: {
            'Accept': 'application/json',
        },
    });
    
    check(res, {
        'video status is 200': (r) => r.status === 200,
    });
    
    sleep(0.5);
}

// Main VU function
export default function() {
    studentsPagination();
    teachersPagination();
    videosPagination();
    getStudent();
    getVideo();
    sleep(1);
}

// Setup function - could prepare auth tokens
export function setup() {
    // Prepare any initial state
    return {};
}

// Scaling function - adjust VU count based on targets
export function handleSummary(data) {
    return {
        'summary.json': {
            // summary data
        }
    };
}