import { Component, effect, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { ApiError, isApiError } from '../core/api-error';
import { NoticeService } from '../core/notice.service';
import { RequiresAgentDirective } from '../core/requires-agent.directive';
import { actionsFor, Quote } from './quote.models';
import { QuoteSummary } from './quote-summary';
import { QuotesService } from './quotes.service';
import { ReasonDialog } from './reason-dialog';

type Decision = 'approve' | 'reject';

@Component({
  selector: 'app-quote-detail',
  imports: [QuoteSummary, RequiresAgentDirective, ReasonDialog, RouterLink],
  template: `
    <p><a routerLink="/quotes">&larr; All quotes</a></p>
    @if (quote(); as q) {
      <app-quote-summary [quote]="q" />
      <div class="actions">
        @if (actions().issue) {
          <button type="button" class="issue" appRequiresAgent [disabled]="busy()" (click)="issue()">Issue policy</button>
        }
        @if (actions().decide) {
          <button type="button" class="approve" appRequiresAgent (click)="decision.set('approve')">Approve</button>
          <button type="button" class="reject" appRequiresAgent (click)="decision.set('reject')">Reject</button>
        }
      </div>
      @if (decision(); as d) {
        <app-reason-dialog
          [title]="d === 'approve' ? 'Approve quote ' + q.quoteNumber : 'Reject quote ' + q.quoteNumber"
          [confirmLabel]="d === 'approve' ? 'Approve' : 'Reject'"
          [send]="sender(d, q.quoteNumber)"
          (done)="onDecided($event)"
          (failed)="onFailed($event)"
          (cancelled)="decision.set(null)"
        />
      }
    } @else if (loading()) {
      <p>Loading...</p>
    }
  `,
  styles: `.actions { display: flex; gap: .5rem; margin: 1rem 0; }`,
})
export class QuoteDetail {
  readonly quoteNumber = input.required<string>();

  private readonly quotes = inject(QuotesService);
  private readonly notices = inject(NoticeService);
  private readonly router = inject(Router);

  protected readonly quote = signal<Quote | null>(null);
  protected readonly loading = signal(false);
  protected readonly busy = signal(false);
  protected readonly decision = signal<Decision | null>(null);

  constructor() {
    effect(() => this.load(this.quoteNumber()));
  }

  protected actions() {
    const q = this.quote();
    return q ? actionsFor(q.status) : { issue: false, decide: false };
  }

  protected sender(d: Decision, number: string): (reason: string) => Observable<Quote> {
    return (reason) => (d === 'approve' ? this.quotes.approve(number, reason) : this.quotes.reject(number, reason));
  }

  protected issue(): void {
    const q = this.quote();
    if (!q) return;
    this.busy.set(true);
    this.quotes.issue(q.quoteNumber).subscribe({
      next: (p) => {
        this.busy.set(false);
        this.notices.dismiss();
        void this.router.navigate(['/policies', p.policyNumber]);
      },
      error: (e: unknown) => {
        this.busy.set(false);
        if (isApiError(e)) this.onFailed(e);
      },
    });
  }

  protected onDecided(q: Quote): void {
    this.decision.set(null);
    this.notices.dismiss();
    this.quote.set(q);
  }

  /** Business errors show a notice; a CONFLICT also reloads the quote (api-errors spec). */
  protected onFailed(e: ApiError): void {
    this.decision.set(null);
    this.notices.showError(e);
    if (e.code === 'CONFLICT') this.load(this.quoteNumber());
  }

  private load(number: string): void {
    this.loading.set(true);
    this.quotes.get(number).subscribe({
      next: (q) => {
        this.loading.set(false);
        this.quote.set(q);
      },
      error: (e: unknown) => {
        this.loading.set(false);
        if (isApiError(e)) this.notices.showError(e);
      },
    });
  }
}
