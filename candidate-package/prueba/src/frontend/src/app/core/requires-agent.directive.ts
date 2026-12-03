import { Directive, inject } from '@angular/core';
import { AgentService } from './agent.service';

/** Disables a write button until the agent name is set. */
@Directive({
  selector: '[appRequiresAgent]',
  host: {
    '[attr.disabled]': 'agent.canWrite() ? null : ""',
    '[attr.title]': 'agent.canWrite() ? null : "Enter your agent name in the top bar first"',
  },
})
export class RequiresAgentDirective {
  protected readonly agent = inject(AgentService);
}
