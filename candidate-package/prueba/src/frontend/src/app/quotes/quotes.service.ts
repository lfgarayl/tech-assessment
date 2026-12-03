import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import type { CreateQuoteRequest, PolicyDetail, Quote, QuotePage, QuoteStatus } from './quote.models';

export interface QuoteListQuery {
  status?: QuoteStatus | '';
  page: number;
  pageSize: number;
}

@Injectable({ providedIn: 'root' })
export class QuotesService {
  private readonly http = inject(HttpClient);

  create(body: CreateQuoteRequest): Observable<Quote> {
    return this.http.post<Quote>('/api/quotes', body);
  }

  get(quoteNumber: string): Observable<Quote> {
    return this.http.get<Quote>(`/api/quotes/${encodeURIComponent(quoteNumber)}`);
  }

  list(q: QuoteListQuery): Observable<QuotePage> {
    let params = new HttpParams().set('page', q.page).set('pageSize', q.pageSize);
    if (q.status) params = params.set('status', q.status);
    return this.http.get<QuotePage>('/api/quotes', { params });
  }

  approve(quoteNumber: string, reason: string): Observable<Quote> {
    return this.http.post<Quote>(`/api/quotes/${encodeURIComponent(quoteNumber)}/approve`, { reason });
  }

  reject(quoteNumber: string, reason: string): Observable<Quote> {
    return this.http.post<Quote>(`/api/quotes/${encodeURIComponent(quoteNumber)}/reject`, { reason });
  }

  /** Issues a policy from the quote (POST /api/policies). */
  issue(quoteNumber: string): Observable<PolicyDetail> {
    return this.http.post<PolicyDetail>('/api/policies', { quoteNumber });
  }
}
