import { DecimalPipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Quote, STATUS_LABELS } from './quote.models';

/** A quote with premium, validity, status and review reasons/decision (R01, R07). */
@Component({
  selector: 'app-quote-summary',
  imports: [DecimalPipe, RouterLink],
  template: `
    <section class="summary" aria-label="Quote">
      <h2>Quote <span class="number">{{ quote().quoteNumber }}</span></h2>
      <dl>
        <dt>Business</dt><dd>{{ quote().businessName }} ({{ quote().businessType }})</dd>
        <dt>Insured value</dt><dd>{{ quote().insuredValue | number: '1.2-2' }}</dd>
        <dt>Start date</dt><dd>{{ quote().startDate }}</dd>
        <dt>Annual premium</dt><dd class="premium">{{ quote().annualPremium | number: '1.2-2' }}</dd>
        <dt>Created on</dt><dd class="created">{{ quote().createdOn }}</dd>
        <dt>Valid until</dt><dd class="valid-until">{{ quote().validUntil }}</dd>
        <dt>Created by</dt><dd>{{ quote().createdBy }}</dd>
        <dt>Status</dt><dd><span class="status" [attr.data-status]="quote().status">{{ statusLabel() }}</span></dd>
        @if (quote().policyNumber; as pn) {
          <dt>Policy</dt><dd><a [routerLink]="['/policies', pn]">{{ pn }}</a></dd>
        }
      </dl>
      @if (quote().reviewRequired) {
        <div class="review">
          <h3>Review</h3>
          <ul class="reasons">
            @for (r of quote().reviewReasons; track r.code) {
              <li><code>{{ r.code }}</code> {{ r.message }}</li>
            }
          </ul>
          @if (quote().reviewDecision; as d) {
            <p class="decision">
              {{ d.outcome }} by {{ d.decidedBy }} on {{ d.decidedAt }}: {{ d.reason }}
            </p>
          } @else {
            <p class="decision">No review decision yet.</p>
          }
        </div>
      } @else {
        <p class="review-none">No review required.</p>
      }
    </section>
  `,
  styles: `
    dl { display: grid; grid-template-columns: max-content 1fr; gap: .25rem 1rem; }
    dt { font-weight: 600; } dd { margin: 0; }
    .status { padding: 0 .5rem; border-radius: 10px; background: #e6e6e6; }
    .status[data-status=PendingReview] { background: #fff1c2; }
    .status[data-status=Open], .status[data-status=Issued] { background: #d8f0dc; }
    .status[data-status=Rejected], .status[data-status=Expired] { background: #f6d6d3; }
  `,
})
export class QuoteSummary {
  readonly quote = input.required<Quote>();
  protected readonly statusLabel = computed(() => STATUS_LABELS[this.quote().status]);
}
