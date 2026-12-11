import { DecimalPipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, forkJoin, of } from 'rxjs';
import { moduleRoutes, navigationCatalogue } from '../../core/layout/navigation-catalogue';
import { IconComponent } from '../../shared/ui/icon.component';
import { ApiClient } from '../../core/api/api-client.service';
import type { NavigationItem } from '../../core/layout/navigation-catalogue';

const salesLists: Readonly<Record<string, string>> = {
  M04: '/m04/enquiries',
  M05: '/m05/quotations',
  M06: '/m06/orders',
};

type ModuleCount = number | 'loading' | 'unavailable';
const workspaceDestinations = [
  ...moduleRoutes.filter(item => item.module !== 'M15'),
  ...navigationCatalogue.filter(group => ['Masters', 'Organization'].includes(group.label))
    .flatMap(group => group.items.filter(item => item.path)),
];

@Component({
  selector: 'app-home-page',
  imports: [RouterLink, IconComponent, DecimalPipe],
  template: `
    <main class="page-container">
      <header class="page-header"><h1>Dashboard</h1></header>
      @if (loading()) {
        <p class="notice notice-info" role="status">Loading workspace access…</p>
      } @else if (error()) {
        <p class="notice notice-error" role="alert">{{ error() }}</p>
        <button type="button" class="crystal-secondary" (click)="loadDashboard()">Retry</button>
      } @else {
        @if (route.snapshot.queryParamMap.get('access') === 'denied') {
          <p class="notice notice-warning" role="status">Your current workspace or role does not allow access to that screen.</p>
        } @else if (route.snapshot.queryParamMap.get('access') === 'unavailable') {
          <p class="notice notice-warning" role="status">Access could not be verified. Try opening the screen again from the menu.</p>
        }
        <div class="destinations">
          @if (platform()) {
            <section class="crystal-surface">
              <app-icon name="building" />
              <h2>Platform administration</h2>
              <p>Provision companies and manage licences and entitlements.</p>
              <div class="links"><a class="crystal-button" routerLink="/setup/platform">View tenants</a>
                <a class="crystal-secondary" routerLink="/setup/plans">Plans &amp; modules</a></div>
            </section>
          }
          @if (dashboardAvailable()) {
            <section class="crystal-surface">
              <app-icon name="dashboard" />
              <h2>Operations dashboard</h2>
              <p>Review posted activity, delivery status and work that needs attention.</p>
              <a class="crystal-button" routerLink="/m15/dashboard">Open operations dashboard</a>
            </section>
          }
        </div>
        @if (destinations().length) {
          <h2 id="workspace-modules" class="workspace-heading">Company workspace</h2>
          <div class="destinations" aria-labelledby="workspace-modules">
            @for (item of destinations(); track item.path) {
              <a class="workspace-card crystal-surface" [routerLink]="item.path">
                <app-icon [name]="item.icon ?? 'file'" />
                <span class="card-copy">
                  <strong>{{ item.label }}</strong>
                  @let count = counts()[item.module ?? ''];
                  @if (count !== undefined) {
                    @if (count === 'loading') { <small>Loading records…</small> }
                    @else if (count === 'unavailable') { <small>Record count unavailable</small> }
                    @else if (count === 0) { <small>No records yet</small> }
                    @else { <small>{{ count | number }} {{ count === 1 ? 'record' : 'records' }}</small> }
                  }
                </span>
                <app-icon name="arrow" />
              </a>
            }
          </div>
        } @else if (!platform() && !dashboardAvailable()) {
          <section class="crystal-surface">
            <h2>Company workspace</h2>
            <p>No modules are available for this account. Ask your administrator to review your licence and role.</p>
          </section>
        }
      }
    </main>
  `,
  styles: `
    .destinations { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 22rem), 1fr)); gap: var(--space-4); }
    section { display: grid; justify-items: start; align-content: start; gap: var(--space-3); padding: var(--space-6); }
    section > app-icon { color: var(--brand); inline-size: var(--icon-size-lg); block-size: var(--icon-size-lg); }
    section p { color: var(--text-secondary); margin-block-end: var(--space-2); }
    .links { display: flex; gap: var(--space-2); flex-wrap: wrap; }
    .workspace-heading { margin-block: var(--space-5) var(--space-3); }
    .workspace-card { display: flex; align-items: center; gap: var(--space-3); min-block-size: 4.5rem;
      padding: var(--space-4); color: inherit; text-decoration: none; }
    .workspace-card:hover strong { text-decoration: underline; }
    .workspace-card > app-icon { color: var(--brand); }
    .card-copy { flex: 1; display: grid; gap: var(--space-1); }
    .card-copy small { color: var(--text-secondary); }
  `,
})
export class HomePage implements OnInit {
  private readonly api = inject(ApiClient);
  readonly route = inject(ActivatedRoute);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly dashboardAvailable = signal(false);
  readonly platform = signal(false);
  readonly destinations = signal<NavigationItem[]>([]);
  readonly counts = signal<Partial<Record<string, ModuleCount>>>({});

  ngOnInit(): void {
    this.loadDashboard();
  }

  loadDashboard(): void {
    this.loading.set(true);
    this.error.set('');
    forkJoin({
      access: this.api.get<{ modules: string[]; permissions: string[] }>('/m02/context'),
      session: this.api.get<{ platform: boolean; admin: boolean }>('auth/session')
        .pipe(catchError(() => of({ platform: false, admin: false }))),
    }).subscribe({
      next: ({ access: { modules, permissions }, session }) => {
        this.platform.set(session.platform);
        this.dashboardAvailable.set(modules.includes('M15') && permissions.includes('m15.dashboard.view'));
        const destinations = workspaceDestinations.filter(item =>
          item.module && modules.includes(item.module) &&
          (!item.permission || permissions.includes(item.permission)) &&
          (!item.tenantAdminOnly || session.admin));
        this.destinations.set(destinations);
        const summaries = Object.entries(salesLists)
          .filter(([module]) => destinations.some(item => item.module === module));
        this.counts.set(Object.fromEntries(summaries.map(([module]) => [module, 'loading'])));
        for (const [module, path] of summaries) {
          this.api.get<{ total: number }>(`${path}?page=1&pageSize=1`).subscribe({
            next: ({ total }) => this.counts.update(counts => ({ ...counts, [module]: total ?? 'unavailable' })),
            error: () => this.counts.update(counts => ({ ...counts, [module]: 'unavailable' })),
          });
        }
        this.loading.set(false);
      },
      error: () => {
        this.error.set('Workspace access could not be loaded.');
        this.loading.set(false);
      },
    });
  }
}
