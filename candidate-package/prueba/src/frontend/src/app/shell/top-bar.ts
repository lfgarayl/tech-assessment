import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AgentService } from '../core/agent.service';

@Component({
  selector: 'app-top-bar',
  imports: [RouterLink, RouterLinkActive],
  template: `
    <header class="bar">
      <strong class="brand">Northgate Cover</strong>
      <nav aria-label="Main">
        <a routerLink="/quotes/new" routerLinkActive="active">New quote</a>
        <a routerLink="/quotes" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }">Quotes</a>
        <a routerLink="/policies" routerLinkActive="active">Policies</a>
      </nav>
      <label class="agent">
        Agent name
        <input
          type="text"
          maxlength="100"
          autocomplete="off"
          [value]="agent.name()"
          (change)="agent.setName($any($event.target).value)"
          placeholder="e.g. ana"
        />
      </label>
    </header>
  `,
  styles: `
    .bar { display: flex; gap: 1.5rem; align-items: center; padding: .75rem 1rem; background: #12304f; color: #fff; }
    nav { display: flex; gap: 1rem; flex: 1; }
    a { color: #cfe3f7; text-decoration: none; }
    a.active { color: #fff; text-decoration: underline; }
    .agent { display: flex; gap: .5rem; align-items: center; font-size: .9rem; }
  `,
})
export class TopBar {
  protected readonly agent = inject(AgentService);
}
