import { Injectable, signal } from '@angular/core';
import type { ApiError } from './api-error';
import { errorMessageFor, NoticeContent } from './error-messages';

export interface Notice extends NoticeContent {
  kind: 'error' | 'info';
}

@Injectable({ providedIn: 'root' })
export class NoticeService {
  private readonly _notice = signal<Notice | null>(null);
  readonly notice = this._notice.asReadonly();

  showError(error: ApiError): void {
    this._notice.set({ kind: 'error', ...errorMessageFor(error) });
  }

  showInfo(message: string): void {
    this._notice.set({ kind: 'info', message });
  }

  dismiss(): void {
    this._notice.set(null);
  }
}
