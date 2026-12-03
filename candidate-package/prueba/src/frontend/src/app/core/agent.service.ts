import { computed, Injectable, signal } from '@angular/core';

const STORAGE_KEY = 'northgate.agentName';

@Injectable({ providedIn: 'root' })
export class AgentService {
  private readonly _name = signal(this.read());
  readonly name = this._name.asReadonly();
  /** Write actions are enabled only when a name is set. */
  readonly canWrite = computed(() => this._name().trim().length > 0);

  setName(value: string): void {
    const name = value.trim();
    this._name.set(name);
    try {
      if (name) localStorage.setItem(STORAGE_KEY, name);
      else localStorage.removeItem(STORAGE_KEY);
    } catch {
      /* storage unavailable: keep the name in memory only */
    }
  }

  private read(): string {
    try {
      return localStorage.getItem(STORAGE_KEY)?.trim() ?? '';
    } catch {
      return '';
    }
  }
}
