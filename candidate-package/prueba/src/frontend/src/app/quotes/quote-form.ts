import { Component, inject, OnInit, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { isApiError } from '../core/api-error';
import { fieldErrorMessage, applyFieldErrors } from '../core/form-errors';
import { NoticeService } from '../core/notice.service';
import { MoneyInputDirective } from '../core/money-input';
import { RequiresAgentDirective } from '../core/requires-agent.directive';
import { Quote, ReferenceData } from './quote.models';
import { QuoteSummary } from './quote-summary';
import { QuotesService } from './quotes.service';
import { ReferenceService } from './reference.service';
import { ReviewRulePanel } from './review-rule-panel';

@Component({
  selector: 'app-quote-form',
  imports: [ReactiveFormsModule, RouterLink, RequiresAgentDirective, MoneyInputDirective, QuoteSummary, ReviewRulePanel],
  template: `
    <h1>New quote</h1>
    @if (reference(); as ref) {
      <app-review-rule-panel [reference]="ref" />
    }
    <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
      <label>Business name
        <input formControlName="businessName" />
        @if (error('businessName'); as m) { <span class="field-error" role="alert">{{ m }}</span> }
      </label>
      <label>Business type
        <select formControlName="businessType">
          <option value="">Select...</option>
          @for (t of reference()?.businessTypes ?? []; track t.code) {
            <option [value]="t.code">{{ t.name }}</option>
          }
        </select>
        @if (error('businessType'); as m) { <span class="field-error" role="alert">{{ m }}</span> }
      </label>
      <label>Insured value
        <input appMoneyInput formControlName="insuredValue" placeholder="e.g. 250,000.00" />
        @if (error('insuredValue'); as m) { <span class="field-error" role="alert">{{ m }}</span> }
      </label>
      <label>Start date
        <input type="date" formControlName="startDate" />
        @if (error('startDate'); as m) { <span class="field-error" role="alert">{{ m }}</span> }
      </label>
      <button type="submit" appRequiresAgent [disabled]="submitting()">Create quote</button>
    </form>
    @if (result(); as q) {
      <app-quote-summary [quote]="q" />
      <a [routerLink]="['/quotes', q.quoteNumber]">Open quote</a>
    }
  `,
  styles: `
    form { display: grid; gap: .75rem; max-width: 28rem; margin: 1rem 0; }
    label { display: grid; gap: .25rem; }
    .field-error { color: #b03a2e; font-size: .9rem; }
  `,
})
export class QuoteForm implements OnInit {
  private readonly quotes = inject(QuotesService);
  private readonly referenceService = inject(ReferenceService);
  private readonly notices = inject(NoticeService);

  protected readonly form = inject(FormBuilder).nonNullable.group({
    businessName: ['', Validators.required],
    businessType: ['', Validators.required],
    insuredValue: [null as number | null, Validators.required],
    startDate: ['', Validators.required],
  });
  protected readonly reference = signal<ReferenceData | null>(null);
  protected readonly result = signal<Quote | null>(null);
  protected readonly submitting = signal(false);

  ngOnInit(): void {
    this.referenceService.get().subscribe({
      next: (r) => this.reference.set(r),
      error: (e: unknown) => isApiError(e) && this.notices.showError(e),
    });
  }

  protected error(name: string): string | null {
    const c = this.form.get(name);
    if (!c) return null;
    const server = fieldErrorMessage(c);
    if (server) return server;
    return c.touched && c.errors?.['required'] ? 'This field is required.' : null;
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    this.submitting.set(true);
    this.result.set(null);
    this.quotes
      .create({
        businessName: v.businessName,
        businessType: v.businessType as Quote['businessType'],
        insuredValue: Number(v.insuredValue),
        startDate: v.startDate,
      })
      .subscribe({
        next: (q) => {
          this.submitting.set(false);
          this.notices.dismiss();
          this.result.set(q);
        },
        error: (e: unknown) => {
          this.submitting.set(false);
          if (!isApiError(e)) return;
          if (e.kind === 'validation') {
            const leftover = applyFieldErrors(this.form, e);
            // Nothing placed on a control (no errors, or none match): the agent still sees the error.
            if (Object.keys(leftover).length > 0 || Object.keys(e.fieldErrors).length === 0) this.notices.showError(e);
          } else {
            this.notices.showError(e);
          }
        },
      });
  }
}
