import { DOCUMENT } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { NavigationEnd, Router, RouterOutlet } from '@angular/router';
import { SidebarComponent } from './core/layout/sidebar/sidebar.component';
import { HeaderComponent } from './core/layout/header/header.component';
import { OperationFeedbackComponent } from './shared/ui/operation-feedback.component';
import { toSignal } from '@angular/core/rxjs-interop';
import { filter } from 'rxjs';

@Component({
  imports: [RouterOutlet, SidebarComponent, HeaderComponent, OperationFeedbackComponent],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
  host: { '(document:keydown.escape)': 'closeNavigation()', '(window:resize)': 'syncNavigation()' },
})
export class App {
  private readonly router = inject(Router);
  private readonly document = inject(DOCUMENT);
  protected readonly mobileOpen = signal(false);

  private readonly navigationEnd = toSignal(this.router.events.pipe(
    filter((event): event is NavigationEnd => event instanceof NavigationEnd),
  ));

  protected readonly showWorkspaceShell = computed(() => {
    const navigation = this.navigationEnd();
    const path = navigation?.urlAfterRedirects.split(/[?#]/, 1)[0];
    return !!path && path !== '/login' && !path.startsWith('/public/');
  });

  protected openNavigation(): void {
    this.mobileOpen.set(true);
    this.document.defaultView?.requestAnimationFrame(() =>
      this.document.querySelector<HTMLElement>('.close-sidebar')?.focus());
  }

  protected closeNavigation(focus = 'workspace-menu-button'): void {
    if (!this.mobileOpen()) return;
    this.mobileOpen.set(false);
    this.document.defaultView?.requestAnimationFrame(() => this.document.getElementById(focus)?.focus());
  }

  protected syncNavigation(): void {
    if (this.document.getElementById('workspace-menu-button')?.offsetWidth === 0) {
      this.closeNavigation('workspace-content');
    }
  }

  protected focusWorkspacePage(): void {
    this.document.defaultView?.requestAnimationFrame(() => {
      const content = this.document.getElementById('workspace-content');
      if (!content) return;
      const heading = content.querySelector('h1');
      if (heading) heading.tabIndex = -1;
      (heading ?? content).focus();
    });
  }
}
