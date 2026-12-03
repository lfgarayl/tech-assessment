import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import type { ReferenceData } from './quote.models';

@Injectable({ providedIn: 'root' })
export class ReferenceService {
  private readonly http = inject(HttpClient);

  get(): Observable<ReferenceData> {
    return this.http.get<ReferenceData>('/api/reference');
  }
}
