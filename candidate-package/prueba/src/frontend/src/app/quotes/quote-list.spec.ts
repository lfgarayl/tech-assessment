import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { QuoteList } from './quote-list';
import { QuotesService } from './quotes.service';
import { quote } from './testing';

function page(page: number, totalPages: number) {
  return { page, pageSize: 20, totalCount: 45, totalPages, items: [quote({ status: 'PendingReview', reviewRequired: true, reviewReasons: [{ code: 'HIGH_INSURED_VALUE', message: 'Insured values above 1,000,000.00 require review.' }] })] };
}

describe('Quote list', () => {
  it('filters by status (review queue) and paginates, resetting to page 1', async () => {
    const list = vi.fn().mockImplementation((q) => of(page(q.page, 3)));
    TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: QuotesService, useValue: { list } }] });
    const fixture = TestBed.createComponent(QuoteList);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    expect(list).toHaveBeenLastCalledWith({ status: '', page: 1, pageSize: 20 });
    expect(el.textContent).toContain('require review');

    (el.querySelector('button.next') as HTMLButtonElement).click();
    expect(list).toHaveBeenLastCalledWith({ status: '', page: 2, pageSize: 20 });

    const sel = el.querySelector('select.status-filter') as HTMLSelectElement;
    sel.value = 'PendingReview';
    sel.dispatchEvent(new Event('change'));
    expect(list).toHaveBeenLastCalledWith({ status: 'PendingReview', page: 1, pageSize: 20 });
    expect(Array.from(sel.options).map((o) => o.value)).toContain('PendingReview');
  });
});
