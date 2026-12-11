import { Component, computed, inject, input, OnInit, output, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink } from '@angular/router';
import { AuthSessionService } from '../../auth/auth-session.service';
import { ApiClient } from '../../api/api-client.service';
import { IconComponent } from '../../../shared/ui/icon.component';

interface HeaderContext {
  tenantName: string;
  displayName: string;
  email: string;
  scopeTypes: string[];
  modules: string[];
}

interface HeaderNotification {
  notificationId: string;
  kind: string;
  payload: string;
  createdAt: string;
  readAt: string | null;
}

@Component({
  selector: 'app-header',
  imports: [CommonModule, RouterLink, IconComponent],
  template: `
    <header class="toolbar" (keydown.escape)="closePanel($event)">
      <button type="button" class="crystal-icon-button mobile-menu-toggle" id="workspace-menu-button"
        aria-label="Open navigation" aria-controls="workspace-sidebar" [attr.aria-expanded]="mobileOpen()"
        (click)="openNavigation.emit()"><app-icon name="menu" /></button>

      <nav class="breadcrumbs" aria-label="Breadcrumb">
        @if (currentPage() === 'Dashboard') {
          <span aria-current="page">Dashboard</span>
        } @else {
          <a routerLink="/">Dashboard</a><app-icon name="chevron" />
          <span aria-current="page">{{ currentPage() }}</span>
        }
      </nav>

      <div class="toolbar-right">
        <div class="context">
          <app-icon name="building" />
          <div>
            <strong>{{ currentTenant() }}</strong>
            @if (currentBranch()) { <small>{{ currentBranch() }}</small> }
          </div>
        </div>

        <button type="button" class="crystal-icon-button notification-button"
          aria-label="Notifications" [attr.aria-expanded]="panel() === 'notifications'"
          aria-controls="toolbar-notifications" (click)="togglePanel('notifications', $event)">
          <app-icon name="bell" />
          @if (unreadCount()) { <span class="unread-dot"></span><span class="sr-only">{{ unreadCount() }} unread</span> }
        </button>
        <section id="toolbar-notifications" [hidden]="panel() !== 'notifications'" class="dropdown crystal-surface" aria-label="Notifications">
          <div class="dropdown-head">
            <h2>Notifications</h2>
            @if (unreadCount()) {
              <button type="button" class="text-action" (click)="markAllRead()">Mark all read</button>
            }
          </div>
          @for (notification of notifications(); track notification.notificationId) {
            @if (notification.readAt) {
              <div class="dropdown-row"><strong>{{ notification.kind }}</strong><small>{{ notification.createdAt | date:'short' }}</small></div>
            } @else {
              <button type="button" class="dropdown-row unread" (click)="markNotificationRead(notification)"
                [attr.aria-label]="'Mark ' + notification.kind + ' as read'">
                <strong>{{ notification.kind }}</strong><small>{{ notification.createdAt | date:'short' }}</small>
              </button>
            }
          } @empty {
            <p class="dropdown-row text-secondary">No notifications.</p>
          }
        </section>

        <button type="button" class="account-button" aria-label="Account"
          [attr.aria-expanded]="panel() === 'account'" aria-controls="toolbar-account"
          (click)="togglePanel('account', $event)">
          <span class="avatar">{{ userInitials() }}</span><span class="account-name">{{ userName() }}</span>
          <app-icon name="chevron" />
        </button>
        <section id="toolbar-account" [hidden]="panel() !== 'account'" class="dropdown crystal-surface" aria-label="Account">
          <div class="dropdown-head user-details"><strong>{{ userName() }}</strong><small>{{ userEmail() }}</small></div>
          @if (hasAccountModule()) {
            <a routerLink="/m02/profile" class="dropdown-row account-link"><app-icon name="user" />Profile &amp; sessions</a>
            <a routerLink="/m02/mfa" class="dropdown-row account-link"><app-icon name="lock" />MFA setup</a>
          }
          <button type="button" class="dropdown-row account-link" (click)="logout()"><app-icon name="logout" />Sign out</button>
        </section>
      </div>
    </header>
  `,
  styleUrl: './header.component.scss',
})
export class HeaderComponent implements OnInit {
  private readonly authSession = inject(AuthSessionService);
  private readonly router = inject(Router);
  private readonly api = inject(ApiClient);

  currentTenant = signal('Workspace');
  currentBranch = signal('');
  currentPage = signal('Dashboard');
  userName = signal('Account');
  userEmail = signal('');
  userInitials = signal('A');
  protected readonly hasAccountModule = signal(false);
  notifications = signal<HeaderNotification[]>([]);
  unreadCount = computed(() => this.notifications().filter((item) => !item.readAt).length);

  readonly mobileOpen = input(false);
  readonly openNavigation = output();
  protected readonly panel = signal<'notifications' | 'account' | null>(null);
  private panelTrigger: HTMLElement | null = null;

  constructor() {
    this.router.events.pipe(takeUntilDestroyed()).subscribe(event => {
      if (event instanceof NavigationEnd) {
        this.updatePageTitle();
        this.panel.set(null);
      }
    });
  }

  private updatePageTitle(): void {
    let route = this.router.routerState.snapshot.root;
    while (route.firstChild) route = route.firstChild;
    const title = route.title?.split(' · Berynx Construction 360')[0].replace(/^(?:SCR-M\d{2}-\d{2}|M\d{2}) /, '');
    this.currentPage.set(!title || title === 'Berynx Construction 360' ? 'Dashboard' : title);
  }

  ngOnInit(): void {
    this.updatePageTitle();
    this.api.get<HeaderContext>('m02/context').subscribe({
      next: (context) => {
        this.currentTenant.set(context.tenantName);
        this.hasAccountModule.set(context.modules?.includes('M02') === true);
        this.currentBranch.set(context.scopeTypes.length
          ? `Scope: ${context.scopeTypes.join(', ')}`
          : '');
        const displayName = context.displayName?.trim() || context.email;
        this.userName.set(displayName || 'Account');
        this.userEmail.set(context.email || '');
        this.userInitials.set(displayName
          .split(/\s+/)
          .filter(Boolean)
          .slice(0, 2)
          .map((part) => part[0].toUpperCase())
          .join('') || 'A');
      },
      error: () => undefined,
    });
    this.loadNotifications();
  }

  protected togglePanel(panel: 'notifications' | 'account', event: MouseEvent): void {
    this.panel.update(current => current === panel ? null : panel);
    this.panelTrigger = event.currentTarget as HTMLElement;
  }

  protected closePanel(event: Event): void {
    if (!this.panel()) return;
    event.stopPropagation();
    this.panel.set(null);
    this.panelTrigger?.focus();
  }

  logout(): void {
    this.api.post<void, Record<string, never>>('m02/logout', {}).subscribe({
      next: () => this.finishLogout(),
      error: () => this.finishLogout(),
    });
  }

  markNotificationRead(notification: HeaderNotification): void {
    if (notification.readAt) return;
    this.api.post<void, Record<string, never>>(
      `m02/notifications/${notification.notificationId}/read`, {},
    ).subscribe({
      next: () => this.notifications.update((items) => items.map((item) =>
        item.notificationId === notification.notificationId
          ? { ...item, readAt: new Date().toISOString() }
          : item)),
    });
  }

  markAllRead(): void {
    this.notifications().filter((item) => !item.readAt)
      .forEach((notification) => this.markNotificationRead(notification));
  }

  private loadNotifications(): void {
    this.api.get<HeaderNotification[]>('m02/notifications').subscribe({
      next: (items) => this.notifications.set(items),
      error: () => this.notifications.set([]),
    });
  }

  private finishLogout(): void {
    this.authSession.clear();
    void this.router.navigate(['/login']);
  }
}
