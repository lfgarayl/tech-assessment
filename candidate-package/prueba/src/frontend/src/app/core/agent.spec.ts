import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { AgentService } from './agent.service';
import { agentInterceptor } from './agent.interceptor';
import { RequiresAgentDirective } from './requires-agent.directive';

describe('agent name', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([agentInterceptor])), provideHttpClientTesting()],
    });
  });

  it('Writes carry the header', () => {
    TestBed.inject(AgentService).setName('  ana ');
    const http = TestBed.inject(HttpClient);
    const ctl = TestBed.inject(HttpTestingController);
    for (const m of ['POST', 'PUT', 'PATCH', 'DELETE']) {
      http.request(m, '/api/x', { body: {} }).subscribe();
      const req = ctl.expectOne('/api/x');
      expect(req.request.headers.get('X-Agent-Name'), m).toBe('ana');
      req.flush({});
    }
  });

  it('Reads work without the header', () => {
    TestBed.inject(AgentService).setName('ana');
    const http = TestBed.inject(HttpClient);
    const ctl = TestBed.inject(HttpTestingController);
    http.get('/api/policies/NGC-1').subscribe();
    const req = ctl.expectOne('/api/policies/NGC-1');
    expect(req.request.headers.has('X-Agent-Name')).toBe(false);
    req.flush({});
  });

  it('a write without a name is sent without the header (the API answers AGENT_REQUIRED)', () => {
    const http = TestBed.inject(HttpClient);
    const ctl = TestBed.inject(HttpTestingController);
    http.post('/api/quotes', {}).subscribe();
    const req = ctl.expectOne('/api/quotes');
    expect(req.request.headers.has('X-Agent-Name')).toBe(false);
    req.flush({});
  });

  it('keeps the name in localStorage', () => {
    TestBed.inject(AgentService).setName('ana');
    expect(localStorage.getItem('northgate.agentName')).toBe('ana');
    expect(TestBed.inject(AgentService).name()).toBe('ana');
  });

  it('a blank name counts as not set', () => {
    const a = TestBed.inject(AgentService);
    a.setName('   ');
    expect(a.canWrite()).toBe(false);
  });
});

@Component({
  imports: [RequiresAgentDirective],
  template: `<button appRequiresAgent>Issue</button>`,
})
class HostComponent {}

describe('Write buttons are disabled until a name is set', () => {
  beforeEach(() => localStorage.clear());

  it('disables the button without a name and enables it once a name is set', async () => {
    const fixture = TestBed.createComponent(HostComponent);
    const btn = fixture.nativeElement.querySelector('button') as HTMLButtonElement;
    await fixture.whenStable();
    expect(btn.disabled).toBe(true);
    TestBed.inject(AgentService).setName('ana');
    await fixture.whenStable();
    expect(btn.disabled).toBe(false);
  });
});
