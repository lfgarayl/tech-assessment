import { FormControl, FormGroup } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { parseApiError } from './api-error';
import { applyFieldErrors, fieldErrorMessage } from './form-errors';

const validation = (errors: unknown) =>
  parseApiError(new HttpErrorResponse({
    status: 400,
    error: { type: 'x', title: 't', status: 400, detail: 'd', code: 'VALIDATION_FAILED', traceId: 'z', errors },
  }));

describe('applyFieldErrors', () => {
  const makeForm = () => new FormGroup({
    businessName: new FormControl('Cafe'),
    insuredValue: new FormControl(5000),
  });

  it('Insured value out of range on the quote form: message under the field, values kept', () => {
    const form = makeForm();
    const msg = 'Insured value must be between 10,000.00 and 2,000,000.00';
    const leftover = applyFieldErrors(form, validation({ insuredValue: [{ code: 'OUT_OF_RANGE', message: msg }] }));
    const c = form.controls.insuredValue;
    expect(fieldErrorMessage(c)).toBe(msg);
    expect(c.touched).toBe(true);
    expect(form.value).toEqual({ businessName: 'Cafe', insuredValue: 5000 });
    expect(leftover).toEqual({});
  });

  it('clears the server error when the agent edits the field', () => {
    const form = makeForm();
    applyFieldErrors(form, validation({ insuredValue: [{ code: 'OUT_OF_RANGE', message: 'm' }] }));
    form.controls.insuredValue.setValue(20000);
    expect(fieldErrorMessage(form.controls.insuredValue)).toBeNull();
  });

  it('returns errors for fields without a control so they can be shown in a notice', () => {
    const form = makeForm();
    const leftover = applyFieldErrors(form, validation({ 'X-Agent-Name': [{ code: 'TOO_LONG', message: 'Too long' }] }));
    expect(leftover['X-Agent-Name'][0].message).toBe('Too long');
  });

  it('falls back to a message by code when the API message is empty', () => {
    const form = makeForm();
    applyFieldErrors(form, validation({ businessName: [{ code: 'REQUIRED', message: '' }] }));
    expect(fieldErrorMessage(form.controls.businessName)).toMatch(/required/i);
  });
});
