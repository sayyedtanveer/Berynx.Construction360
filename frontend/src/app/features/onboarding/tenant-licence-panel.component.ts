import { DatePipe, DecimalPipe, NgTemplateOutlet } from '@angular/common';
import { Component, computed, contentChild, input, model, output, TemplateRef } from '@angular/core';
import { moduleDisplayName } from '../../core/layout/navigation-catalogue';
import { IconComponent } from '../../shared/ui/icon.component';
import type { CatalogueModule } from './module-access.component';

export type LicenceView = 'overview' | 'plan' | 'lifecycle' | 'history';
type Row = Record<string, any>;

@Component({
  selector: 'app-tenant-licence-panel',
  imports: [DatePipe, DecimalPipe, NgTemplateOutlet, IconComponent],
  templateUrl: './tenant-licence-panel.component.html',
  styleUrl: './tenant-licence-panel.component.scss',
})
export class TenantLicencePanelComponent {
  readonly detail = input.required<Row>();
  readonly planName = input.required<string>();
  readonly catalogue = input<CatalogueModule[]>([]);
  readonly tenantAudit = input<Row[] | null>(null);
  readonly firstInvitation = input<Row | null>(null);
  readonly busy = input(false);
  readonly activationLink = input('');
  readonly notice = input('');
  readonly error = input('');
  readonly viewMode = model<LicenceView>('overview');
  readonly close = output();
  readonly reload = output();
  readonly invitationAction = output<'resend' | 'copy'>();
  protected readonly planContent = contentChild<TemplateRef<unknown>>('planContent');
  protected readonly lifecycleContent = contentChild<TemplateRef<unknown>>('lifecycleContent');
  protected readonly licenceViews: { id: LicenceView; label: string }[] = [
    { id: 'overview', label: 'Overview' }, { id: 'plan', label: 'Plan & add-ons' },
    { id: 'lifecycle', label: 'Lifecycle' }, { id: 'history', label: 'History' },
  ];

  protected readonly usageRows = computed(() => {
    const usage = this.detail()['usage'];
    if (!usage) return [];
    const row = (label: string, key: string, storage = false) => ({
      label, used: (usage[key] ?? null) as number | null,
      limit: (usage['quotas']?.[key] ?? null) as number | null, storage,
    });
    return [
      row('Users', 'users'), row('Storage', 'storageBytes', true),
      row('Documents this month', 'documents'), row('Messages this month', 'messages'),
      row('API requests this month', 'apiRequests'),
    ];
  });

  protected storageSize(bytes: number): string {
    const units = ['B', 'KiB', 'MiB', 'GiB', 'TiB'];
    const unit = bytes >= 1 ? Math.min(Math.floor(Math.log(bytes) / Math.log(1024)), units.length - 1) : 0;
    return (bytes / 1024 ** unit).toLocaleString(undefined, { maximumFractionDigits: 1 }) + ' ' + units[unit];
  }

  protected moduleName(code: string): string {
    return moduleDisplayName(code, this.catalogue().find(module => module.moduleCode === code)?.name);
  }

  protected moduleSource(source: string): string {
    return ({ Core: 'Core', Plan: 'Included in plan', AddOn: 'Add-on' } as Record<string, string>)[source] ?? source;
  }
}
