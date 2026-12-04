import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AgentService } from '../core/agent.service';
import { NoticeService } from '../core/notice.service';
import { apiError } from '../quotes/testing';
import { PolicyDetailPage } from './policy-detail';
import { PoliciesService } from './policies.service';
import { policy } from './testing';

function setup(svc: Record<string, unknown>) {
  localStorage.clear();
  TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: PoliciesService, useValue: svc }] });
  TestBed.inject(AgentService).setName('ana');
  const fixture = TestBed.createComponent(PolicyDetailPage);
  fixture.componentRef.setInput('policyNumber', 'NGC-2026-000001');
  return fixture;
}

async function render(fixture: ReturnType<typeof setup>) {
  await fixture.whenStable();
  fixture.detectChanges();
  return fixture.nativeElement as HTMLElement;
}

const active = () => policy({ status: 'Active', cancellationEffectiveDate: null });

function fill(el: HTMLElement, form: string, values: Record<string, string>) {
  for (const [name, value] of Object.entries(values)) {
    const c = el.querySelector(`.${form} [formcontrolname="${name}"]`) as HTMLInputElement;
    c.value = value;
    c.dispatchEvent(new Event('input'));
  }
}

describe('Policy detail', () => {
  it('renders a policy with two versions and three movements', async () => {
    const el = await render(setup({ get: () => of(policy()) }));
    expect(el.querySelector('.status')?.textContent).toBe('Cancelled');
    expect(el.querySelector('.premium-in-force')?.textContent).toBe('630.00');
    expect(el.querySelector('.net-premium')?.textContent).toBe('366.50');
    expect(el.querySelectorAll('table.versions tbody tr').length).toBe(2);
    const rows = Array.from(el.querySelectorAll('table.movements tbody tr'));
    expect(rows.length).toBe(3);
    expect(rows.map((r) => r.querySelector('.amount')?.textContent)).toEqual(['+420.00', '+105.29', '-158.79']);
    expect(rows[2].textContent).toContain('Cancellation');
    expect(rows[2].textContent).toContain('luis');
    expect(rows[2].textContent).toContain('Business closed');
    expect(rows[2].textContent).toContain('2027-06-02 08:00 UTC');
    expect(el.textContent).toContain('2027-09-14');
  });

  it('hides the endorsement and cancellation forms when the policy is not Active', async () => {
    const el = await render(setup({ get: () => of(policy()) }));
    expect(el.querySelector('app-policy-change-form')).toBeNull();
  });

  it('endorses and refreshes the detail from the response', async () => {
    const updated = policy({ status: 'Active', premiumInForce: 840, cancellationEffectiveDate: null });
    const endorse = vi.fn().mockReturnValue(of(updated));
    const fixture = setup({ get: () => of(active()), endorse });
    const el = await render(fixture);
    expect(el.querySelectorAll('app-policy-change-form').length).toBe(2);
    fill(el, 'endorse', { newInsuredValue: '400000', effectiveDate: '2027-09-14', reason: ' More stock ' });
    (el.querySelector('.endorse form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
    expect(endorse).toHaveBeenCalledWith('NGC-2026-000001', { newInsuredValue: 400000, effectiveDate: '2027-09-14', reason: 'More stock' });
    expect(el.querySelector('.premium-in-force')?.textContent).toBe('840.00');
  });

  it('cancels with the contract body and refreshes', async () => {
    const cancel = vi.fn().mockReturnValue(of(policy()));
    const fixture = setup({ get: () => of(active()), cancel });
    const el = await render(fixture);
    fill(el, 'cancel', { effectiveDate: '2027-09-14', reason: 'Business closed' });
    (el.querySelector('.cancel form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
    expect(cancel).toHaveBeenCalledWith('NGC-2026-000001', { effectiveDate: '2027-09-14', reason: 'Business closed' });
    expect(el.querySelector('.status')?.textContent).toBe('Cancelled');
    expect(el.querySelector('app-policy-change-form')).toBeNull();
  });

  it('shows a notice for POLICY_NOT_ACTIVE and reloads the policy', async () => {
    const endorse = vi.fn().mockReturnValue(throwError(() => apiError('POLICY_NOT_ACTIVE')));
    const get = vi.fn().mockReturnValue(of(active()));
    const fixture = setup({ get, endorse });
    const el = await render(fixture);
    fill(el, 'endorse', { newInsuredValue: '400000', effectiveDate: '2027-09-14', reason: 'More stock' });
    (el.querySelector('.endorse form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    expect(TestBed.inject(NoticeService).notice()?.message).toContain('not active');
    expect(get).toHaveBeenCalledTimes(2);
  });

  it('reloads on CONFLICT', async () => {
    const cancel = vi.fn().mockReturnValue(throwError(() => apiError('CONFLICT', { status: 409 })));
    const get = vi.fn().mockReturnValue(of(active()));
    const fixture = setup({ get, cancel });
    const el = await render(fixture);
    fill(el, 'cancel', { effectiveDate: '2027-09-14', reason: 'Business closed' });
    (el.querySelector('.cancel form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    expect(TestBed.inject(NoticeService).notice()?.message).toContain('latest data has been loaded');
    expect(get).toHaveBeenCalledTimes(2);
  });

  it('shows field errors at the fields and keeps typed values', async () => {
    const err = apiError('VALIDATION_FAILED', {
      status: 400, fieldErrors: { newInsuredValue: [{ code: 'OUT_OF_RANGE', message: 'Insured value must be between 10,000.00 and 2,000,000.00' }] },
    });
    const endorse = vi.fn().mockReturnValue(throwError(() => err));
    const fixture = setup({ get: () => of(active()), endorse });
    const el = await render(fixture);
    fill(el, 'endorse', { newInsuredValue: '5000', effectiveDate: '2027-09-14', reason: 'More stock' });
    (el.querySelector('.endorse form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
    expect(el.querySelector('.endorse .field-error')?.textContent).toContain('between 10,000.00 and 2,000,000.00');
    expect((el.querySelector('.endorse [formcontrolname="newInsuredValue"]') as HTMLInputElement).value).toBe('5,000');
    expect(TestBed.inject(NoticeService).notice()).toBeNull();
  });

  it('VALIDATION_FAILED without field errors shows a notice', async () => {
    const endorse = vi.fn().mockReturnValue(throwError(() => apiError('VALIDATION_FAILED', { status: 400 })));
    const fixture = setup({ get: () => of(active()), endorse });
    const el = await render(fixture);
    fill(el, 'endorse', { newInsuredValue: '5000', effectiveDate: '2027-09-14', reason: 'More stock' });
    (el.querySelector('.endorse form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
    expect(TestBed.inject(NoticeService).notice()).not.toBeNull();
  });

  it('endorsement with an empty insured value shows required and does not call the service', async () => {
    const endorse = vi.fn();
    const fixture = setup({ get: () => of(active()), endorse });
    const el = await render(fixture);
    fill(el, 'endorse', { effectiveDate: '2027-09-14', reason: 'More stock' });
    (el.querySelector('.endorse form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
    expect(endorse).not.toHaveBeenCalled();
    expect(el.querySelector('.endorse .field-error')?.textContent).toContain('required');
  });
});
