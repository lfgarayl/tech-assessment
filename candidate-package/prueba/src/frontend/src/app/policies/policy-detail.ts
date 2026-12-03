import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { EMPTY } from 'rxjs';
import { ApiError, isApiError } from '../core/api-error';
import { NoticeService } from '../core/notice.service';
import { PoliciesService } from './policies.service';
import { PolicyChange, PolicyChangeForm } from './policy-change-form';
import { canChange, PolicyDetail } from './policy.models';

@Component({
  selector: 'app-policy-detail',
  imports: [RouterLink, DecimalPipe, DatePipe, PolicyChangeForm],
  template: `
    <p><a routerLink="/policies">&larr; All policies</a></p>
    @if (policy(); as p) {
      <h1>Policy {{ p.policyNumber }}</h1>
      <dl class="summary">
        <dt>Business</dt><dd>{{ p.businessName }} ({{ p.businessType }})</dd>
        <dt>Status</dt><dd class="status">{{ p.status }}</dd>
        <dt>Term</dt><dd>{{ p.termStart }} to {{ p.termEnd }} ({{ p.termDays }} days)</dd>
        <dt>Insured value</dt><dd>{{ p.currentInsuredValue | number: '1.2-2' }}</dd>
        <dt>Premium in force</dt><dd class="premium-in-force">{{ p.premiumInForce | number: '1.2-2' }}</dd>
        <dt>Net premium charged</dt><dd class="net-premium">{{ p.netPremiumCharged | number: '1.2-2' }}</dd>
        @if (p.cancellationEffectiveDate) {
          <dt>Cancellation effective</dt><dd>{{ p.cancellationEffectiveDate }}</dd>
        }
        <dt>Source quote</dt><dd><a [routerLink]="['/quotes', p.quoteNumber]">{{ p.quoteNumber }}</a></dd>
      </dl>

      <h2>Versions</h2>
      <table class="versions">
        <thead><tr><th>Version</th><th>Effective</th><th>Insured value</th><th>Annual premium</th><th>Recorded</th><th>Agent</th></tr></thead>
        <tbody>
          @for (v of p.versions; track v.versionNumber) {
            <tr>
              <td>{{ v.versionNumber }}</td><td>{{ v.effectiveDate }}</td>
              <td>{{ v.insuredValue | number: '1.2-2' }}</td><td>{{ v.annualPremium | number: '1.2-2' }}</td>
              <td>{{ v.recordedAt | date: 'yyyy-MM-dd HH:mm' : 'UTC' }} UTC</td><td>{{ v.recordedBy }}</td>
            </tr>
          }
        </tbody>
      </table>

      <h2>Premium movements</h2>
      <table class="movements">
        <thead><tr><th>Type</th><th>Effective</th><th>Amount</th><th>Agent</th><th>Recorded</th><th>Reason</th></tr></thead>
        <tbody>
          @for (m of p.movements; track m.movementId) {
            <tr>
              <td>{{ m.type }}</td><td>{{ m.effectiveDate }}</td>
              <td class="amount">{{ m.amount > 0 ? '+' : '' }}{{ m.amount | number: '1.2-2' }}</td>
              <td>{{ m.recordedBy }}</td>
              <td>{{ m.recordedAt | date: 'yyyy-MM-dd HH:mm' : 'UTC' }} UTC</td><td>{{ m.reason }}</td>
            </tr>
          }
        </tbody>
      </table>

      @if (canChange(p)) {
        <app-policy-change-form class="endorse" title="Endorse insured value" submitLabel="Endorse"
          [withInsuredValue]="true" [send]="endorseSender(p.policyNumber)"
          (done)="onChanged($event)" (failed)="onFailed($event)" />
        <app-policy-change-form class="cancel" title="Cancel policy" submitLabel="Cancel policy"
          [send]="cancelSender(p.policyNumber)"
          (done)="onChanged($event)" (failed)="onFailed($event)" />
      }
    } @else if (loading()) {
      <p>Loading...</p>
    }
  `,
  styles: `.summary { display: grid; grid-template-columns: max-content 1fr; gap: .25rem 1rem; } dt { font-weight: 600; } dd { margin: 0; } table { border-collapse: collapse; margin: 1rem 0; } th, td { padding: .25rem .75rem; text-align: left; border-bottom: 1px solid #ddd; }`,
})
export class PolicyDetailPage {
  readonly policyNumber = input.required<string>();

  private readonly policies = inject(PoliciesService);
  private readonly notices = inject(NoticeService);

  protected readonly policy = signal<PolicyDetail | null>(null);
  protected readonly loading = signal(false);
  protected readonly canChange = canChange;

  constructor() {
    effect(() => this.load(this.policyNumber()));
  }

  protected endorseSender(number: string) {
    return (c: PolicyChange) => {
      // The form blocks a missing value; never invent a 0.
      if (c.newInsuredValue === null) return EMPTY;
      return this.policies.endorse(number, { newInsuredValue: c.newInsuredValue, effectiveDate: c.effectiveDate, reason: c.reason });
    };
  }

  protected cancelSender(number: string) {
    return (c: PolicyChange) => this.policies.cancel(number, { effectiveDate: c.effectiveDate, reason: c.reason });
  }

  /** The 200 response carries the updated policy, so the detail is refreshed from it. */
  protected onChanged(p: PolicyDetail): void {
    this.notices.dismiss();
    this.policy.set(p);
  }

  /** Business errors show a notice; CONFLICT and POLICY_NOT_ACTIVE also reload so the page shows the real state. */
  protected onFailed(e: ApiError): void {
    this.notices.showError(e);
    if (e.code === 'CONFLICT' || e.code === 'POLICY_NOT_ACTIVE') this.load(this.policyNumber());
  }

  private load(number: string): void {
    this.loading.set(true);
    this.policies.get(number).subscribe({
      next: (p) => {
        this.loading.set(false);
        this.policy.set(p);
      },
      error: (e: unknown) => {
        this.loading.set(false);
        if (isApiError(e)) this.notices.showError(e);
      },
    });
  }
}
