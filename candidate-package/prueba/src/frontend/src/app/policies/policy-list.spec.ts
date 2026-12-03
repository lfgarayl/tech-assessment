import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { PolicyList } from './policy-list';
import { PoliciesService } from './policies.service';
import { summary } from './testing';

describe('Policy list', () => {
  it('calls the service with query, status and page when filters change', async () => {
    const search = vi.fn().mockImplementation((q) =>
      of({ page: q.page, pageSize: 20, totalCount: 45, totalPages: 3, items: [summary()] }));
    TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: PoliciesService, useValue: { search } }] });
    const fixture = TestBed.createComponent(PolicyList);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    expect(search).toHaveBeenLastCalledWith({ query: '', status: '', page: 1, pageSize: 20 });
    expect(el.textContent).toContain('NGC-2026-000001');
    expect(el.textContent).toContain('200,000.00');

    (el.querySelector('button.next') as HTMLButtonElement).click();
    expect(search).toHaveBeenLastCalledWith({ query: '', status: '', page: 2, pageSize: 20 });

    const input = el.querySelector('input.query') as HTMLInputElement;
    input.value = 'blue';
    input.dispatchEvent(new Event('input'));
    (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    expect(search).toHaveBeenLastCalledWith({ query: 'blue', status: '', page: 1, pageSize: 20 });

    const sel = el.querySelector('select.status-filter') as HTMLSelectElement;
    sel.value = 'Cancelled';
    sel.dispatchEvent(new Event('change'));
    expect(search).toHaveBeenLastCalledWith({ query: 'blue', status: 'Cancelled', page: 1, pageSize: 20 });
  });

  it('shows an empty state', async () => {
    const search = vi.fn().mockReturnValue(of({ page: 1, pageSize: 20, totalCount: 0, totalPages: 0, items: [] }));
    TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: PoliciesService, useValue: { search } }] });
    const fixture = TestBed.createComponent(PolicyList);
    await fixture.whenStable();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('No policies found');
  });
});
