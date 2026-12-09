import http from 'k6/http';
import { check } from 'k6';
import { Rate, Counter } from 'k6/metrics';
import { uuidv4 } from 'https://jslib.k6.io/k6-utils/1.4.0/index.js';

const BASE = __ENV.BASE_URL || 'http://localhost:8080';
const STUDENTS = Number(__ENV.STUDENTS || 100);
const JSON_HEADERS = { 'Content-Type': 'application/json' };

const unexpected = new Rate('unexpected_responses');
const paymentsCreated = new Counter('payments_created');
const reversalsCreated = new Counter('reversals_created');
const replays = new Counter('idempotent_replays');

export const options = {
  scenarios: {
    cashiers: {
      executor: 'ramping-vus',
      startVUs: 5,
      stages: [
        { duration: '10s', target: 50 },
        { duration: '30s', target: 50 },
        { duration: '5s', target: 0 },
      ],
    },
  },
  thresholds: {
    unexpected_responses: ['rate<0.001'],
    'http_req_duration{name:payment}': ['p(95)<1000'],
    'http_req_duration{name:reversal}': ['p(95)<500'],
  },
};

const post = (url, body, params = {}) =>
  http.post(`${BASE}${url}`, JSON.stringify(body), { headers: { ...JSON_HEADERS, ...(params.headers || {}) }, tags: params.tags });

export function setup() {
  const run = uuidv4().slice(0, 8);
  const branch = post('/branches', { name: `Load ${run}` }).json();
  const program = post('/programs', { name: `Load program ${run}`, courses: [{ name: 'Main', fee: 1000000 }] }).json();
  const students = [];
  for (let i = 0; i < STUDENTS; i++) {
    const s = post('/students', {
      name: `Load student ${run}-${i}`, mobile: '01700000000', branchId: branch.id,
      programId: program.id, courseIds: [program.courses[0].id], discountPercent: 0,
    }).json();
    students.push(s.id);
  }
  return { branchId: branch.id, students };
}

export default function (data) {
  // Few students, many cashiers: heavy contention on the same student rows and the branch counter.
  const studentId = data.students[Math.floor(Math.random() * data.students.length)];
  const key = uuidv4();
  const body = { branchId: data.branchId, amount: 10 };

  const pay = post(`/students/${studentId}/payments`, body, { headers: { 'Idempotency-Key': key }, tags: { name: 'payment' } });
  const ok = check(pay, { 'payment 201': (r) => r.status === 201 });
  unexpected.add(!ok);
  if (!ok) return;
  paymentsCreated.add(1);
  const payment = pay.json();

  // A double-click: same key again must replay, never create.
  const again = post(`/students/${studentId}/payments`, body, { headers: { 'Idempotency-Key': key }, tags: { name: 'replay' } });
  const replayOk = check(again, { 'replay 200 same receipt': (r) => r.status === 200 && r.json('receiptNo') === payment.receiptNo });
  unexpected.add(!replayOk);
  if (replayOk) replays.add(1);

  if (Math.random() < 0.3) {
    const rev = post(`/payments/${payment.id}/reversal`, { reason: 'load test' }, { tags: { name: 'reversal' } });
    const revOk = check(rev, { 'reversal 201': (r) => r.status === 201 });
    unexpected.add(!revOk);
    if (revOk) {
      reversalsCreated.add(1);
      const dup = post(`/payments/${payment.id}/reversal`, { reason: 'double click' }, { tags: { name: 'reversal_dup' } });
      unexpected.add(!check(dup, { 'second reversal 409': (r) => r.status === 409 }));
    }
  }
}
