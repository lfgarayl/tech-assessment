import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';
import { routes } from './app.routes';
import { NoticeService } from './core/notice.service';

describe('App shell', () => {
  beforeEach(async () => {
    localStorage.clear();
    await TestBed.configureTestingModule({ imports: [App], providers: [provideRouter(routes)] }).compileComponents();
  });

  it('shows navigation, the agent name field and a visible notice', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelectorAll('nav a').length).toBe(3);
    expect(el.querySelector('input')).toBeTruthy();
    expect(el.querySelector('[role=alert]')).toBeNull();

    TestBed.inject(NoticeService).showError({
      kind: 'server', status: 500, code: 'INTERNAL_ERROR', detail: '', traceId: 'abc123', fieldErrors: {},
    });
    await fixture.whenStable();
    fixture.detectChanges();
    expect(el.querySelector('[role=alert]')?.textContent).toContain('abc123');
  });
});
