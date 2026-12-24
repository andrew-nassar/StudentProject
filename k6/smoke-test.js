import http from 'k6/http';
import { check, sleep } from 'k6';

// Configuration
export const options = {
    stages: [
        { duration: '2m', target: 10 },   // Warmup
        { duration: '5m', target: 20 },   // Load increase
        { duration: '2m', target: 20 },   // Stabilize
    ],
    thresholds: {
        http_req_failed: ['rate<0.01'],
        http_req_duration['p(95)']: ['<500'],
    },
};

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5049';

// Helper function to get auth headers
function getAuthHeaders() {
    // Based on README: cookies with credentials: "include"
    // Since we're testing against running app, we need to handle auth
    return {};
}

// Test: Get students with pagination
export function getStudents() {
    const params = {
        headers: {
            'Accept': 'application/json',
        },
        // Based on README: credentials: "include" for cookies
        // But k6 default is no credentials, so we'll try without first
    };

    const res = http.get(`${BASE_URL}/api/v1/students?pageNumber=1&pageSize=20`, params);
    
    check(res, {
        'students status is 200': (r) => r.status === 200,
        'has items': (r) => r.json().items && r.json().items.length > 0,
        'has page info': (r) => r.json().page && r.json().totalCount !== undefined,
    });

    sleep(1);
}

// Test: Get teacher with pagination
function getTeachers() {
    const params = {
        headers: {
            'Accept': 'application/json',
        },
    };

    const res = http.get(`${BASE_URL}/api/v1/teachers?pageNumber=1&pageSize=20`, params);
    
    check(res, {
        'teachers status is 200': (r) => r.status === 200,
        'has items': (r) => r.json().items && r.json().items.length > 0,
    });

    sleep(1);
}

// Test: Get videos with pagination
function getVideos() {
    const params = {
        headers: {
            'Accept': 'application/json',
        },
    };

    const res = http.get(`${BASE_URL}/api/v1/videos?pageNumber=1&pageSize=20`, params);
    
    check(res, {
        'videos status is 200': (r) => r.status === 200,
        'has items': (r) => r.json().items && r.json().items.length > 0,
    });

    sleep(1);
}

// Test: Get student by ID
function getStudentById() {
    const params = {
        headers: {
            'Accept': 'application/json',
        },
    };

    // Assuming student ID 1 exists in seed data
    const res = http.get(`${BASE_URL}/api/v1/students/1`, params);
    
    check(res, {
        'student status is 200': (r) => r.status === 200,
    });

    sleep(1);
}

// Test: Get video by ID
function getVideoById() {
    const params = {
        headers: {
            'Accept': 'application/json',
        },
    };

    const res = http.get(`${BASE_URL}/api/v1/videos/1`, params);
    
    check(res, {
        'video status is 200': (r) => r.status === 200,
    });

    sleep(1);
}

// Main test function
export function setup() {
    // Could setup auth tokens here if needed
    return {};
}

// Run all test functions
export default function() {
    // Run each test with small delay
    getStudents();
    getTeachers();
    getVideos();
    getStudentById();
    getVideoById();
    sleep(1);
}