import { HttpErrorResponse } from '@angular/common/http';
import { parseApiError } from './api-error';
import { ErrorMessages, errorMessageFor } from './error-messages';
import { ApiErrorCode } from './api-error';

const problem = (over: Record<string, unknown>) => ({
  type: 'about:blank', title: 't', status: 422, detail: 'd', code: 'NO_CHANGE', traceId: 'abc123', ...over,
});
const http = (status: number, body: unknown) =>
  new HttpErrorResponse({ status, error: body, statusText: 'x' });

describe('parseApiError', () => {
  it('parses a Problem Details body', () => {
    const e = parseApiError(http(422, problem({ code: 'QUOTE_EXPIRED', detail: 'Expired on 2026-01-01' })));
    expect(e.status).toBe(422);
    expect(e.code).toBe('QUOTE_EXPIRED');
    expect(e.detail).toBe('Expired on 2026-01-01');
    expect(e.traceId).toBe('abc123');
  });

  it('copies field errors', () => {
    const e = parseApiError(http(400, problem({
      status: 400, code: 'VALIDATION_FAILED',
      errors: { insuredValue: [{ code: 'OUT_OF_RANGE', message: 'Insured value must be between 10,000.00 and 2,000,000.00' }] },
    })));
    expect(e.fieldErrors['insuredValue'][0].code).toBe('OUT_OF_RANGE');
  });

  it('classifies status 0 as a network failure', () => {
    const e = parseApiError(new HttpErrorResponse({ status: 0, error: new ProgressEvent('error') }));
    expect(e.kind).toBe('network');
  });

  it('classifies a non-Problem-Details 5xx body as a server error', () => {
    const e = parseApiError(http(502, '<html>Bad gateway</html>'));
    expect(e.kind).toBe('server');
    expect(e.traceId).toBeUndefined();
  });

  it('classifies INTERNAL_ERROR as a server error', () => {
    const e = parseApiError(http(500, problem({ status: 500, code: 'INTERNAL_ERROR' })));
    expect(e.kind).toBe('server');
  });
});

describe('error messages', () => {
  const codes: ApiErrorCode[] = [
    'VALIDATION_FAILED', 'AGENT_REQUIRED', 'NOT_FOUND', 'METHOD_NOT_ALLOWED', 'CONFLICT', 'INTERNAL_ERROR',
    'QUOTE_EXPIRED', 'QUOTE_ALREADY_ISSUED', 'QUOTE_REVIEW_REQUIRED', 'QUOTE_START_DATE_PASSED',
    'QUOTE_NOT_PENDING_REVIEW', 'SELF_APPROVAL_NOT_ALLOWED', 'POLICY_NOT_ACTIVE',
    'EFFECTIVE_DATE_OUT_OF_RANGE', 'EFFECTIVE_DATE_OUT_OF_SEQUENCE', 'NO_CHANGE',
  ];

  it('has a message for every code of the contract', () => {
    for (const c of codes) expect(ErrorMessages[c], c).toBeTruthy();
  });

  it('Issuing an expired quote: says the quote expired and a new quote is needed', () => {
    const m = errorMessageFor(parseApiError(http(422, problem({ code: 'QUOTE_EXPIRED' })))).message.toLowerCase();
    expect(m).toContain('expired');
    expect(m).toContain('new quote');
  });

  it('Start date passed on issue: says the start date passed and a new quote is needed', () => {
    const m = errorMessageFor(parseApiError(http(422, problem({ code: 'QUOTE_START_DATE_PASSED' })))).message.toLowerCase();
    expect(m).toContain('start date has passed');
    expect(m).toContain('new quote');
  });

  it('Self approval: says another agent must review', () => {
    const m = errorMessageFor(parseApiError(http(422, problem({ code: 'SELF_APPROVAL_NOT_ALLOWED' })))).message;
    expect(m).toContain('Another agent must review this quote');
  });

  it('Concurrent change: says someone else changed this record', () => {
    const m = errorMessageFor(parseApiError(http(409, problem({ status: 409, code: 'CONFLICT' })))).message.toLowerCase();
    expect(m).toContain('someone else changed this record');
  });

  it('Server error: says something went wrong, invites a retry, shows the reference', () => {
    const n = errorMessageFor(parseApiError(http(500, problem({ status: 500, code: 'INTERNAL_ERROR', traceId: 'abc123' }))));
    expect(n.message.toLowerCase()).toContain('something went wrong');
    expect(n.message.toLowerCase()).toContain('try again');
    expect(n.reference).toBe('abc123');
  });

  it('Unknown code falls back to detail', () => {
    const n = errorMessageFor(parseApiError(http(422, problem({ code: 'BRAND_NEW_RULE', detail: 'Some rule failed' }))));
    expect(n.message).toBe('Some rule failed');
  });

  it('Network failure: says the server could not be reached and invites a retry', () => {
    const n = errorMessageFor(parseApiError(new HttpErrorResponse({ status: 0 })));
    expect(n.message.toLowerCase()).toContain('could not be reached');
    expect(n.message.toLowerCase()).toContain('try again');
  });
});
