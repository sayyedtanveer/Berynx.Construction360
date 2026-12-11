import { ChangeDetectorRef, Component, inject, OnInit } from '@angular/core';
import { DatePipe, DOCUMENT, NgTemplateOutlet } from '@angular/common';
import { HttpContext } from '@angular/common/http';
import { IconComponent } from '../../shared/ui/icon.component';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ApiClient } from '../../core/api/api-client.service';
import { firstValidationMessage, HANDLE_READ_ERROR_LOCALLY } from '../../core/http/api-error.interceptor';
import { forms, Group, steps, titles } from './setup-fields';
import { ModuleAccessComponent, CatalogueModule } from './module-access.component';
import { moduleDisplayName } from '../../core/layout/navigation-catalogue';

import { TenantLicencePanelComponent, type LicenceView } from './tenant-licence-panel.component';

type Row = Record<string, any>;
@Component({
  imports: [DatePipe, FormsModule, NgTemplateOutlet, RouterLink, ModuleAccessComponent, IconComponent, TenantLicencePanelComponent],
  templateUrl: './setup.page.html',
  styleUrl: './setup.page.scss',
})
export class SetupPage implements OnInit {
  private api = inject(ApiClient);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private cd = inject(ChangeDetectorRef);
  private readonly document = inject(DOCUMENT);
  page = this.route.snapshot.data['page'] as string;
  titles = titles;
  steps = steps;
  groups = forms[this.page] ?? [];
  model: Record<string, Row[]> = {};
  state: Row = {};
  session: Row = {};
  canImportMasters = false;
  tenants: Row[] = [];
  plans: Row[] = [];
  modules: Row[] = [];
  addonModules: Row[] = [];
  licenceCatalogue: CatalogueModule[] = [];
  provisionStep = 1;
  tenantDetail: Row | null = null;
  tenantAudit: Row[] | null = null;
  firstInvitation: Row | null = null;
  activationLink = "";
  selectedTenant: Row | null = null;
  licenceView: LicenceView = 'overview';
  readonly licenceActions = [
    { id: 'activate', label: 'Activate', needsEnd: true },
    { id: 'renew', label: 'Renew', needsEnd: true },
    { id: 'suspend', label: 'Suspend', needsEnd: false },
    { id: 'reactivate', label: 'Reactivate', needsEnd: true },
    { id: 'cancel', label: 'Cancel subscription', needsEnd: false },
  ];
  selectedLicenceAction = '';
  licenceOperation: 'plan' | 'lifecycle' | null = null;
  licenceNeedsRefresh = false;
  private savedAssignment: Row = {};
  assignment: Row = {};
  actionReason = '';
  actionEndsAt = '';
  planForm: Row = {
    planCode: '',
    name: '',
    description: '',
    maxUsers: null,
    maxStorageBytes: null,
    maxDocumentsPerMonth: null,
    maxMessagesPerMonth: null,
    maxApiRequestsPerMonth: null,
    trialDays: null,
    gracePeriodDays: 0,
    priceAmount: null,
    currency: 'INR',
    includedModules: [],
    version: 0,
  };
  requestId = crypto.randomUUID();
  loading = true;
  busy = false;
  error = '';
  notice = '';
  difference: number | null = null;
  previewErrors: string[] = [];
  pageNumber = 1;
  generation = 0;
  get locked() {
    return (
      ['Suspended', 'Cancelled'].includes(this.state['status']) ||
      (this.page === 'openings' && !!this.state['liveAt'])
    );
  }
  async ngOnInit() {
    await this.load();
  }
  async load() {
    this.loading = true;
    this.error = '';
    this.canImportMasters = false;
    try {
      this.session = await firstValueFrom(this.api.get<Row>('auth/session'));
      if (this.page === 'platform' || this.page === 'create' || this.page === 'plans') {
        if (!this.session['platform']) throw Error('Platform administrator access is required.');
        [this.plans, this.modules] = await Promise.all([
          firstValueFrom(this.api.get<Row[]>('platform/plans')),
          firstValueFrom(this.api.get<Row[]>('platform/modules')),
        ]);
        this.licenceCatalogue = this.modules as CatalogueModule[];
        this.addonModules = this.modules.filter((module) => !module['isCore'] && module['isActive']);
        if (
          this.page === 'plans' &&
          !this.planForm['version'] &&
          !(this.planForm['includedModules'] as string[]).length
        ) {
          this.resetPlanForm();
        }
        if (this.page === 'create') {
          this.groups = (forms['create'] ?? []).map((group) => ({
            ...group,
            fields: group.fields.map((field) => ({
              ...field,
              options:
                field.key === 'plan'
                  ? this.plans.filter((plan) => plan['isActive']).map((plan) => plan['planCode'])
                  : field.key === 'addOnModules'
                    ? this.addonModules.map((module) => module['moduleCode'])
                    : field.options,
            })),
          }));
        }
        if (this.page === 'platform') {
          this.tenants = await firstValueFrom(
            this.api.get<Row[]>('platform/tenants?page=' + this.pageNumber),
          );
          const createdId = this.route.snapshot.queryParamMap?.get('tenant');
          if (createdId) await this.openTenant({ tenantId: createdId });
        }
      } else {
        if (!this.session['admin'] && !(this.page === 'openings' && this.session['accounts']))
          throw Error('You do not have permission to open this screen.');
        if (this.page === 'wizard') {
          const access = await firstValueFrom(this.api.get<{ modules?: string[]; permissions?: string[] }>(
            'm02/context', new HttpContext().set(HANDLE_READ_ERROR_LOCALLY, true),
          )).catch(() => null);
          this.canImportMasters = access?.modules?.includes('M03') === true &&
            access.permissions?.includes('masters.view') === true && access.permissions.includes('masters.import');
        }
        this.state = await firstValueFrom(
          this.api.get<Row>(
            this.page === 'usage'
              ? 'onboarding/usage'
              : this.page === 'openings'
                ? 'openings'
                : 'onboarding',
          ),
        );
      }
      const s = this.state['setup'] ?? {};
      for (const g of this.groups) {
        const data = g.key === 'rows' ? this.state['rows'] : s[g.key];
        this.model[g.key] = g.repeat
          ? g.key === 'registrations'
            ? (data ?? []).map((gstin: string) => ({ gstin }))
            : structuredClone(data ?? [])
          : [
              g.key === 'fiscal'
                ? { startMonth: s.startMonth ?? 4 }
                : g.key === 'invite'
                  ? { skip: s.skipInvite }
                  : structuredClone(data ?? {}),
            ];
      }
      if (this.page === 'create' && this.model['tenant']?.[0]) {
        this.model['tenant'][0]['addOnModules'] ??= [];
      }
      if (this.page === 'openings' || this.page === 'numbering') await this.preview();
    } catch (e) {
      this.fail(e);
    } finally {
      this.loading = false;
      this.cd.markForCheck();
    }
  }
  fail(e: any) {
    this.error =
      firstValidationMessage(e?.error) ??
      e?.error?.detail ??
      e?.error?.title ??
      (e?.status === 401
        ? 'Sign in through your organization to continue.'
        : (e?.message ?? 'Request failed.'));
  }
  add(g: Group) {
    const row: Row = {};
    for (const f of g.fields)
      row[f.key] = f.type === 'number' ? 0 : f.type === 'checkbox' ? false : (f.options?.[0] ?? '');
    if (['branches', 'plants'].includes(g.key)) row['id'] = crypto.randomUUID();
    this.model[g.key].push(row);
    this.changed();
  }
  changed() {
    if (this.page === 'openings' || this.page === 'numbering') void this.preview();
  }
  async preview() {
    const generation = ++this.generation;
    try {
      if (this.page === 'openings') {
        const result = await firstValueFrom(
          this.api.post<Row, Row[]>('openings/preview', this.payload() as Row[]),
        );
        if (generation === this.generation) {
          this.difference = result['difference'];
          this.previewErrors = result['errors'];
        }
      } else {
        await Promise.all(
          this.model['series'].map(async (row) => {
            try {
              const result = await firstValueFrom(
                this.api.post<Row, Row>('onboarding/number-preview', {
                  series: row,
                  startMonth: this.model['fiscal'][0]['startMonth'],
                }),
              );
              if (generation === this.generation) row['preview'] = result['number'];
            } catch {
              if (generation === this.generation)
                row['preview'] = 'Check pattern and financial year';
            }
          }),
        );
      }
    } catch (e) {
      if (generation === this.generation) this.fail(e);
    } finally {
      this.cd.markForCheck();
    }
  }
  payload(): unknown {
    const m = this.model;
    switch (this.page) {
      case 'company':
        return m['company'][0];
      case 'locations':
        return {
          registrations: m['registrations'].map((r) => r['gstin']),
          branches: m['branches'],
          plants: m['plants'],
        };
      case 'numbering':
        return { ...m['fiscal'][0], series: m['series'] };
      case 'invites':
        return m['invite'][0];
      case 'openings':
        return m['rows'].map((r) => ({
          ...r,
          debit: r['debit'] || '0',
          credit: r['credit'] || '0',
        }));
      default:
        return m[this.page];
    }
  }
  includedModules(planCode: string): string[] {
    return this.plans.find(plan => plan['planCode'] === planCode)?.['includedModules'] ?? [];
  }

  changeBasePlan(record: Row, field: 'plan' | 'planCode', planCode: string): void {
    record[field] = planCode;
    record['addOnModules'] = this.eligibleAddOns(planCode, record['addOnModules']);
  }

  eligibleAddOns(planCode: string, selected: string[] = []): string[] {
    const included = new Set(this.includedModules(planCode));
    return selected.filter(code => !included.has(code) &&
      this.addonModules.some(module => module['moduleCode'] === code));
  }

  moduleName(code: string): string {
    return moduleDisplayName(code, this.modules.find(module => module['moduleCode'] === code)?.['name']);
  }

  planDisplayName(code: string | null | undefined): string {
    return this.plans.find(plan => plan['planCode'] === code)?.['name'] || code || 'No plan assigned';
  }

  planModuleNames(codes: string[]): string {
    return codes.map(code => this.moduleName(code)).join(', ');
  }

  setProvisionStep(step: number): void {
    this.provisionStep = step;
    this.document.defaultView?.requestAnimationFrame(() =>
      this.document.getElementById('provision-stage')?.focus());
  }

  effectiveModules(record: Row): string[] {
    return [...new Set([...this.includedModules(record['plan']), ...(record['addOnModules'] ?? [])])];
  }

  async save() {
    if (this.busy || (this.page === 'create' && this.provisionStep !== 3)) return;
    this.busy = true;
    this.error = '';
    this.notice = '';
    try {
      if (this.page === 'create') {
        const r = this.model['tenant'][0];
        await firstValueFrom(
          this.api.post('platform/tenants', {
            requestId: this.requestId,
            name: r['name'],
            plan: r['plan'],
            adminEmail: r['adminEmail'],
            addOnModules: this.eligibleAddOns(r['plan'], r['addOnModules']),
          }),
        );
        await this.router.navigate(['/setup/platform'], { queryParams: { tenant: this.requestId } });
        return;
      }
      await firstValueFrom(
        this.api.post(
          this.page === 'checklist'
            ? 'onboarding/go-live'
            : this.page === 'openings'
              ? 'openings'
              : 'onboarding/steps/' + (steps.indexOf(this.page) + 1),
          { version: this.state['version'], data: this.payload() },
        ),
      );
      this.notice = this.page === 'checklist' ? 'Company is live.' : 'Changes saved.';
      await this.load();
    } catch (e) {
      this.fail(e);
    } finally {
      this.busy = false;
      this.cd.markForCheck();
    }
  }
  async excel(event: Event) {
    const file = (event.target as HTMLInputElement).files?.[0];
    if (!file) return;
    try {
      const result = await firstValueFrom(this.api.post<Row, File>('openings/excel', file));
      this.model['rows'] = result['rows'];
      this.previewErrors = result['errors'];
      this.difference = result['difference'];
      this.notice = 'Review the imported entries and save to confirm.';
    } catch (e) {
      this.fail(e);
    }
    this.cd.markForCheck();
  }
  async importMasters(event: Event) {
    const file = (event.target as HTMLInputElement).files?.[0];
    if (!file) return;
    try {
      if (file.size > 1000000) throw Error('Maximum import size is 1 MB.');
      const lines = (await file.text()).trim().split(/\r?\n/);
      if (lines.shift()?.trim() !== 'Kind\tReference\tName')
        throw Error('Use tab-separated columns Kind, Reference and Name.');
      const rows = lines.map((line, i) => {
        const [kind, reference, name, ...extra] = line.split('\t');
        if (!name || extra.length) throw Error('Check row ' + (i + 2));
        return { kind, reference, name };
      });
      this.masterPreview = rows;
    } catch (e) {
      this.fail(e);
    }
    this.cd.markForCheck();
  }
  masterPreview: Row[] = [];
  async confirmMasters() {
    this.busy = true;
    try {
      await firstValueFrom(
        this.api.post('onboarding/steps/7', {
          version: this.state['version'],
          data: this.masterPreview,
        }),
      );
      this.masterPreview = [];
      this.notice = 'Master import saved.';
      await this.load();
    } catch (e) {
      this.fail(e);
    } finally {
      this.busy = false;
      this.cd.markForCheck();
    }
  }
  async lifecycle() {
    await this.subscriptionAction('suspend');
  }
  async openTenant(tenant: Row) {
    if (this.busy) return;
    this.tenantDetail = null;
    this.tenantAudit = null;
    this.firstInvitation = null;
    this.notice = '';
    this.licenceView = 'overview';
    this.selectedLicenceAction = '';
    this.actionReason = '';
    this.licenceNeedsRefresh = false;
    this.selectedTenant = tenant;
    this.activationLink = '';
    this.busy = true;
    this.error = '';
    try {
      await this.readTenantDetails(tenant['tenantId']);
      this.focusTenantElement('tenant-detail-heading');
    } catch (e) {
      this.fail(e);
    } finally {
      this.busy = false;
      this.cd.markForCheck();
    }
  }
  closeTenant(): void {
    const id = this.selectedTenant?.['tenantId'];
    this.selectedTenant = this.tenantDetail = this.firstInvitation = null;
    this.tenantAudit = null;
    this.activationLink = '';
    this.notice = '';
    if (id) this.focusTenantElement('tenant-trigger-' + id);
  }

  private focusTenantElement(id: string): void {
    this.document.defaultView?.requestAnimationFrame(() => this.document.getElementById(id)?.focus());
  }

  get currentLicenceAction() {
    return this.availableLicenceActions.find(action => action.id === this.selectedLicenceAction);
  }

  get planEditRestriction(): string {
    const status = this.tenantDetail?.['status'];
    if (status === 'Cancelled') return 'This tenant’s subscription is cancelled.';
    if (status === 'Suspended' && this.tenantDetail?.['subscription'])
      return 'Reactivate the subscription in Lifecycle before changing its plan.';
    return '';
  }

  get availableLicenceActions() {
    const status = this.tenantDetail?.['status'];
    if (status === 'Cancelled') return [];
    return this.licenceActions.filter(action => {
      if (action.id === 'cancel') return true;
      if (status === 'Suspended') return action.id === 'reactivate';
      if (action.id === 'activate') return status === 'Trial';
      return action.id !== 'reactivate';
    });
  }

  openLicenceLifecycle(): void {
    this.licenceView = 'lifecycle';
    this.selectedLicenceAction = this.tenantDetail?.['status'] === 'Trial' ? 'activate' : '';
    this.focusTenantElement('licence-action');
  }

  get planChanged(): boolean {
    const current = this.tenantDetail?.['subscription'];
    if (!this.assignment['planCode']) return false;
    if (!current) return true;
    const planVersion = this.plans.find(plan => plan['planCode'] === this.assignment['planCode'])?.['version'];
    return this.assignment['planCode'] !== this.savedAssignment['planCode'] ||
      this.assignment['startsAt'] !== this.savedAssignment['startsAt'] ||
      this.assignment['endsAt'] !== this.savedAssignment['endsAt'] ||
      JSON.stringify([...this.assignment['addOnModules']].sort()) !==
        JSON.stringify([...this.savedAssignment['addOnModules']].sort()) ||
      (planVersion != null && current.planVersion != null && planVersion !== current.planVersion);
  }

  async assignSubscription() {
    if (!this.selectedTenant || this.busy || this.licenceNeedsRefresh || this.planEditRestriction || !this.planChanged ||
        !this.assignment['reason']?.trim() || !this.assignment['startsAt'] || !this.assignment['endsAt']) return;
    this.busy = true;
    this.licenceOperation = 'plan';
    this.error = '';
    this.notice = '';
    try {
      const id = this.selectedTenant['tenantId'];
      const current = this.tenantDetail?.['subscription'];
      const result = await firstValueFrom(
        this.api.put<Row, Row>('platform/tenants/' + id + '/subscription', {
          ...this.assignment,
          startsAt: this.assignment['startsAt'] === this.savedAssignment['startsAt'] && current?.startsAt
            ? current.startsAt : new Date(this.assignment['startsAt']).toISOString(),
          endsAt: this.assignment['endsAt'] === this.savedAssignment['endsAt'] && current?.endsAt
            ? current.endsAt : new Date(this.assignment['endsAt']).toISOString(),
        }),
      );
      this.notice = result?.['unchanged'] ? 'No plan changes to save.' : 'Plan and module access saved.';
      await this.loadTenantAfterMutation();
    } catch (e) {
      this.fail(e);
    } finally {
      this.licenceOperation = null;
      this.busy = false;
      this.cd.markForCheck();
    }
  }
  async invitationAction(action: 'resend' | 'copy') {
    const tenant = this.selectedTenant;
    if (!tenant || this.busy) return;
    this.busy = true;
    this.error = '';
    this.notice = '';
    this.activationLink = '';
    try {
      const path = 'platform/tenants/' + tenant['tenantId'] + '/first-invitation';
      const result = await firstValueFrom(this.api.post<Row, Record<string, never>>(path + '/' + action, {}));
      if (action === 'copy' && result['activationUrl']) {
        this.activationLink = result['activationUrl'];
        try {
          await navigator.clipboard.writeText(this.activationLink);
          this.notice = 'Activation link copied.';
        } catch {
          this.notice = 'Select the activation link below to copy it.';
        }
      } else {
        this.notice = 'Invitation queued for delivery.';
      }
      this.firstInvitation = await this.readSupplement<Row>(path);
    } catch (e) {
      this.fail(e);
    } finally {
      this.busy = false;
      this.cd.markForCheck();
    }
  }
  async subscriptionAction(action: string) {
    const choice = this.availableLicenceActions.find(item => item.id === action);
    if (!this.selectedTenant || !choice || this.busy || this.licenceNeedsRefresh ||
        !this.actionReason.trim() || (choice.needsEnd && !this.actionEndsAt)) return;
    this.licenceOperation = 'lifecycle';
    this.busy = true;
    this.error = '';
    this.notice = '';
    try {
      const id = this.selectedTenant['tenantId'];
      const subscription = this.tenantDetail?.['subscription'];
      const result = await firstValueFrom(
        this.api.post<Row, Row>('platform/tenants/' + id + '/subscription/' + action, {
          version: subscription?.version ?? 0,
          reason: this.actionReason,
          endsAt: choice.needsEnd ? new Date(this.actionEndsAt).toISOString() : null,
        }),
      );
      this.actionReason = '';
      const messages: Record<string, string> = {
        activate: 'Subscription activated.', reactivate: 'Subscription reactivated.',
        renew: 'Subscription renewed.', suspend: 'Subscription suspended.', cancel: 'Subscription cancelled.',
      };
      this.notice = result?.['unchanged'] ? 'Subscription is already in the requested state.' : messages[action];
      const detail = this.tenantDetail;
      if (detail && result?.['status']) {
        this.tenantDetail = { ...detail, status: result['status'], subscription: { ...subscription, ...result } };
        this.tenants = this.tenants.map(row => row['tenantId'] === id
          ? { ...row, status: result['status'] } : row);
      }
      this.selectedLicenceAction = '';
      await this.loadTenantAfterMutation();
    } catch (e) {
      this.fail(e);
    } finally {
      this.licenceOperation = null;
      this.busy = false;
      this.cd.markForCheck();
    }
  }
  async runSubscriptionAction() {
    const action = this.currentLicenceAction;
    if (!action || this.busy || !this.actionReason.trim() || (action.needsEnd && !this.actionEndsAt)) return;
    await this.subscriptionAction(action.id);
  }
  async savePlan() {
    this.busy = true;
    this.error = '';
    try {
      const isEdit = !!this.planForm['version'];
      const code = this.planForm['planCode'];
      const coreModules = this.modules.filter(module => module['isCore']).map(module => module['moduleCode']);
      const payload = {
        ...this.planForm,
        includedModules: [...new Set([...coreModules, ...this.planForm['includedModules']])],
      };
      await firstValueFrom(
        isEdit
          ? this.api.put('platform/plans/' + code, payload)
          : this.api.post('platform/plans', payload),
      );
      this.notice = isEdit ? 'Plan updated.' : 'Plan created.';
      this.resetPlanForm();
      await this.load();
    } catch (e) {
      this.fail(e);
    } finally {
      this.busy = false;
      this.cd.markForCheck();
    }
  }
  editPlan(plan: Row) {
    this.planForm = structuredClone({
      ...plan,
      includedModules: plan['includedModules'] ?? [],
    });
  }
  resetPlanForm() {
    this.planForm = {
      planCode: '',
      name: '',
      description: '',
      maxUsers: null,
      maxStorageBytes: null,
      maxDocumentsPerMonth: null,
      maxMessagesPerMonth: null,
      maxApiRequestsPerMonth: null,
      trialDays: null,
      gracePeriodDays: 0,
      priceAmount: null,
      currency: 'INR',
      includedModules: this.modules.filter((module) => module['isCore']).map((module) => module['moduleCode']),
      version: 0,
    };
  }
  private async loadTenantAfterMutation() {
    const id = this.selectedTenant?.['tenantId'];
    if (!id) return;
    this.cd.markForCheck();
    try {
      await this.readTenantDetails(id);
      this.licenceNeedsRefresh = false;
    } catch {
      this.licenceNeedsRefresh = true;
      this.error = 'The change was saved, but the licence could not refresh. Reload the licence to continue.';
    }
  }

  async refreshLicence(): Promise<void> {
    const id = this.selectedTenant?.['tenantId'];
    if (!id || this.busy) return;
    this.busy = true;
    this.error = '';
    try {
      await this.readTenantDetails(id);
      this.licenceNeedsRefresh = false;
    } catch (error) {
      this.fail(error);
    } finally {
      this.busy = false;
      this.cd.markForCheck();
    }
  }

  private async readTenantDetails(id: string): Promise<void> {
    const path = 'platform/tenants/' + id;
    const [detail, audit, invitation] = await Promise.all([
      firstValueFrom(this.api.get<Row>(path)),
      this.readSupplement<Row[]>(path + '/audit'),
      this.readSupplement<Row>(path + '/first-invitation'),
    ]);
    this.tenantDetail = detail;
    this.tenantAudit = audit;
    this.firstInvitation = invitation;
    this.tenants = this.tenants.map(row => row['tenantId'] === id ? { ...row, ...detail } : row);
    const subscription = detail['subscription'];
    const addons = (detail['entitlements'] ?? [])
      .filter((entitlement: Row) => entitlement['source'] === 'AddOn' && entitlement['isEnabled'])
      .map((entitlement: Row) => entitlement['moduleCode']);
    this.assignment = {
      planCode: subscription?.planCode ?? '',
      addOnModules: addons,
      startsAt: this.toLocalInput(subscription?.startsAt ?? new Date()),
      endsAt: subscription?.endsAt ? this.toLocalInput(subscription.endsAt) : '',
      status: subscription?.status === 'Trial' ? 'Trial' : 'Active',
      version: subscription?.version ?? 0,
      reason: '',
    };
    this.savedAssignment = { ...this.assignment, addOnModules: [...addons] };
    this.actionEndsAt = this.assignment['endsAt'];
  }

  private readSupplement<T>(path: string): Promise<T | null> {
    const context = new HttpContext().set(HANDLE_READ_ERROR_LOCALLY, true);
    return firstValueFrom(this.api.get<T>(path, context)).catch(() => null);
  }

  private toLocalInput(value: string | Date): string {
    const date = value instanceof Date ? value : new Date(value);
    const pad = (part: number) => String(part).padStart(2, '0');
    return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
  }
  get ready() {
    return this.state['checks']?.every((c: Row) => c['passed']);
  }
}
