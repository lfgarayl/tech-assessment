import { Component, effect, inject, input, output, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable } from 'rxjs';
import { ApiError, isApiError } from '../core/api-error';
import { applyFieldErrors, fieldErrorMessage } from '../core/form-errors';
import { MoneyInputDirective } from '../core/money-input';
import { RequiresAgentDirective } from '../core/requires-agent.directive';
import type { PolicyDetail } from './policy.models';

export interface PolicyChange {
  newInsuredValue: number | null;
  effectiveDate: string;
  reason: string;
}

/** Endorsement (with insured value) or cancellation (without) form. Rating and rules stay on the API. */
@Component({
  selector: 'app-policy-change-form',
  imports: [ReactiveFormsModule, RequiresAgentDirective, MoneyInputDirective],
  template: `
    <form [formGroup]="form" (ngSubmit)="submit()" novalidate class="change-form">
      <h3>{{ title() }}</h3>
      @if (withInsuredValue()) {
        <label>New insured value
          <input appMoneyInput formControlName="newInsuredValue" placeholder="e.g. 250,000.00" />
          @if (message('newInsuredValue'); as m) { <span class="field-error" role="alert">{{ m }}</span> }
        </label>
      }
      <label>Effective date
        <input formControlName="effectiveDate" type="date" />
        @if (message('effectiveDate'); as m) { <span class="field-error" role="alert">{{ m }}</span> }
      </label>
      <label>Reason
        <textarea formControlName="reason" rows="3"></textarea>
        @if (message('reason'); as m) { <span class="field-error" role="alert">{{ m }}</span> }
      </label>
      <button type="submit" class="submit" appRequiresAgent [disabled]="busy()">{{ submitLabel() }}</button>
    </form>
  `,
  styles: `.change-form { display: grid; gap: .5rem; max-width: 26rem; margin: 1rem 0; } label { display: grid; gap: .25rem; } .field-error { color: #b03a2e; font-size: .9rem; }`,
})
export class PolicyChangeForm {
  readonly title = input.required<string>();
  readonly submitLabel = input.required<string>();
  readonly withInsuredValue = input(false);
  /** Sends the change to the API. */
  readonly send = input.required<(c: PolicyChange) => Observable<PolicyDetail>>();
  readonly done = output<PolicyDetail>();
  readonly failed = output<ApiError>();

  protected readonly busy = signal(false);
  private readonly fb = inject(FormBuilder);
  protected readonly form = this.fb.group({
    newInsuredValue: this.fb.control<number | null>(null, (c) =>
      this.withInsuredValue() && (c.value === null || c.value === undefined) ? { required: true } : null),
    effectiveDate: this.fb.control('', Validators.required),
    reason: this.fb.control('', (c) => (String(c.value ?? '').trim() ? null : { required: true })),
  });

  constructor() {
    // The required check depends on an input that is bound after the controls are created.
    effect(() => {
      this.withInsuredValue();
      this.form.controls.newInsuredValue.updateValueAndValidity();
    });
  }

  protected message(name: 'newInsuredValue' | 'effectiveDate' | 'reason'): string | null {
    const c = this.form.controls[name];
    return fieldErrorMessage(c) ?? (c.touched && c.errors?.['required'] ? 'This field is required.' : null);
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    this.busy.set(true);
    this.send()({ newInsuredValue: v.newInsuredValue, effectiveDate: v.effectiveDate ?? '', reason: (v.reason ?? '').trim() }).subscribe({
      next: (p) => {
        this.busy.set(false);
        this.form.reset();
        this.done.emit(p);
      },
      error: (e: unknown) => {
        this.busy.set(false);
        if (!isApiError(e)) return;
        if (e.kind === 'validation') {
          const leftover = applyFieldErrors(this.form, e);
          if (Object.keys(leftover).length === 0 && Object.keys(e.fieldErrors).length > 0) return;
        }
        this.failed.emit(e);
      },
    });
  }
}
