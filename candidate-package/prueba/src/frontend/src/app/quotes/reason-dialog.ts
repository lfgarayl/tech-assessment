import { Component, inject, input, output, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable } from 'rxjs';
import { ApiError, isApiError } from '../core/api-error';
import { applyFieldErrors, fieldErrorMessage } from '../core/form-errors';
import type { Quote } from './quote.models';

/** Modal asking for the decision reason (3 to 500 characters is enforced by the API; blank is blocked here). */
@Component({
  selector: 'app-reason-dialog',
  imports: [ReactiveFormsModule],
  template: `
    <div class="backdrop">
      <form class="dialog" role="dialog" aria-modal="true" [attr.aria-label]="title()" [formGroup]="form" (ngSubmit)="confirm()" novalidate>
        <h2>{{ title() }}</h2>
        <label>Reason
          <textarea formControlName="reason" rows="4"></textarea>
          @if (message(); as m) { <span class="field-error" role="alert">{{ m }}</span> }
        </label>
        <div class="buttons">
          <button type="button" class="cancel" (click)="cancelled.emit()">Cancel</button>
          <button type="submit" class="confirm" [disabled]="busy()">{{ confirmLabel() }}</button>
        </div>
      </form>
    </div>
  `,
  styles: `
    .backdrop { position: fixed; inset: 0; background: rgba(0,0,0,.4); display: grid; place-items: center; }
    .dialog { background: #fff; padding: 1rem 1.5rem; border-radius: 8px; width: min(30rem, 90vw); display: grid; gap: .75rem; }
    label { display: grid; gap: .25rem; }
    .field-error { color: #b03a2e; font-size: .9rem; }
    .buttons { display: flex; gap: .5rem; justify-content: flex-end; }
  `,
})
export class ReasonDialog {
  readonly title = input.required<string>();
  readonly confirmLabel = input.required<string>();
  /** Sends the decision; the dialog shows field errors itself. */
  readonly send = input.required<(reason: string) => Observable<Quote>>();
  readonly done = output<Quote>();
  readonly failed = output<ApiError>();
  readonly cancelled = output<void>();

  protected readonly busy = signal(false);
  protected readonly form = inject(FormBuilder).nonNullable.group({
    reason: ['', [Validators.required, (c: { value: string }) => (c.value.trim() ? null : { required: true })]],
  });

  protected message(): string | null {
    const c = this.form.controls.reason;
    return fieldErrorMessage(c) ?? (c.touched && c.errors?.['required'] ? 'A reason is required.' : null);
  }

  protected confirm(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.busy.set(true);
    this.send()(this.form.getRawValue().reason.trim()).subscribe({
      next: (q) => {
        this.busy.set(false);
        this.done.emit(q);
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
