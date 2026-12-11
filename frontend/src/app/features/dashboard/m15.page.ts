import { CommonModule } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { moduleRoutes } from '../../core/layout/navigation-catalogue';
import { IconComponent } from '../../shared/ui/icon.component';
import { ApiClient } from '../../core/api/api-client.service';

@Component({
  selector: 'app-m15-page',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, IconComponent],
  template: `
    <main class="page-container">
      <header class="page-header">
        <div class="page-title">
          <h1>Operations dashboard</h1>
          <p class="text-secondary">Sales, delivery and billing activity for the selected period.</p>
        </div>
        <form class="period" (ngSubmit)="load()">
          <label>From<input type="date" name="from" [(ngModel)]="from" [max]="to" required></label>
          <label>To<input type="date" name="to" [(ngModel)]="to" [min]="from" required></label>
          <button class="crystal-secondary" type="submit" [disabled]="loading() || !from || !to || from > to"><app-icon name="refresh" /> Apply dates</button>
        </form>
      </header>
      @if (error()) { <p class="notice notice-error" role="alert">{{ error() }}</p> }
      @if (loading()) { <p role="status" class="notice notice-info">Loading dashboard…</p> }
      @if (data(); as d) {
        <section class="overview" aria-labelledby="overview-heading">
          <header>
            <h2 id="overview-heading">Period overview</h2>
            <small>Updated {{ d.lastRefreshedAt | date:'mediumTime' }}</small>
          </header>
          <div class="metrics">
            <div class="metric crystal-surface"><app-icon name="orders" /><span>Sales orders</span><strong>{{ d.sales.orders | number }}</strong><small>{{ d.sales.orderValue | currency:'INR':'symbol':'1.0-0' }}</small></div>
            <div class="metric crystal-surface"><app-icon name="file" /><span>Posted invoices</span><strong>{{ d.invoices.postedValue | currency:'INR':'symbol':'1.0-0' }}</strong><small>{{ d.invoices.postedCount | number }} invoices</small></div>
            <div class="metric crystal-surface"><app-icon name="wallet" /><span>Outstanding estimate</span><strong>{{ d.invoices.outstandingEstimate | currency:'INR':'symbol':'1.0-0' }}</strong><small>After posted allocations</small></div>
            <div class="metric crystal-surface"><app-icon name="truck" /><span>Trips in period</span><strong>{{ d.operations.trips | number }}</strong><small>{{ d.operations.deliveredQuantity | number }} delivered · {{ d.operations.plannedQuantity | number }} planned</small></div>
            <div class="metric crystal-surface"><app-icon name="clipboard" /><span>Unbilled challans</span><strong>{{ d.operations.unbilledChallans | number }}</strong><small>Awaiting an invoice reference</small></div>
            @if (d.expenses.costVisible) {
              <div class="metric crystal-surface"><app-icon name="wallet" /><span>Posted expenses</span><strong>{{ d.expenses.postedValue | currency:'INR':'symbol':'1.0-0' }}</strong><small>Posted expense entries</small></div>
            }
          </div>
        </section>
        <div class="dashboard-detail">
          <section class="crystal-surface detail-panel">
            <h2>Needs attention</h2>
            @for (queue of queues; track queue.key) {
              <div class="queue">
                @if (queueAccess().has(queue.path)) {
                  <a [routerLink]="queue.path">{{ queue.label }}</a>
                } @else {
                  <span>{{ queue.label }}</span>
                }
                <strong>{{ d.attention[queue.key] | number }}</strong>
              </div>
            }
          </section>
          <section class="crystal-surface detail-panel">
            <h2>Trips by status</h2>
            @for (item of tripStatuses(d); track item.name) {
              <div class="chart-row">
                <div><span>{{ item.name }}</span><strong>{{ item.count | number }}</strong></div>
                <meter [value]="item.count" [max]="d.operations.trips || 1" [attr.aria-label]="item.name + ' trips'"></meter>
              </div>
            } @empty {
              <p class="text-secondary">No trips found in this period.</p>
            }
          </section>
        </div>
        @if (d.unavailable.length) {
          <details class="data-notes">
            <summary>Data coverage</summary>
            <ul>@for (item of d.unavailable; track item) { <li>{{ item }}</li> }</ul>
          </details>
        }
      }
      <section class="crystal-surface detail-panel" aria-labelledby="owner-briefing">
        <h2 id="owner-briefing">Owner daily briefing</h2>
        @if (briefing(); as daily) {
          <p>{{ daily.date }} · {{ daily.timeZone }} · Assigned branches</p>
          @for (tile of daily.tiles; track tile.title) {
            <details>
              <summary>{{ tile.title }} · {{ tile.count ?? tile.state }}</summary>
              @if (tile.records.length) {
                <ul>
                  @for (record of tile.records; track record.id) {
                    <li><a [routerLink]="record.path" [queryParams]="{ record: record.recordId }">{{ record.label }}</a> · {{ record.status }}</li>
                  }
                </ul>
                @if (tile.count !== null && tile.count > tile.records.length) {
                  <p>Showing {{ tile.records.length }} of {{ tile.count }} records.</p>
                }
              } @else {
                <p>{{ tile.count === 0 ? 'No matching source records.' : tile.state }}</p>
              }
            </details>
          }
        } @else {
          <p role="status">{{ briefingUnavailable() ? 'Daily briefing is unavailable.' : 'Loading daily briefing…' }}</p>
        }
      </section>
    </main>
  `,
  styleUrl: './m15.page.scss',
})
export class M15Page implements OnInit {
  private readonly api = inject(ApiClient);
  readonly data = signal<DashboardData | null>(null);
  readonly loading = signal(false);
  readonly briefing = signal<DailyBriefing | null>(null);
  readonly briefingUnavailable = signal(false);
  readonly queueAccess = signal<ReadonlySet<string>>(new Set());
  readonly queues = [
    { key: 'pendingApprovals', label: 'Pending approvals', path: '/m02/approvals' },
    { key: 'pendingInvoicePost', label: 'Invoices pending posting', path: '/m10/invoices' },
    { key: 'receiptsToAllocate', label: 'Draft receipts to allocate', path: '/m11/receipts' },
  ] as const;
  readonly error = signal('');
  from = new Date(Date.UTC(new Date().getUTCFullYear(), new Date().getUTCMonth(), 1)).toISOString().slice(0, 10);
  to = new Date().toISOString().slice(0, 10);

  ngOnInit(): void {
    this.load();
    this.api.get<DailyBriefing>('/m15/briefing').subscribe({
      next: result => this.briefing.set(result),
      error: () => this.briefingUnavailable.set(true),
    });
    this.api.get<{ modules: string[]; permissions: string[] }>('/m02/context').subscribe({
      next: (context) => {
        const modules = new Set(context.modules);
        const permissions = new Set(context.permissions);
        const available = moduleRoutes.flatMap(({ module, permission, path }) =>
          path && module && modules.has(module) && (!permission || permissions.has(permission)) ? [path] : []);
        if (modules.has('M02') && permissions.has('approvals.view')) available.push('/m02/approvals');
        this.queueAccess.set(new Set(available));
      },
      error: () => this.queueAccess.set(new Set()),
    });
  }
  load(): void {
    if (!this.from || !this.to || this.from > this.to || this.loading()) return;
    this.loading.set(true);
    this.error.set('');
    this.api.get<DashboardData>(`/m15/home?from=${this.from}&to=${this.to}`).subscribe({
      next: (result) => { this.data.set(result); this.loading.set(false); },
      error: () => {
        this.data.set(null);
        this.loading.set(false);
        this.error.set('Dashboard data is unavailable. Check access or try again.');
      },
    });
  }
  tripStatuses(data: DashboardData): Array<{ name: string; count: number }> {
    return Object.entries(data.operations.byStatus).map(([name, count]) => ({ name, count }));
  }
}

interface DashboardData {
  lastRefreshedAt: string;
  sales: { orders: number; orderValue: number };
  invoices: { postedCount: number; postedValue: number; outstandingEstimate: number };
  operations: {
    trips: number;
    deliveredQuantity: number;
    plannedQuantity: number;
    unbilledChallans: number;
    byStatus: Record<string, number>;
  };
  expenses: { costVisible: boolean; postedValue: number | null };
  attention: { pendingApprovals: number; pendingInvoicePost: number; receiptsToAllocate: number };
  unavailable: string[];
}

interface DailyBriefing {
  date: string;
  timeZone: string;
  tiles: {
    title: string;
    count: number | null;
    state: string;
    records: { id: string; recordId: string; label: string; status: string; path: string }[];
  }[];
}
