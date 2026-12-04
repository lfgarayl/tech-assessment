import { Component, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AgentService } from '../core/agent.service';

@Component({
  selector: 'app-top-bar',
  imports: [RouterLink, RouterLinkActive],
  template: `
    <header class="bar">
      <a class="brand" routerLink="/" title="Go to the start page">Northgate Cover</a>
      <nav aria-label="Main">
        <a routerLink="/quotes/new" routerLinkActive="active">New quote</a>
        <a routerLink="/quotes" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }">Quotes</a>
        <a routerLink="/policies" routerLinkActive="active">Policies</a>
      </nav>
      @if (editing()) {
        <form class="agent" (submit)="$event.preventDefault(); use(nameInput.value)">
          <label for="agent-name">Agent name</label>
          <input
            id="agent-name"
            #nameInput
            type="text"
            maxlength="100"
            autocomplete="off"
            [value]="agent.name()"
            placeholder="e.g. ana"
          />
          <button type="submit" class="set-agent">Set</button>
          @if (agent.canWrite()) {
            <button type="button" class="cancel-agent" (click)="editing.set(false)">Cancel</button>
          }
        </form>
      } @else {
        <div class="agent">
          <span class="acting" role="status">Acting as <strong>{{ agent.name() }}</strong></span>
          <button type="button" class="change-agent" (click)="editing.set(true)">Change</button>
        </div>
      }
    </header>
  `,
  styles: `
    .bar { display: flex; gap: 1.5rem; align-items: center; padding: .75rem 1rem; background: #12304f; color: #fff; }
    .brand { color: #fff; font-weight: bold; text-decoration: none; }
    nav { display: flex; gap: 1rem; flex: 1; }
    nav a { color: #cfe3f7; text-decoration: none; }
    nav a.active { color: #fff; text-decoration: underline; }
    .agent { display: flex; gap: .5rem; align-items: center; font-size: .9rem; }
    .acting strong { background: #fff; color: #12304f; padding: .1rem .5rem; border-radius: .75rem; }
  `,
})
export class TopBar {
  protected readonly agent = inject(AgentService);
  /** The name field shows until a name is set; then a label shows who the agent is acting as. */
  protected readonly editing = signal(!this.agent.canWrite());

  protected use(value: string): void {
    this.agent.setName(value);
    this.editing.set(!this.agent.canWrite());
  }
}
