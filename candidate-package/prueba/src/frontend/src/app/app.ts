import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { NoticeArea } from './shell/notice-area';
import { TopBar } from './shell/top-bar';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, TopBar, NoticeArea],
  template: `
    <app-top-bar />
    <app-notice-area />
    <main><router-outlet /></main>
  `,
  styles: `main { padding: 1rem; max-width: 70rem; margin: 0 auto; }`,
})
export class App {}
