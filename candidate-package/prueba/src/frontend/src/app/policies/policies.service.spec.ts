import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { PoliciesService } from './policies.service';

describe('PoliciesService', () => {
  it('uses the contract endpoints and parameters', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const s = TestBed.inject(PoliciesService);
    const ctl = TestBed.inject(HttpTestingController);

    s.search({ query: ' blue ', status: 'Active', page: 2, pageSize: 20 }).subscribe();
    const r = ctl.expectOne((q) => q.url === '/api/policies');
    expect(r.request.params.get('query')).toBe('blue');
    expect(r.request.params.get('status')).toBe('Active');
    expect(r.request.params.get('page')).toBe('2');
    r.flush({});

    s.search({ query: '', status: '', page: 1, pageSize: 20 }).subscribe();
    const r2 = ctl.expectOne((q) => q.url === '/api/policies');
    expect(r2.request.params.has('query')).toBe(false);
    expect(r2.request.params.has('status')).toBe(false);
    r2.flush({});

    const body = { newInsuredValue: 300000, effectiveDate: '2027-06-15', reason: 'New stock' };
    s.endorse('NGC-2026-000001', body).subscribe();
    expect(ctl.expectOne('/api/policies/NGC-2026-000001/endorsements').request.body).toEqual(body);
    s.cancel('NGC-2026-000001', { effectiveDate: '2027-06-15', reason: 'Closed' }).subscribe();
    expect(ctl.expectOne('/api/policies/NGC-2026-000001/cancellation').request.method).toBe('POST');
    s.get('NGC-2026-000001').subscribe();
    expect(ctl.expectOne('/api/policies/NGC-2026-000001').request.method).toBe('GET');
  });
});
