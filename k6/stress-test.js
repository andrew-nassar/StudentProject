// NOTE: requires authenticated session cookies (see smoke-test.js login flow).
import http from 'k6/http';
import { check, sleep } from 'k6';
import { Counter, Rate, Trend } from 'k6/metrics';

// Metrics
export const failedRequests = new Counter('failed_requests');
export const successfulRequests = new Counter('successful_requests');
export const errorRate = new Rate('error_rate');
export const responseTimeTrend = new Trend('response_time');

// Configuration
export const options = {
    // Stress: gradually increase until failure or limit
    stages: [
        { duration: '5m', target: 50 },    // Stage 1
        { duration: '10m', target: 100 },  // Stage 2
        { duration: '10m', target: 150 },  // Stage 3
        { duration: '10m', target: 200 },  // Stage 4
        { duration: '10m', target: 250 },  // Stage 5 - push to failure
        { duration: '5m', target: 0 },     // Cool down
    ],
    thresholds: {
        http_req_failed: ['rate<0.05'],  // Allow 5% failure rate during stress
        http_req_duration['p(95)']: ['<800'], // More lenient during stress
        error_rate: ['rate<0.05'],
    },
};

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5049';

// Per-VU student tracking for "second device cancels first session" test
let vuStudentIds = [];

export function initVU() {
    // Each VU gets a unique student range
    vuStudentIds = [];
    for (let i = 0; i < 5; i++) {
        vuStudentIds.push((__VU % 10000) + i + 1);
    }
}

// Test: Stress - students pagination under load
function stressStudentsPagination() {
    const studentId = vuStudentIds[Math.floor(Math.random() * vuStudentIds.length)];
    
    const res = http.get(`${BASE_URL}/api/v1/teacher/students?pageNumber=1&pageSize=20`, {
        headers: {
            'Accept': 'application/json',
        },
    });
    
    const success = check(res, {
        'students status 200': (r) => r.status === 200,
        'has data': (r) => r.json().data && r.json().data.items !== undefined,
    });
    
    if (!success) {
        failedRequests.add(1);
    } else {
        successfulRequests.add(1);
    }
    
    responseTimeTrend.add(res.timings.duration);
    sleep(0.3);
}

// Test: Stress - teachers pagination
function stressTeachersPagination() {
    const res = http.get(`${BASE_URL}/api/v1/admin/teachers?page=1&pageSize=20`, {
        headers: {
            'Accept': 'application/json',
        },
    });
    
    check(res, {
        'teachers status 200': (r) => r.status === 200,
    });
    
    responseTimeTrend.add(res.timings.duration);
    sleep(0.3);
}

// Test: Stress - videos pagination
function stressVideosPagination() {
    const res = http.get(`${BASE_URL}/api/v1/teacher/videos?page=1&pageSize=20`, {
        headers: {
            'Accept': 'application/json',
        },
    });
    
    check(res, {
        'videos status 200': (r) => r.status === 200,
    });
    
    responseTimeTrend.add(res.timings.duration);
    sleep(0.3);
}

// Test: Stress - get student by ID
function stressGetStudent() {
    const studentId = vuStudentIds[0] || 1;
    const res = http.get(`${BASE_URL}/api/v1/teacher/students/${studentId}`, {
        headers: {
            'Accept': 'application/json',
        },
    });
    
    check(res, {
        'student status 200': (r) => r.status === 200,
    });
    
    responseTimeTrend.add(res.timings.duration);
    sleep(0.3);
}

// Test: Stress - get video by ID
function stressGetVideo() {
    const videoId = Math.floor(Math.random() * 5000) + 1;
    const res = http.get(`${BASE_URL}/api/v1/videos/${videoId}`, {
        headers: {
            'Accept': 'application/json',
        },
    });
    
    check(res, {
        'video status 200': (r) => r.status === 200,
    });
    
    responseTimeTrend.add(res.timings.duration);
    sleep(0.3);
}

// Main VU default function
export default function() {
    initVU();
    stressStudentsPagination();
    stressTeachersPagination();
    stressVideosPagination();
    stressGetStudent();
    stressGetVideo();
    sleep(1);
}

// Setup - run once per VU
export function setup() {
    initVU();
    return {};
}

// Summary
export function handleSummary(data) {
    return {
        'stress-summary.json': JSON.stringify({
            VU: __VU,
            iterations: __ITERATIONS,
            errors: __ITERATIONS - successfulRequests.count,
            avg_response_time: responseTimeTrend.cur(),
        }),
    };
}