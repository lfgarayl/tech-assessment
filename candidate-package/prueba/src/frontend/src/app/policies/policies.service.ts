import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import type {
  CancellationRequest, EndorsementRequest, PolicyDetail, PolicyPage, PolicyStatus,
} from './policy.models';

export interface PolicySearchQuery {
  query: string;
  status: PolicyStatus | '';
  page: number;
  pageSize: number;
}

@Injectable({ providedIn: 'root' })
export class PoliciesService {
  private readonly http = inject(HttpClient);

  search(q: PolicySearchQuery): Observable<PolicyPage> {
    let params = new HttpParams().set('page', q.page).set('pageSize', q.pageSize);
    if (q.query.trim()) params = params.set('query', q.query.trim());
    if (q.status) params = params.set('status', q.status);
    return this.http.get<PolicyPage>('/api/policies', { params });
  }

  get(policyNumber: string): Observable<PolicyDetail> {
    return this.http.get<PolicyDetail>(this.url(policyNumber));
  }

  endorse(policyNumber: string, body: EndorsementRequest): Observable<PolicyDetail> {
    return this.http.post<PolicyDetail>(`${this.url(policyNumber)}/endorsements`, body);
  }

  cancel(policyNumber: string, body: CancellationRequest): Observable<PolicyDetail> {
    return this.http.post<PolicyDetail>(`${this.url(policyNumber)}/cancellation`, body);
  }

  private url(policyNumber: string): string {
    return `/api/policies/${encodeURIComponent(policyNumber)}`;
  }
}
