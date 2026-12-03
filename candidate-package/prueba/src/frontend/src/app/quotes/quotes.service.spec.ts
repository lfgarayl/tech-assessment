import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { QuotesService } from './quotes.service';

describe('QuotesService', () => {
  it('sends list filters, decisions and issue to the contract endpoints', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const s = TestBed.inject(QuotesService);
    const ctl = TestBed.inject(HttpTestingController);

    s.list({ status: 'PendingReview', page: 2, pageSize: 20 }).subscribe();
    const r = ctl.expectOne((q) => q.url === '/api/quotes');
    expect(r.request.params.get('status')).toBe('PendingReview');
    expect(r.request.params.get('page')).toBe('2');
    r.flush({});

    s.approve('Q-1', 'fine').subscribe();
    expect(ctl.expectOne('/api/quotes/Q-1/approve').request.body).toEqual({ reason: 'fine' });
    s.reject('Q-1', 'no').subscribe();
    expect(ctl.expectOne('/api/quotes/Q-1/reject').request.body).toEqual({ reason: 'no' });
    s.issue('Q-1').subscribe();
    const i = ctl.expectOne('/api/policies');
    expect(i.request.body).toEqual({ quoteNumber: 'Q-1' });
  });
});
