import type { components } from '../api/schema';

export type PolicyDetail = components['schemas']['PolicyDetail'];
export type PolicySummary = components['schemas']['PolicySummary'];
export type PolicyPage = components['schemas']['PolicyPage'];
export type PolicyStatus = components['schemas']['PolicyStatus'];
export type PolicyVersion = components['schemas']['PolicyVersion'];
export type PremiumMovement = components['schemas']['PremiumMovement'];
export type EndorsementRequest = components['schemas']['EndorsementRequest'];
export type CancellationRequest = components['schemas']['CancellationRequest'];

export const POLICY_STATUSES: PolicyStatus[] = ['Active', 'Cancelled', 'Expired'];

/** Endorse and cancel are offered only for Active policies; the API still has the last word. */
export function canChange(p: Pick<PolicySummary, 'status'>): boolean {
  return p.status === 'Active';
}
