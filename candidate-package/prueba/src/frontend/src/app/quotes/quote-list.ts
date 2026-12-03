import { DecimalPipe } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { isApiError } from '../core/api-error';
import { NoticeService } from '../core/notice.service';
import { QUOTE_STATUSES, QuotePage, QuoteStatus, STATUS_LABELS } from './quote.models';
import { QuotesService } from './quotes.service';

@Component({
  selector: 'app-quote-list',
  imports: [RouterLink, DecimalPipe],
  template: `
    <h1>Quotes</h1>
    <label>Status
      <select class="status-filter" [value]="status()" (change)="setStatus($any($event.target).value)">
        <option value="">All</option>
        @for (s of statuses; track s) {
          <option [value]="s">{{ labels[s] }}{{ s === 'PendingReview' ? ' (review queue)' : '' }}</option>
        }
      </select>
    </label>
    @if (data(); as d) {
      @if (d.items.length === 0) {
        <p class="empty">No quotes found.</p>
      } @else {
        <table>
          <thead><tr><th>Quote</th><th>Business</th><th>Premium</th><th>Valid until</th><th>Status</th><th>Review</th></tr></thead>
          <tbody>
            @for (q of d.items; track q.quoteNumber) {
              <tr>
                <td><a [routerLink]="['/quotes', q.quoteNumber]">{{ q.quoteNumber }}</a></td>
                <td>{{ q.businessName }}</td>
                <td>{{ q.annualPremium | number: '1.2-2' }}</td>
                <td>{{ q.validUntil }}</td>
                <td>{{ labels[q.status] }}</td>
                <td>
                  @for (r of q.reviewReasons; track r.code) { <div>{{ r.message }}</div> }
                </td>
              </tr>
            }
          </tbody>
        </table>
      }
      <nav class="pager" aria-label="Pagination">
        <button type="button" class="prev" [disabled]="d.page <= 1" (click)="go(d.page - 1)">Previous</button>
        <span>Page {{ d.page }} of {{ d.totalPages || 1 }} ({{ d.totalCount }} quotes)</span>
        <button type="button" class="next" [disabled]="d.page >= d.totalPages" (click)="go(d.page + 1)">Next</button>
      </nav>
    }
  `,
  styles: `table { border-collapse: collapse; margin: 1rem 0; } th, td { padding: .25rem .75rem; text-align: left; border-bottom: 1px solid #ddd; } .pager { display: flex; gap: 1rem; align-items: center; }`,
})
export class QuoteList implements OnInit {
  private readonly quotes = inject(QuotesService);
  private readonly notices = inject(NoticeService);

  protected readonly statuses = QUOTE_STATUSES;
  protected readonly labels = STATUS_LABELS;
  protected readonly status = signal<QuoteStatus | ''>('');
  protected readonly page = signal(1);
  protected readonly pageSize = 20;
  protected readonly data = signal<QuotePage | null>(null);

  ngOnInit(): void {
    this.load();
  }

  protected setStatus(value: QuoteStatus | ''): void {
    this.status.set(value);
    this.page.set(1);
    this.load();
  }

  protected go(page: number): void {
    this.page.set(page);
    this.load();
  }

  private load(): void {
    this.quotes.list({ status: this.status(), page: this.page(), pageSize: this.pageSize }).subscribe({
      next: (d) => this.data.set(d),
      error: (e: unknown) => isApiError(e) && this.notices.showError(e),
    });
  }
}
