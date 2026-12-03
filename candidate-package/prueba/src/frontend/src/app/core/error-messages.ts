import type { ApiError, ApiErrorCode, FieldError } from './api-error';

/** What the agent sees for each contract code (api-errors spec; wording only, no business values). */
export const ErrorMessages: Record<ApiErrorCode, string> = {
  VALIDATION_FAILED: 'Some fields are not valid. Correct them and try again.',
  AGENT_REQUIRED: 'Enter your agent name in the top bar before making changes.',
  NOT_FOUND: 'We could not find what you asked for. Check the number and try again.',
  METHOD_NOT_ALLOWED: 'This action is not supported. Reload the page and try again.',
  CONFLICT: 'Someone else changed this record. The latest data has been loaded; review it and try again.',
  INTERNAL_ERROR: 'Something went wrong on our side. Please try again.',
  QUOTE_EXPIRED: 'This quote has expired. Create a new quote to continue.',
  QUOTE_ALREADY_ISSUED: 'A policy was already issued from this quote. Open that policy instead.',
  QUOTE_REVIEW_REQUIRED: 'This quote needs review approval before a policy can be issued. Ask another agent to review it.',
  QUOTE_START_DATE_PASSED: "This quote's start date has passed. Create a new quote with a later start date.",
  QUOTE_NOT_PENDING_REVIEW: 'This quote is not waiting for review, so it cannot be approved or rejected.',
  SELF_APPROVAL_NOT_ALLOWED: 'Another agent must review this quote. You cannot decide on a quote you created.',
  POLICY_NOT_ACTIVE: 'This policy is not active, so it cannot be changed.',
  EFFECTIVE_DATE_OUT_OF_RANGE: "The effective date must be today or later and within the policy's term. Choose another date.",
  EFFECTIVE_DATE_OUT_OF_SEQUENCE: 'The effective date cannot be earlier than the last change on this policy. Choose a later date.',
  NO_CHANGE: 'The new insured value is the same as the current one. Enter a different insured value.',
};

export const FieldFallbackMessages: Record<FieldError['code'], string> = {
  REQUIRED: 'This field is required.',
  OUT_OF_RANGE: 'This value is outside the allowed range.',
  TOO_SHORT: 'This value is too short.',
  TOO_LONG: 'This value is too long.',
  INVALID_VALUE: 'Choose one of the allowed values.',
  INVALID_FORMAT: 'This value is not in a valid format.',
};

export const NETWORK_MESSAGE = 'The server could not be reached. Check your connection and try again.';
export const SERVER_MESSAGE = 'Something went wrong. Please try again.';

export interface NoticeContent {
  message: string;
  /** traceId to quote when contacting support (server errors). */
  reference?: string;
}

export function errorMessageFor(e: ApiError): NoticeContent {
  if (e.kind === 'network') return { message: NETWORK_MESSAGE };
  if (e.kind === 'server') return { message: SERVER_MESSAGE, reference: e.traceId };
  const known = (ErrorMessages as Record<string, string>)[e.code];
  return { message: known ?? (e.detail || SERVER_MESSAGE) };
}

export function fieldMessage(fe: FieldError): string {
  return fe.message || FieldFallbackMessages[fe.code] || 'This value is not valid.';
}
