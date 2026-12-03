import { Component, input } from '@angular/core';

/** Route placeholder; the feature pages arrive in task groups 10 and 11. */
@Component({
  selector: 'app-placeholder',
  template: `<h1>{{ title() }}</h1><p>Coming soon.</p>`,
})
export class Placeholder {
  readonly title = input('');
}
