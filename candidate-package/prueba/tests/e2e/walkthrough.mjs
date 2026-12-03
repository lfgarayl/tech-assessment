// End-to-end walkthrough through the web container (nginx on :4200 -> api), task 12.2.
// Run after `docker compose up -d --build` from prueba/: node tests/e2e/walkthrough.mjs (Node 24+, no packages needed).
const base = 'http://localhost:4200';
const out = [];
const log = (step, ok, info) => { out.push({ step, ok, info }); console.log(`${ok ? 'PASS' : 'FAIL'} | ${step} | ${info}`); };

async function call(method, path, body, agent) {
  const headers = { 'Content-Type': 'application/json' };
  if (agent) headers['X-Agent-Name'] = agent;
  const r = await fetch(base + path, { method, headers, body: body ? JSON.stringify(body) : undefined });
  const text = await r.text();
  let json; try { json = JSON.parse(text); } catch { json = text; }
  return { status: r.status, json, type: r.headers.get('content-type'), location: r.headers.get('location') };
}

const iso = (d) => d.toISOString().slice(0, 10);
const madridToday = new Date(new Date().toLocaleString('en-US', { timeZone: 'Europe/Madrid' }));
const addDays = (n) => { const d = new Date(Date.UTC(madridToday.getFullYear(), madridToday.getMonth(), madridToday.getDate())); d.setUTCDate(d.getUTCDate() + n); return iso(d); };

// 0. SPA served, deep link falls back to index.html
let r = await fetch(base + '/'); let html = await r.text();
log('SPA index served', r.status === 200 && html.includes('<app-root'), `status ${r.status}`);
r = await fetch(base + '/policies/NGC-2026-000001'); html = await r.text();
log('Deep link falls back to index.html', r.status === 200 && html.includes('<app-root'), `status ${r.status}`);

// 1. Reference data (rule panel)
let x = await call('GET', '/api/reference');
log('Reference data / current review rule', x.status === 200 && x.json.quoteReviewRule?.generalThreshold === 1000000, JSON.stringify(x.json.quoteReviewRule));

// 2. Quote that needs review
const start = addDays(5);
x = await call('POST', '/api/quotes', { businessName: 'Walkthrough Test Office', businessType: 'Office', insuredValue: 1000000.01, startDate: start }, 'ana');
const quote = x.json;
log('Create quote above threshold -> 201 PendingReview', x.status === 201 && quote.status === 'PendingReview' && !!x.location,
  `${quote.quoteNumber} status ${quote.status} premium ${quote.annualPremium} reasons ${JSON.stringify(quote.reviewReasons?.map(r => r.code))} Location ${x.location}`);

// 3. Field errors
x = await call('POST', '/api/quotes', { businessName: 'A', businessType: 'Warehouse', insuredValue: 5000, startDate: start }, 'ana');
log('Invalid quote -> 400 field errors', x.status === 400 && x.json.code === 'VALIDATION_FAILED', `fields ${Object.keys(x.json.errors ?? {}).join(',')}`);
x = await call('POST', '/api/quotes', { businessName: 'No Agent', businessType: 'Office', insuredValue: 50000, startDate: start });
log('Missing agent header -> 400 AGENT_REQUIRED', x.status === 400 && x.json.code === 'AGENT_REQUIRED', `${x.status} ${x.json.code}`);

// 4. Issue before review -> 422
x = await call('POST', '/api/policies', { quoteNumber: quote.quoteNumber }, 'luis');
log('Issue pending quote -> 422 QUOTE_REVIEW_REQUIRED', x.status === 422 && x.json.code === 'QUOTE_REVIEW_REQUIRED', `${x.status} ${x.json.code}`);

// 5. Review: self-approval then second agent
x = await call('POST', `/api/quotes/${quote.quoteNumber}/approve`, { reason: 'Looks fine to me' }, 'Ana');
log('Creator approves (other case) -> 422 SELF_APPROVAL_NOT_ALLOWED', x.status === 422 && x.json.code === 'SELF_APPROVAL_NOT_ALLOWED', `${x.status} ${x.json.code}`);
x = await call('POST', `/api/quotes/${quote.quoteNumber}/approve`, { reason: 'Sprinklers verified on site' }, 'luis');
log('Second agent approves -> 200 Open', x.status === 200 && x.json.status === 'Open', `status ${x.json.status} decision ${JSON.stringify(x.json.reviewDecision)}`);

// 6. Issue
x = await call('POST', '/api/policies', { quoteNumber: quote.quoteNumber }, 'luis');
const policy = x.json;
log('Issue -> 201 Active, version 1, Issue movement', x.status === 201 && policy.status === 'Active' && policy.movements?.length === 1,
  `${policy.policyNumber} term ${policy.termStart}..${policy.termEnd} premium ${policy.premiumInForce} movement ${policy.movements?.[0]?.amount}`);
x = await call('POST', '/api/policies', { quoteNumber: quote.quoteNumber }, 'luis');
log('Second issue -> 422 QUOTE_ALREADY_ISSUED', x.status === 422 && x.json.code === 'QUOTE_ALREADY_ISSUED', `${x.status} ${x.json.code}`);
x = await call('GET', `/api/quotes/${quote.quoteNumber}`);
log('Quote shows Issued with policy number', x.json.status === 'Issued' && x.json.policyNumber === policy.policyNumber, `${x.json.status} ${x.json.policyNumber}`);

// 7. Endorse
const endorseDate = addDays(15);
x = await call('POST', `/api/policies/${policy.policyNumber}/endorsements`, { newInsuredValue: 1500000.00, effectiveDate: endorseDate, reason: 'Second warehouse floor' }, 'marta');
const endorsed = x.json;
log('Endorse -> 200 version 2 + pro-rata movement', x.status === 200 && endorsed.versions?.length === 2 && endorsed.movements?.length === 2,
  `premium in force ${endorsed.premiumInForce} movement ${endorsed.movements?.[1]?.amount} net ${endorsed.netPremiumCharged}`);
x = await call('POST', `/api/policies/${policy.policyNumber}/endorsements`, { newInsuredValue: 1500000.00, effectiveDate: endorseDate, reason: 'Same again' }, 'marta');
log('Same insured value -> 422 NO_CHANGE', x.status === 422 && x.json.code === 'NO_CHANGE', `${x.status} ${x.json.code}`);
x = await call('POST', `/api/policies/${policy.policyNumber}/endorsements`, { newInsuredValue: 1400000.00, effectiveDate: addDays(10), reason: 'Out of sequence' }, 'marta');
log('Earlier than latest version -> 422 EFFECTIVE_DATE_OUT_OF_SEQUENCE', x.status === 422 && x.json.code === 'EFFECTIVE_DATE_OUT_OF_SEQUENCE', `${x.status} ${x.json.code}`);

// 8. Cancel
x = await call('POST', `/api/policies/${policy.policyNumber}/cancellation`, { effectiveDate: addDays(30), reason: 'Business sold' }, 'marta');
const cancelled = x.json;
log('Cancel -> 200 Cancelled + negative movement', x.status === 200 && cancelled.status === 'Cancelled' && cancelled.movements?.[2]?.amount < 0,
  `movement ${cancelled.movements?.[2]?.amount} net ${cancelled.netPremiumCharged} cancellation ${cancelled.cancellationEffectiveDate}`);
x = await call('POST', `/api/policies/${policy.policyNumber}/cancellation`, { effectiveDate: addDays(31), reason: 'Again' }, 'marta');
log('Cancel twice -> 422 POLICY_NOT_ACTIVE', x.status === 422 && x.json.code === 'POLICY_NOT_ACTIVE', `${x.status} ${x.json.code}`);

// 9. History
x = await call('GET', `/api/policies/${policy.policyNumber}`);
const types = x.json.movements?.map(m => `${m.type} ${m.amount}`);
const sum = x.json.movements?.reduce((s, m) => s + m.amount, 0);
log('History: Issue, Endorsement, Cancellation in order; net = sum', JSON.stringify(x.json.movements?.map(m => m.type)) === '["Issue","Endorsement","Cancellation"]' && Math.abs(sum - x.json.netPremiumCharged) < 0.005,
  `${types?.join(' | ')} net ${x.json.netPremiumCharged}`);

// 10. Search
x = await call('GET', '/api/policies?query=walkthrough%20TEST');
log('Search by name, case-insensitive', x.status === 200 && x.json.items?.some(p => p.policyNumber === policy.policyNumber), `${x.json.totalCount} result(s)`);
x = await call('GET', `/api/policies?query=${policy.policyNumber.toLowerCase().slice(0, 8)}&status=Cancelled`);
log('Search by number prefix + status filter', x.status === 200 && x.json.items?.some(p => p.policyNumber === policy.policyNumber), `${x.json.totalCount} result(s)`);
x = await call('GET', '/api/policies?pageSize=101');
log('Page size 101 -> 400 OUT_OF_RANGE', x.status === 400 && JSON.stringify(x.json.errors?.pageSize).includes('OUT_OF_RANGE'), `${x.status}`);

// 11. Seed data visible
x = await call('GET', '/api/policies?pageSize=50');
const statuses = [...new Set(x.json.items?.map(p => p.status))].sort();
log('Seed shows Active, Cancelled, Expired', ['Active', 'Cancelled', 'Expired'].every(s => statuses.includes(s)), statuses.join(','));
x = await call('GET', '/api/quotes?status=PendingReview');
log('Review queue has the seeded pending quote', x.status === 200 && x.json.totalCount >= 1, `${x.json.totalCount} pending`);

// 12. Error format through the proxy
x = await call('GET', '/api/unknown');
log('Unknown route -> 404 problem+json NOT_FOUND', x.status === 404 && x.type?.includes('application/problem+json') && x.json.code === 'NOT_FOUND' && /^[0-9a-f]{32}$/.test(x.json.traceId), `${x.type} traceId ${x.json.traceId}`);

const failed = out.filter(o => !o.ok).length;
console.log(`\n${out.length - failed}/${out.length} steps passed`);
process.exit(failed ? 1 : 0);
