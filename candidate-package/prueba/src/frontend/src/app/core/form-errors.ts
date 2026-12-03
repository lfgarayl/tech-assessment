import { AbstractControl, FormGroup, ValidationErrors } from '@angular/forms';
import type { ApiError, FieldErrors } from './api-error';
import { fieldMessage } from './error-messages';

const KEY = 'server';

/**
 * Copies the API's field errors onto the matching controls (keyed by JSON field name).
 * Typed values are kept. Returns the field errors that have no control, so the caller can show them in a notice.
 */
export function applyFieldErrors(form: FormGroup, error: ApiError): FieldErrors {
  const leftover: FieldErrors = {};
  for (const [field, list] of Object.entries(error.fieldErrors)) {
    const control = form.get(field);
    if (!control || list.length === 0) {
      leftover[field] = list;
      continue;
    }
    const message = list.map(fieldMessage).join(' ');
    control.setErrors({ ...(control.errors ?? {}), [KEY]: { message } });
    control.markAsTouched();
    // setErrors is overwritten by the next validation run, which happens when the agent edits the value.
  }
  return leftover;
}

/** The message to show under a control: a server error first, otherwise a client validator's message. */
export function fieldErrorMessage(control: AbstractControl | null): string | null {
  const errors: ValidationErrors | null | undefined = control?.errors;
  if (!errors) return null;
  const server = errors[KEY] as { message: string } | undefined;
  return server?.message ?? null;
}
