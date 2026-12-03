import { HttpErrorResponse } from '@angular/common/http';
import type { components } from '../api/schema';

export type ApiErrorCode = components['schemas']['ProblemDetails']['code'];
export type FieldError = components['schemas']['FieldError'];
export type FieldErrors = Record<string, FieldError[]>;
export type ApiErrorKind = 'network' | 'server' | 'validation' | 'business';

/** A failed API call, parsed from Problem Details (design D3, D10). */
export interface ApiError {
  kind: ApiErrorKind;
  status: number;
  /** A contract code, or any string the frontend does not know yet. */
  code: ApiErrorCode | (string & {});
  detail: string;
  traceId?: string;
  fieldErrors: FieldErrors;
}

function isRecord(v: unknown): v is Record<string, unknown> {
  return typeof v === 'object' && v !== null && !Array.isArray(v);
}

export function isApiError(v: unknown): v is ApiError {
  return isRecord(v) && typeof v['kind'] === 'string' && typeof v['code'] === 'string' && isRecord(v['fieldErrors']);
}

function parseFieldErrors(raw: unknown): FieldErrors {
  const out: FieldErrors = {};
  if (!isRecord(raw)) return out;
  for (const [field, list] of Object.entries(raw)) {
    if (!Array.isArray(list)) continue;
    out[field] = list
      .filter(isRecord)
      .map((e) => ({ code: String(e['code'] ?? '') as FieldError['code'], message: String(e['message'] ?? '') }));
  }
  return out;
}

export function parseApiError(err: HttpErrorResponse): ApiError {
  if (err.status === 0) {
    return { kind: 'network', status: 0, code: 'NETWORK_ERROR', detail: '', fieldErrors: {} };
  }
  const body = err.error;
  if (isRecord(body) && typeof body['code'] === 'string') {
    const code = body['code'];
    const kind: ApiErrorKind =
      err.status >= 500 || code === 'INTERNAL_ERROR' ? 'server' : code === 'VALIDATION_FAILED' ? 'validation' : 'business';
    return {
      kind,
      status: err.status,
      code,
      detail: typeof body['detail'] === 'string' ? body['detail'] : '',
      traceId: typeof body['traceId'] === 'string' ? body['traceId'] : undefined,
      fieldErrors: parseFieldErrors(body['errors']),
    };
  }
  // Not Problem Details (for example an nginx 502 when the API is down).
  return {
    kind: err.status >= 500 ? 'server' : 'business',
    status: err.status,
    code: err.status >= 500 ? 'INTERNAL_ERROR' : 'UNKNOWN_ERROR',
    detail: '',
    fieldErrors: {},
  };
}
