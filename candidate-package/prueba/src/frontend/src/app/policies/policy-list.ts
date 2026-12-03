import { DecimalPipe } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { isApiError } from '../core/api-error';
import { NoticeService } from '../core/notice.service';
import { POLICY_STATUSES, PolicyPage, PolicyStatus } from './policy.models';
import { PoliciesService } from './policies.service';

@Component({
  selector: 'app-policy-list',
  imports: [RouterLink, DecimalPipe, FormsModule],
  template: `
    <h1>Policies</h1>
    <form class="filters" (submit)="$event.preventDefault(); search()">
      <label>Policy number or business name
        <input class="query" name="query" type="search" maxlength="200" [(ngModel)]="queryText" />
      </label>
      <label>Status
        <select class="status-filter" [value]="status()" (change)="setStatus($any($event.target).value)">
          <option value="">All</option>
          @for (s of statuses; track s) { <option [value]="s">{{ s }}</option> }
        </select>
      </label>
      <button type="submit" class="search">Search</button>
    </form>
    @if (data(); as d) {
      @if (d.items.length === 0) {
        <p class="empty">No policies found.</p>
      } @else {
        <table>
          <thead><tr><th>Policy</th><th>Business</th><th>Type</th><th>Status</th><th>Term</th><th>Insured value</th><th>Premium in force</th></tr></thead>
          <tbody>
            @for (p of d.items; track p.policyNumber) {
              <tr>
                <td><a [routerLink]="['/policies', p.policyNumber]">{{ p.policyNumber }}</a></td>
                <td>{{ p.businessName }}</td>
                <td>{{ p.businessType }}</td>
                <td>{{ p.status }}</td>
                <td>{{ p.termStart }} to {{ p.termEnd }}</td>
                <td>{{ p.currentInsuredValue | number: '1.2-2' }}</td>
                <td>{{ p.premiumInForce | number: '1.2-2' }}</td>
              </tr>
            }
          </tbody>
        </table>
      }
      <nav class="pg_xr" aria-label="Pagination">
        <button type="button" class="prev" [disabled]="d.page <= 1" (click)="go(d.page - 1)">Previous</button>
        <span>Page {{ d.page }} of {{ d.totalPages || 1 }} ({{ d.totalCount }} policies)</span>
        <button type="button" class="next" [disabled]="d.page >= d.totalPages" (click)="go(d.page + 1)">Next</button>
      </nav>
    }
  `,
  styles: `.filters { display: flex; gap: 1rem; align-items: end; } label { display: grid; gap: .25rem; } table { border-collapse: collapse; margin: 1rem 0; } th, td { padding: .25rem .75rem; text-align: left; border-bottom: 1px solid #ddd; } .pager { display: flex; gap: 1rem; align-items: center; }`,
})
export class PolicyList implements OnInit {
  private readonly policies = inject(PoliciesService);
  private readonly notices = inject(NoticeService);

  protected readonly statuses = POLICY_STATUSES;
  protected queryText = '';
  protected readonly appliedQuery = signal('');
  protected readonly status = signal<PolicyStatus | ''>('');
  protected readonly page = signal(1);
  protected readonly pageSize = 20;
  protected readonly data = signal<PolicyPage | null>(null);

  ngOnInit(): void {
    this.load();
  }

  protected search(): void {
    this.appliedQuery.set(this.queryText);
    this.page.set(1);
    this.load();
  }

  protected setStatus(value: PolicyStatus | ''): void {
    this.status.set(value);
    this.appliedQuery.set(this.queryText);
    this.page.set(1);
    this.load();
  }

  protected go(page: number): void {
    this.page.set(page);
    this.load();
  }

  private load(): void {
    this.policies
      .search({ query: this.appliedQuery(), status: this.status(), page: this.page(), pageSize: this.pageSize })
      .subscribe({
        next: (d) => this.data.set(d),
        error: (e: unknown) => isApiError(e) && this.notices.showError(e),
      });
  }
}
