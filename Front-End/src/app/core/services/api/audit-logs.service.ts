import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { PagedResult } from '../../models/api.models';

export interface AuditLogItem {
  id: number;
  actorId: string;
  action: string;
  entityType: string;
  entityId: string;
  ipAddress: string | null;
  succeeded: boolean;
  failureReason: string | null;
  occurredAt: string;
}

export interface AuditLogFilters {
  pageNumber: number;
  pageSize: number;
  actorId?: string;
  action?: string;
  entityType?: string;
  entityId?: string;
  succeeded?: boolean;
  fromUtc?: string;
  toUtc?: string;
}

@Injectable({ providedIn: 'root' })
export class AuditLogsService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/admin/audit-logs`;

  getPage(filters: AuditLogFilters): Observable<PagedResult<AuditLogItem>> {
    let params = new HttpParams()
      .set('pageNumber', String(filters.pageNumber))
      .set('pageSize', String(filters.pageSize));

    for (const key of ['actorId', 'action', 'entityType', 'entityId', 'fromUtc', 'toUtc'] as const) {
      const value = filters[key]?.trim();
      if (value) params = params.set(key, value);
    }
    if (filters.succeeded !== undefined) params = params.set('succeeded', String(filters.succeeded));

    return this.http.get<PagedResult<AuditLogItem>>(this.baseUrl, { params });
  }
}
