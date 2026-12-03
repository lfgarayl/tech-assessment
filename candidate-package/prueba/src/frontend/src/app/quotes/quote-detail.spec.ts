import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AgentService } from '../core/agent.service';
import { NoticeService } from '../core/notice.service';
import { QuoteDetail } from './quote-detail';
import type { Quote, QuoteStatus } from './quote.models';
import { QuotesService } from './quotes.service';
import { apiError, quote } from './testing';

function setup(svc: Partial<Record<keyof QuotesService, unknown>>) {
  localStorage.clear();
  TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: QuotesService, useValue: svc }] });
  TestBed.inject(AgentService).setName('luis');
  const fixture = TestBed.createComponent(QuoteDetail);
  fixture.componentRef.setInput('quoteNumber', 'Q-2026-000001');
  return fixture;
}

const buttons = (el: HTMLElement) =>
  Array.from(el.querySelectorAll('.actions button')).map((b) => b.textContent?.trim());

describe('Quote detail', () => {
  const cases: [QuoteStatus, string[]][] = [
    ['Open', ['Issue policy']],
    ['PendingReview', ['Approve', 'Reject']],
    ['Issued', []],
    ['Rejected', []],
    ['Expired', []],
  ];
  for (const [status, expected] of cases) {
    it(`actions for status ${status}: ${expected.join(', ') || 'none'}`, async () => {
      const fixture = setup({ get: () => of(quote({ status, reviewRequired: status === 'PendingReview', policyNumber: status === 'Issued' ? 'P-2026-000001' : null })) });
      await fixture.whenStable();
      fixture.detectChanges();
      expect(buttons(fixture.nativeElement)).toEqual(expected);
    });
  }

  it('shows review reasons and decision', async () => {
    const fixture = setup({
      get: () =>
        of(quote({
          status: 'Open', reviewRequired: true,
          reviewReasons: [{ code: 'HIGH_HAZARD_TRADE', message: 'Restaurant quotes above 750,000.00 require review (hazardous trade).' }],
          reviewDecision: { outcome: 'Approved', decidedBy: 'luis', decidedAt: '2026-12-02T09:00:00Z', reason: 'Sprinklers verified' },
        })),
    });
    await fixture.whenStable();
    fixture.detectChanges();
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('hazardous trade');
    expect(text).toContain('Approved by luis');
    expect(text).toContain('Sprinklers verified');
  });

  it('issue navigates to the new policy', async () => {
    const issue = vi.fn().mockReturnValue(of({ policyNumber: 'P-2026-000009' }));
    const fixture = setup({ get: () => of(quote()), issue });
    const nav = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    await fixture.whenStable();
    fixture.detectChanges();
    ((fixture.nativeElement as HTMLElement).querySelector('button.issue') as HTMLButtonElement).click();
    expect(issue).toHaveBeenCalledWith('Q-2026-000001');
    expect(nav).toHaveBeenCalledWith(['/policies', 'P-2026-000009']);
  });

  it('409 CONFLICT on issue shows the notice and reloads the quote', async () => {
    const get = vi.fn().mockReturnValueOnce(of(quote())).mockReturnValueOnce(of(quote({ status: 'Issued', policyNumber: 'P-2026-000001' })));
    const issue = vi.fn().mockReturnValue(throwError(() => apiError('CONFLICT', { status: 409 })));
    const fixture = setup({ get, issue });
    await fixture.whenStable();
    fixture.detectChanges();
    ((fixture.nativeElement as HTMLElement).querySelector('button.issue') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(get).toHaveBeenCalledTimes(2);
    expect(TestBed.inject(NoticeService).notice()?.message).toContain('Someone else changed');
    expect(buttons(fixture.nativeElement)).toEqual([]);
  });

  it('a business error on issue shows its notice without reloading', async () => {
    const get = vi.fn().mockReturnValue(of(quote()));
    const issue = vi.fn().mockReturnValue(throwError(() => apiError('QUOTE_START_DATE_PASSED')));
    const fixture = setup({ get, issue });
    await fixture.whenStable();
    fixture.detectChanges();
    ((fixture.nativeElement as HTMLElement).querySelector('button.issue') as HTMLButtonElement).click();
    expect(get).toHaveBeenCalledTimes(1);
    expect(TestBed.inject(NoticeService).notice()?.message).toContain('start date has passed');
  });

  describe('reason dialog', () => {
    async function openDialog(approve: unknown) {
      const fixture = setup({ get: () => of(quote({ status: 'PendingReview', reviewRequired: true })), approve });
      await fixture.whenStable();
      fixture.detectChanges();
      const el = fixture.nativeElement as HTMLElement;
      (el.querySelector('button.approve') as HTMLButtonElement).click();
      fixture.detectChanges();
      return { fixture, el };
    }
    const submit = (el: HTMLElement) =>
      (el.querySelector('[role=dialog]') as HTMLFormElement).dispatchEvent(new Event('submit'));

    it('requires a reason before calling the API', async () => {
      const approve = vi.fn();
      const { fixture, el } = await openDialog(approve);
      submit(el);
      fixture.detectChanges();
      expect(approve).not.toHaveBeenCalled();
      expect(el.querySelector('[role=dialog] .field-error')?.textContent).toContain('reason is required');
    });

    it('approves with the reason and updates the quote', async () => {
      const decided: Quote = quote({ status: 'Open', reviewRequired: true });
      const approve = vi.fn().mockReturnValue(of(decided));
      const { fixture, el } = await openDialog(approve);
      const ta = el.querySelector('textarea') as HTMLTextAreaElement;
      ta.value = 'Sprinklers verified on site';
      ta.dispatchEvent(new Event('input'));
      submit(el);
      await fixture.whenStable();
      fixture.detectChanges();
      expect(approve).toHaveBeenCalledWith('Q-2026-000001', 'Sprinklers verified on site');
      expect(el.querySelector('[role=dialog]')).toBeNull();
      expect(buttons(el)).toEqual(['Issue policy']);
    });

    it('shows API field errors on the reason field', async () => {
      const approve = vi.fn().mockReturnValue(
        throwError(() => apiError('VALIDATION_FAILED', { status: 400, fieldErrors: { reason: [{ code: 'TOO_SHORT', message: 'Reason must be 3 to 500 characters.' }] } })),
      );
      const { fixture, el } = await openDialog(approve);
      const ta = el.querySelector('textarea') as HTMLTextAreaElement;
      ta.value = 'ok';
      ta.dispatchEvent(new Event('input'));
      submit(el);
      fixture.detectChanges();
      expect(el.querySelector('[role=dialog] .field-error')?.textContent).toContain('3 to 500');
      expect(ta.value).toBe('ok');
    });

    it('SELF_APPROVAL_NOT_ALLOWED shows a notice', async () => {
      const approve = vi.fn().mockReturnValue(throwError(() => apiError('SELF_APPROVAL_NOT_ALLOWED')));
      const { fixture, el } = await openDialog(approve);
      const ta = el.querySelector('textarea') as HTMLTextAreaElement;
      ta.value = 'Looks fine';
      ta.dispatchEvent(new Event('input'));
      submit(el);
      fixture.detectChanges();
      expect(TestBed.inject(NoticeService).notice()?.message).toContain('Another agent must review');
    });
  });
});
