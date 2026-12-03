import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { NoticeService } from './notice.service';
import { parseApiError } from './api-error';

describe('NoticeService', () => {
  it('shows an API error as a notice with its reference and can dismiss it', () => {
    const s = TestBed.inject(NoticeService);
    s.showError(parseApiError(new HttpErrorResponse({
      status: 500,
      error: { type: 'x', title: 't', status: 500, detail: 'd', code: 'INTERNAL_ERROR', traceId: 'abc123' },
    })));
    expect(s.notice()?.reference).toBe('abc123');
    s.dismiss();
    expect(s.notice()).toBeNull();
  });
});
