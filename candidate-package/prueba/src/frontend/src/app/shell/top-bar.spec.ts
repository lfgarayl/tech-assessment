import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AgentService } from '../core/agent.service';
import { TopBar } from './top-bar';

describe('Top bar', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ imports: [TopBar], providers: [provideRouter([])] });
  });

  async function render() {
    const fixture = TestBed.createComponent(TopBar);
    await fixture.whenStable();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  }

  async function setName(f: Awaited<ReturnType<typeof render>>, value: string) {
    const input = f.el.querySelector('#agent-name') as HTMLInputElement;
    input.value = value;
    (f.el.querySelector('form.agent') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await f.fixture.whenStable();
  }

  it('the brand links to the start page', async () => {
    const { el } = await render();
    expect(el.querySelector('a.brand')?.getAttribute('href')).toBe('/');
  });

  it('without a name, shows the name field and the Set button', async () => {
    const { el } = await render();
    expect(el.querySelector('#agent-name')).toBeTruthy();
    expect(el.querySelector('button.set-agent')?.textContent).toBe('Set');
    expect(el.querySelector('.acting')).toBeNull();
  });

  it('Set stores the name and shows it as a label', async () => {
    const f = await render();
    await setName(f, '  ana ');
    expect(TestBed.inject(AgentService).name()).toBe('ana');
    expect(f.el.querySelector('#agent-name')).toBeNull();
    expect(f.el.querySelector('.acting')?.textContent).toContain('Acting as ana');
  });

  it('a blank name keeps the field open and write actions disabled', async () => {
    const f = await render();
    await setName(f, '   ');
    expect(TestBed.inject(AgentService).canWrite()).toBe(false);
    expect(f.el.querySelector('#agent-name')).toBeTruthy();
  });

  it('Change opens the field with the current name; Cancel keeps it', async () => {
    TestBed.inject(AgentService).setName('ana');
    const { fixture, el } = await render();
    (el.querySelector('button.change-agent') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect((el.querySelector('#agent-name') as HTMLInputElement).value).toBe('ana');
    (el.querySelector('button.cancel-agent') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(el.querySelector('.acting')?.textContent).toContain('ana');
  });

  it('typing without pressing Set does not change the acting agent', async () => {
    TestBed.inject(AgentService).setName('ana');
    const { fixture, el } = await render();
    (el.querySelector('button.change-agent') as HTMLButtonElement).click();
    await fixture.whenStable();
    const input = el.querySelector('#agent-name') as HTMLInputElement;
    input.value = 'luis';
    input.dispatchEvent(new Event('input'));
    input.dispatchEvent(new Event('change'));
    expect(TestBed.inject(AgentService).name()).toBe('ana');
  });
});
