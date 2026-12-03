import type { ApiError } from '../core/api-error';
import type { Quote, ReferenceData } from './quote.models';

export const REFERENCE: ReferenceData = {
  businessTypes: [
    { code: 'Office', name: 'Office', ratePerThousand: 1.2 },
    { code: 'RetailShop', name: 'Retail shop', ratePerThousand: 2.1 },
    { code: 'Restaurant', name: 'Restaurant', ratePerThousand: 3.4 },
    { code: 'Workshop', name: 'Workshop', ratePerThousand: 4.5 },
  ],
  ratingRules: {
    insuredValueMin: 10000, insuredValueMax: 2000000, largeValueThreshold: 500000,
    largeValueLoadingPercent: 10, minimumPremium: 150, quoteValidityDays: 30, maxStartDateDaysAhead: 60,
  },
  quoteReviewRule: { generalThreshold: 800000, hazardousTrades: ['Restaurant', 'Workshop'], hazardousThreshold: 600000 },
};

export function quote(overrides: Partial<Quote> = {}): Quote {
  return {
    quoteNumber: 'Q-2026-000001', businessName: 'Blue Fern Cafe', businessType: 'RetailShop', insuredValue: 200000,
    startDate: '2026-12-15', annualPremium: 420, createdOn: '2026-12-01', validUntil: '2026-12-31',
    createdAt: '2026-12-01T10:00:00Z', createdBy: 'ana', status: 'Open', reviewRequired: false, reviewReasons: [],
    reviewDecision: null, policyNumber: null, ...overrides,
  };
}

export function apiError(code: string, extra: Partial<ApiError> = {}): ApiError {
  return { kind: code === 'VALIDATION_FAILED' ? 'validation' : 'business', status: 422, code, detail: '', fieldErrors: {}, ...extra };
}
