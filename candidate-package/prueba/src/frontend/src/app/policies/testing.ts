import type { PolicyDetail, PolicySummary } from './policy.models';

export function summary(overrides: Partial<PolicySummary> = {}): PolicySummary {
  return {
    policyNumber: 'NGC-2026-000001', businessName: 'Blue Fern Cafe', businessType: 'RetailShop', status: 'Active',
    termStart: '2026-12-15', termEnd: '2027-12-14', currentInsuredValue: 200000, premiumInForce: 420, ...overrides,
  };
}

/** Policy with two versions and three movements (policy-history spec). */
export function policy(overrides: Partial<PolicyDetail> = {}): PolicyDetail {
  return {
    ...summary({ currentInsuredValue: 300000, premiumInForce: 630, status: 'Cancelled' }),
    quoteNumber: 'Q-2026-000001', termDays: 365, netPremiumCharged: 366.5, cancellationEffectiveDate: '2027-09-14',
    issuedAt: '2026-12-01T10:00:00Z', issuedBy: 'ana',
    versions: [
      { versionNumber: 1, effectiveDate: '2026-12-15', insuredValue: 200000, annualPremium: 420, recordedAt: '2026-12-01T10:00:00Z', recordedBy: 'ana' },
      { versionNumber: 2, effectiveDate: '2027-06-15', insuredValue: 300000, annualPremium: 630, recordedAt: '2027-06-01T09:30:00Z', recordedBy: 'ana' },
    ],
    movements: [
      { movementId: 1, type: 'Issue', versionNumber: 1, effectiveDate: '2026-12-15', amount: 420, recordedAt: '2026-12-01T10:00:00Z', recordedBy: 'ana', reason: 'Policy issued' },
      { movementId: 2, type: 'Endorsement', versionNumber: 2, effectiveDate: '2027-06-15', amount: 105.29, recordedAt: '2027-06-01T09:30:00Z', recordedBy: 'ana', reason: 'New stock' },
      { movementId: 3, type: 'Cancellation', versionNumber: 2, effectiveDate: '2027-09-14', amount: -158.79, recordedAt: '2027-06-02T08:00:00Z', recordedBy: 'luis', reason: 'Business closed' },
    ],
    ...overrides,
  };
}
