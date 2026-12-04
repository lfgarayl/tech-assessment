import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AgentService } from '../core/agent.service';
import { NoticeService } from '../core/notice.service';
import { QuoteForm } from './quote-form';
import { QuotesService } from './quotes.service';
import { ReferenceService } from './reference.service';
import { apiError, quote, REFERENCE } from './testing';

function setup(create: ReturnType<typeof vi.fn>) {
  localStorage.clear();
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      { provide: QuotesService, useValue: { create } },
      { provide: ReferenceService, useValue: { get: () => of(REFERENCE) } },
    ],
  });
  const fixture = TestBed.createComponent(QuoteForm);
  return fixture;
}

async function fill(fixture: ReturnType<typeof setup>, name: string, type: string, value: string, date: string) {
  const el = fixture.nativeElement as HTMLElement;
  const set = (sel: string, v: string) => {
    const i = el.querySelector(sel) as HTMLInputElement;
    i.value = v;
    i.dispatchEvent(new Event(sel.startsWith('select') ? 'change' : 'input'));
  };
  set('[formControlName=businessName]', name);
  set('select', type);
  set('[formControlName=insuredValue]', value);
  set('[formControlName=startDate]', date);
  await fixture.whenStable();
}

describe('New quote form', () => {
  it('rule panel shows the configured thresholds and hazardous trades', async () => {
    const fixture = setup(vi.fn());
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('.general')?.textContent).toBe('800,000.00');
    expect(el.querySelector('.hazardous')?.textContent).toBe('600,000.00');
    expect(el.querySelector('.trades')?.textContent).toContain('Restaurant and Workshop');
  });

  it('business types come from the reference data', async () => {
    const fixture = setup(vi.fn());
    await fixture.whenStable();
    const opts = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('select option')).map((o) => o.textContent);
    expect(opts).toContain('Retail shop');
    expect(opts).toContain('Workshop');
  });

  it('submit is disabled until an agent name is set', async () => {
    const fixture = setup(vi.fn());
    await fixture.whenStable();
    const btn = (fixture.nativeElement as HTMLElement).querySelector('button[type=submit]') as HTMLButtonElement;
    expect(btn.disabled).toBe(true);
    TestBed.inject(AgentService).setName('ana');
    await fixture.whenStable();
    fixture.detectChanges();
    expect(btn.disabled).toBe(false);
  });

  it('API field errors appear at the fields and typed values are kept', async () => {
    const create = vi.fn().mockReturnValue(
      throwError(() =>
        apiError('VALIDATION_FAILED', {
          status: 400,
          fieldErrors: {
            insuredValue: [{ code: 'OUT_OF_RANGE', message: 'Insured value must be between 10,000.00 and 2,000,000.00.' }],
            businessName: [{ code: 'TOO_SHORT', message: 'Name is too short.' }],
          },
        }),
      ),
    );
    const fixture = setup(create);
    TestBed.inject(AgentService).setName('ana');
    await fixture.whenStable();
    await fill(fixture, 'A', 'Office', '5000', '2026-12-15');
    ((fixture.nativeElement as HTMLElement).querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const labels = Array.from(el.querySelectorAll('label'));
    const byLabel = (t: string) => labels.find((l) => l.textContent?.includes(t))!;
    expect(byLabel('Insured value').querySelector('.field-error')?.textContent).toContain('between 10,000.00');
    expect(byLabel('Business name').querySelector('.field-error')?.textContent).toContain('too short');
    expect((el.querySelector('[formControlName=insuredValue]') as HTMLInputElement).value).toBe('5,000');
    expect((el.querySelector('[formControlName=businessName]') as HTMLInputElement).value).toBe('A');
    expect(TestBed.inject(NoticeService).notice()).toBeNull();
  });

  it('result panel shows number, premium, validity, status and review reasons', async () => {
    const q = quote({
      quoteNumber: 'Q-2026-000007', annualPremium: 1320, status: 'PendingReview', reviewRequired: true,
      reviewReasons: [{ code: 'HIGH_INSURED_VALUE', message: 'Insured values above 800,000.00 require review.' }],
    });
    const fixture = setup(vi.fn().mockReturnValue(of(q)));
    TestBed.inject(AgentService).setName('ana');
    await fixture.whenStable();
    await fill(fixture, 'Blue Fern', 'Office', '900000', '2026-12-15');
    ((fixture.nativeElement as HTMLElement).querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    const text = (fixture.nativeElement as HTMLElement).querySelector('app-quote-summary')?.textContent ?? '';
    for (const t of ['Q-2026-000007', '1,320.00', '2026-12-01', '2026-12-31', 'Pending review', 'HIGH_INSURED_VALUE', 'require review']) {
      expect(text).toContain(t);
    }
  });

  it('VALIDATION_FAILED without field errors shows a notice', async () => {
    const create = vi.fn().mockReturnValue(throwError(() => apiError('VALIDATION_FAILED', { status: 400 })));
    const fixture = setup(create);
    TestBed.inject(AgentService).setName('ana');
    await fixture.whenStable();
    await fill(fixture, 'Blue Fern', 'Office', '5000', '2026-12-15');
    ((fixture.nativeElement as HTMLElement).querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    expect(TestBed.inject(NoticeService).notice()).not.toBeNull();
  });
});
