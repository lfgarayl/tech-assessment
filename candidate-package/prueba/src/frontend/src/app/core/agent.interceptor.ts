import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { AgentService } from './agent.service';

const READ_METHODS = new Set(['GET', 'HEAD', 'OPTIONS']);

/** Adds X-Agent-Name to write requests only (premium-ledger: Acting agent on every write). */
export const agentInterceptor: HttpInterceptorFn = (req, next) => {
  const name = inject(AgentService).name();
  if (READ_METHODS.has(req.method) || !name) return next(req);
  return next(req.clone({ setHeaders: { 'X-Agent-Name': name } }));
};
