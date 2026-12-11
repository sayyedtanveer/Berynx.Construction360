import { Component, computed, inject, input, OnInit, output, signal } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ApiClient } from '../../api/api-client.service';
import { IconComponent } from '../../../shared/ui/icon.component';
import { navigationCatalogue, NavigationItem } from '../navigation-catalogue';

@Component({
  selector: 'app-sidebar',
  imports: [RouterLink, RouterLinkActive, IconComponent],
  template: `
    <aside class="sidebar" id="workspace-sidebar" [class.open]="mobileOpen()">
      <div class="sidebar-brand">
        <a routerLink="/" class="brand-link" (click)="navigate.emit()">
          <span class="crystal-brand"><app-icon name="brand" /></span>
          <span><strong>Berynx</strong><small>Construction 360</small></span>
        </a>
        <button type="button" class="crystal-icon-button close-sidebar"
          aria-label="Close navigation" (click)="dismiss.emit()"><app-icon name="close" /></button>
      </div>

      <nav aria-label="Workspace navigation">
        @for (group of groups(); track group.label; let index = $index) {
          <button type="button" class="nav-group"
            [attr.aria-expanded]="expanded().has(group.label)" [attr.aria-controls]="'nav-group-' + index"
            (click)="toggle(group.label)">
            {{ group.label }}<app-icon name="chevron" />
          </button>
          <div [id]="'nav-group-' + index" [hidden]="!expanded().has(group.label)" class="nav-items">
            @for (item of group.items; track item.label) {
              @if (item.path) {
                <a class="nav-link" [routerLink]="item.path" (click)="navigate.emit()"
                  routerLinkActive="active" ariaCurrentWhenActive="page" [routerLinkActiveOptions]="linkMatch">
                  @if (item.icon) { <app-icon [name]="item.icon" /> }
                  <span>{{ item.label }}</span>
                </a>
              } @else {
                <button type="button" class="nav-link"
                  [attr.aria-expanded]="expanded().has(item.label)" [attr.aria-controls]="'nav-item-' + item.label"
                  (click)="toggle(item.label)">
                  @if (item.icon) { <app-icon [name]="item.icon" /> }
                  <span>{{ item.label }}</span><app-icon name="chevron" />
                </button>
                <div class="nav-children" [id]="'nav-item-' + item.label" [hidden]="!expanded().has(item.label)">
                  @for (child of item.children; track child.path) {
                    <a class="nav-link" [routerLink]="child.path" (click)="navigate.emit()"
                      routerLinkActive="active" ariaCurrentWhenActive="page" [routerLinkActiveOptions]="linkMatch">
                      <span>{{ child.label }}</span>
                    </a>
                  }
                </div>
              }
            }
          </div>
        }
      </nav>
    </aside>
  `,
  styleUrl: './sidebar.component.scss',
})
export class SidebarComponent implements OnInit {
  private readonly api = inject(ApiClient);
  private readonly router = inject(Router);
  private readonly platformAdmin = signal(false);
  private readonly tenantAdmin = signal(false);
  private readonly allowedPermissions = signal<ReadonlySet<string>>(new Set());
  private readonly enabledModules = signal<ReadonlySet<string>>(new Set());

  readonly mobileOpen = input(false);
  readonly navigate = output();
  readonly dismiss = output();
  protected readonly linkMatch = {
    paths: 'exact', queryParams: 'ignored', fragment: 'ignored', matrixParams: 'ignored',
  } as const;
  protected readonly expanded = signal(new Set(['Workspace', 'Platform', 'Sales', 'Masters', 'Access control']));
  protected readonly groups = computed(() => navigationCatalogue.map(group => ({
    ...group,
    items: group.items.filter(item => this.isVisible(item)).map(item => item.children
      ? { ...item, children: item.children.filter(child => this.isVisible(child)) }
      : item,
    ).filter(item => !item.children || item.children.length),
  })).filter(group => group.items.length));

  constructor() {
    this.router.events.pipe(takeUntilDestroyed()).subscribe(event => {
      if (event instanceof NavigationEnd) this.expandCurrentRoute();
    });
  }

  ngOnInit(): void {
    this.api.get<{ platform: boolean; admin: boolean }>('auth/session').subscribe({
      next: (session) => {
        this.platformAdmin.set(session.platform === true);
        this.tenantAdmin.set(session.admin === true);
        this.expandCurrentRoute();
      },
    });
    this.api.get<{ permissions: string[]; modules: string[] }>('m02/context').subscribe({
      next: (context) => {
        this.allowedPermissions.set(new Set(context.permissions));
        this.enabledModules.set(new Set(context.modules));
        this.expandCurrentRoute();
      },
      error: () => {
        this.allowedPermissions.set(new Set());
        this.enabledModules.set(new Set());
      },
    });
  }

  protected toggle(label: string): void {
    this.expanded.update(current => {
      const next = new Set(current);
      if (next.has(label)) next.delete(label);
      else next.add(label);
      return next;
    });
  }

  private isVisible(item: NavigationItem): boolean {
    return (!item.platformOnly || this.platformAdmin())
      && (!item.tenantAdminOnly || this.tenantAdmin())
      && (!item.permission || this.allowedPermissions().has(item.permission)
        || (!!item.alternatePermission && this.allowedPermissions().has(item.alternatePermission)))
      && (!item.module || this.enabledModules().has(item.module))
      && (item.additionalPermissions ?? []).every(code => this.allowedPermissions().has(code));
  }

  private expandCurrentRoute(): void {
    for (const group of this.groups()) {
      for (const item of group.items) {
        if (item.path && this.router.isActive(item.path, this.linkMatch)) {
          this.expanded.update(current => new Set([...current, group.label]));
        }
        if (item.children?.some(child => child.path && this.router.isActive(child.path, this.linkMatch))) {
          this.expanded.update(current => new Set([...current, group.label, item.label]));
        }
      }
    }
  }
}
