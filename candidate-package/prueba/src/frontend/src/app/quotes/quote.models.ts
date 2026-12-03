import type { components } from '../api/schema';

export type Quote = components['schemas']['Quote'];
export type QuotePage = components['schemas']['QuotePage'];
export type QuoteStatus = components['schemas']['QuoteStatus'];
export type CreateQuoteRequest = components['schemas']['CreateQuoteRequest'];
export type ReferenceData = components['schemas']['ReferenceData'];
export type PolicyDetail = components['schemas']['PolicyDetail'];

export const QUOTE_STATUSES: QuoteStatus[] = ['Open', 'PendingReview', 'Rejected', 'Expired', 'Issued'];

export const STATUS_LABELS: Record<QuoteStatus, string> = {
  Open: 'Open',
  PendingReview: 'Pending review',
  Rejected: 'Rejected',
  Expired: 'Expired',
  Issued: 'Issued',
};

/** Actions offered for a status (quote-management and quote-review specs); the API still has the last word. */
export function actionsFor(status: QuoteStatus): { issue: boolean; decide: boolean } {
  return { issue: status === 'Open', decide: status === 'PendingReview' };
}
