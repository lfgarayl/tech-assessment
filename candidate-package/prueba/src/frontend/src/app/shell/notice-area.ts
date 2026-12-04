import { Component, inject } from '@angular/core';
import { NoticeService } from '../core/notice.service';

@Component({
  selector: 'app-notice-area',
  template: `
    @if (notices.notice(); as n) {
      <div class="notice" [class.error]="n.kind === 'error'" [attr.role]="n.kind === 'error' ? 'alert' : 'status'">
        <span>
          {{ n.message }}
          @if (n.reference) { <small>Reference: {{ n.reference }}</small> }
        </span>
        <button type="button" (click)="notices.dismiss()" aria-label="Dismiss">&times;</button>
      </div>
    }
  `,
  styles: `
    /* Sticky so the notice stays visible when the action that caused it is further down the page
       (for example the cancellation form at the bottom of the policy detail). */
    :host { display: block; position: sticky; top: 0; z-index: 10; }
    .notice { display: flex; justify-content: space-between; gap: 1rem; padding: .75rem 1rem; background: #e8f1fb; border-bottom: 2px solid #3b7bbf; }
    .notice.error { background: #fdecea; border-color: #c0392b; }
    small { display: block; opacity: .8; }
    button { background: none; border: 0; font-size: 1.25rem; cursor: pointer; }
  `,
})
export class NoticeArea {
  protected readonly notices = inject(NoticeService);
}
