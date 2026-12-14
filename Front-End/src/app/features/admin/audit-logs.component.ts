import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AuditLogFilters, AuditLogItem, AuditLogsService } from '../../core/services/api/audit-logs.service';
import { parseApiError } from '../../core/utils/error-parser';
import { AppIconComponent } from '../../shared/components/app-icon.component';
import { PaginationComponent } from '../../shared/components/pagination.component';
import { TableSkeletonComponent } from '../../shared/components/table-skeleton.component';

@Component({
  selector: 'app-audit-logs',
  standalone: true,
  imports: [DatePipe, FormsModule, AppIconComponent, PaginationComponent, TableSkeletonComponent],
  template: `
    <div class="page-header">
      <div>
        <h1>Audit trail</h1>
        <p>Review who changed sensitive records, when they did it, and whether the operation succeeded.</p>
      </div>
      <button type="button" class="btn btn-secondary" (click)="load()" [disabled]="loading()">
        <app-icon name="refresh" [size]="15" /> Refresh
      </button>
    </div>

    @if (errorMsg()) { <div class="alert alert-danger">{{ errorMsg() }}</div> }

    <section class="card">
      <form class="toolbar audit-filters" (ngSubmit)="applyFilters()">
        <input name="action" [(ngModel)]="filters.action" placeholder="Action contains…" aria-label="Filter by action" />
        <input name="entityType" [(ngModel)]="filters.entityType" placeholder="Entity type…" aria-label="Filter by entity type" />
        <input name="actorId" [(ngModel)]="filters.actorId" placeholder="Actor ID" aria-label="Filter by actor ID" />
        <select name="outcome" [(ngModel)]="outcome" aria-label="Filter by result">
          <option value="all">All results</option>
          <option value="succeeded">Succeeded</option>
          <option value="failed">Failed</option>
        </select>
        <button type="submit" class="btn btn-primary btn-sm" [disabled]="loading()">Filter</button>
        <button type="button" class="btn btn-secondary btn-sm" (click)="clearFilters()">Clear</button>
      </form>

      @if (loading()) {
        <app-table-skeleton [rows]="7" [columns]="6" />
      } @else if (items().length === 0) {
        <div class="empty-state">
          <div class="empty-icon"><app-icon name="shield" [size]="22" /></div>
          <h3>No audit entries found</h3>
          <p>Try another filter or check back after the next recorded operation.</p>
        </div>
      } @else {
        <div class="table-wrap">
          <table class="data-table">
            <thead>
              <tr><th>Time (UTC)</th><th>Action</th><th>Entity</th><th>Actor</th><th>Result</th><th>Source</th></tr>
            </thead>
            <tbody>
              @for (entry of items(); track entry.id) {
                <tr>
                  <td class="tabular">{{ entry.occurredAt | date:'medium':'UTC' }}</td>
                  <td><strong>{{ entry.action }}</strong></td>
                  <td>
                    <div>{{ entry.entityType }}</div>
                    <code class="audit-id">{{ entry.entityId }}</code>
                  </td>
                  <td><code class="audit-id">{{ entry.actorId }}</code></td>
                  <td>
                    <span class="badge" [class.badge-success]="entry.succeeded" [class.badge-danger]="!entry.succeeded">
                      {{ entry.succeeded ? 'Succeeded' : 'Failed' }}
                    </span>
                    @if (entry.failureReason) {
                      <details class="audit-reason"><summary>Reason</summary><span>{{ entry.failureReason }}</span></details>
                    }
                  </td>
                  <td class="mono">{{ entry.ipAddress || '—' }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      }

      <app-pagination
        [page]="page()" [pageSize]="pageSize" [totalCount]="totalCount()"
        [totalPages]="totalPages()" [disabled]="loading()" (pageChange)="goToPage($event)"
      />
    </section>
  `,
  styles: [`
    .audit-filters { display:flex; flex-wrap:wrap; align-items:center; gap:8px; padding:14px; }
    .audit-filters input, .audit-filters select { min-width:150px; flex:1; }
    .audit-id { display:inline-block; max-width:210px; overflow:hidden; text-overflow:ellipsis; vertical-align:bottom; }
    .audit-reason { margin-top:5px; max-width:260px; color:var(--text-muted); font-size:12px; }
    .audit-reason summary { cursor:pointer; }
  `]
})
export class AuditLogsComponent implements OnInit {
  private readonly api = inject(AuditLogsService);
  readonly loading = signal(false);
  readonly errorMsg = signal('');
  readonly items = signal<AuditLogItem[]>([]);
  readonly page = signal(1);
  readonly totalCount = signal(0);
  readonly totalPages = signal(0);
  readonly pageSize = 20;
  readonly filters = { action: '', entityType: '', actorId: '' };
  outcome = 'all';

  ngOnInit(): void { this.load(); }

  load(): void {
    this.loading.set(true);
    this.errorMsg.set('');
    const query: AuditLogFilters = {
      pageNumber: this.page(),
      pageSize: this.pageSize,
      action: this.filters.action,
      entityType: this.filters.entityType,
      actorId: this.filters.actorId
    };
    if (this.outcome !== 'all') query.succeeded = this.outcome === 'succeeded';

    this.api.getPage(query).subscribe({
      next: (result) => {
        this.items.set(result.items);
        this.totalCount.set(result.totalCount);
        this.totalPages.set(result.totalPages);
        this.loading.set(false);
      },
      error: (error) => {
        this.errorMsg.set(parseApiError(error));
        this.loading.set(false);
      }
    });
  }

  applyFilters(): void { this.page.set(1); this.load(); }
  clearFilters(): void {
    this.filters.action = '';
    this.filters.entityType = '';
    this.filters.actorId = '';
    this.outcome = 'all';
    this.page.set(1);
    this.load();
  }
  goToPage(page: number): void { this.page.set(page); this.load(); }
}
