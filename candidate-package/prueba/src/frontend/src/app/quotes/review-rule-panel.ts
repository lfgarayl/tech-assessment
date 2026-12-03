import { DecimalPipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import type { ReferenceData } from './quote.models';

/** Explains the current review rule exactly as configured in /api/reference (R07). */
@Component({
  selector: 'app-review-rule-panel',
  imports: [DecimalPipe],
  template: `
    <aside class="rule" aria-label="Review rule">
      <h2>When is a review required?</h2>
      <ul>
        <li>Insured value above <strong class="general">{{ rule().generalThreshold | number: '1.2-2' }}</strong>.</li>
        <li>
          <span class="trades">{{ tradeNames() }}</span> with insured value above
          <strong class="hazardous">{{ rule().hazardousThreshold | number: '1.2-2' }}</strong>.
        </li>
      </ul>
      <p>A second agent must approve a quote under review before a policy can be issued.</p>
    </aside>
  `,
  styles: `.rule { border: 1px solid #c9d6e4; background: #f5f9fd; padding: .75rem 1rem; border-radius: 6px; }`,
})
export class ReviewRulePanel {
  readonly reference = input.required<ReferenceData>();
  protected readonly rule = computed(() => this.reference().quoteReviewRule);
  protected readonly tradeNames = computed(() => {
    const names = new Map(this.reference().businessTypes.map((b) => [b.code, b.name]));
    return this.rule().hazardousTrades.map((c) => names.get(c) ?? c).join(' and ');
  });
}
