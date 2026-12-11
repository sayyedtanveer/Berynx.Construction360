import { linkedRecordId } from '../../core/layout/linked-record';
import { ActivatedRoute } from '@angular/router';
import { CommonModule } from '@angular/common';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ModalDialogDirective } from '../../shared/ui/modal-dialog.directive';
import { IconComponent } from '../../shared/ui/icon.component';
import { ApiClient } from '../../core/api/api-client.service';

@Component({
  selector: 'app-m10-page',
  standalone: true,
  imports: [CommonModule, FormsModule, ModalDialogDirective, IconComponent],
  template: `
    <main class="workspace workroom">
      <header class="page-head"><div><h1>Sales invoices</h1>
        <p class="muted">Create draft invoices from receiver-verified delivery challans.</p></div>
        <div class="actions-head"><button class="secondary" type="button" (click)="openSettings()">Tax & IRN settings</button>
          <button class="primary" type="button" (click)="openDraft()">Create draft</button></div></header>
      <p class="notice">Posting rechecks verified delivery evidence, branch invoice treatment, numbering, ledger mappings and period controls.</p>
      <p class="error" role="alert" *ngIf="error()">{{ error() }}</p>
      <p class="success" role="status" *ngIf="notice()">{{ notice() }}</p>
      <nav class="tabs crystal-tabs">
        <button *ngFor="let status of statuses" type="button" [attr.aria-pressed]="filter === status" (click)="setFilter(status)">{{ status }}</button>
      </nav>
      <section class="panel">
        <p *ngIf="loading()">Loading invoices…</p>
        <p class="empty" *ngIf="!loading() && !items().length">No invoices match this filter.</p>
        <div class="table-wrap crystal-table-region" tabindex="0" role="region" aria-label="Results table" *ngIf="items().length">
          <table><thead><tr><th scope="col">Number</th><th scope="col">Date</th><th scope="col">Customer</th><th scope="col">Tax type</th><th scope="col" class="numeric">Taxable</th><th scope="col" class="numeric">Total</th><th scope="col">Status</th><th></th></tr></thead>
          <tbody><tr *ngFor="let row of items()">
            <td>{{ row.number || 'Draft — not numbered' }}</td><td>{{ row.invoiceDate | date:'mediumDate' }}</td>
            <td>{{ row.customerNameSnapshot }}</td><td>{{ row.taxTreatment }}</td>
            <td class="numeric">{{ row.taxableAmount | currency:'INR':'symbol':'1.2-2' }}</td>
            <td class="numeric">{{ row.totalAmount | currency:'INR':'symbol':'1.2-2' }}</td>
            <td><span class="chip">{{ row.collectionStatus || row.status }}</span></td>
            <td><button class="secondary compact" type="button" (click)="openDetail(row.invoiceId)">Review</button></td>
          </tr></tbody></table>
        </div>
      </section>
      <dialog appModal class="drawer form-drawer" *ngIf="draftOpen()" aria-label="Create invoice draft" (cancel)="draftOpen.set(false)" (dismiss)="draftOpen.set(false)">
        <header><div><h2>Choose delivered challans</h2></div>
          <button class="crystal-icon-button" type="button" (click)="draftOpen.set(false)" aria-label="Close"><app-icon name="close" /></button></header>
        <p class="notice notice-info">Select delivered challans with verified receiver evidence. Refresh after dispatch confirms new evidence.</p>
        <button class="secondary compact" type="button" (click)="refreshEligible()" [disabled]="eligibilityLoading()">{{ eligibilityLoading() ? 'Refreshing…' : 'Refresh eligible challans' }}</button>
        <p class="empty" role="status" *ngIf="!eligible().length">No receiver-verified challans are available for billing.</p>
        <label class="check-row" *ngFor="let row of eligible()">
          <input type="checkbox" [checked]="selectedIds.has(row.challanId)" (change)="toggle(row.challanId, $event)">
          <span><strong>{{ row.number }} · {{ row.customerNameSnapshot }}</strong>
            <small>{{ row.siteAddressSnapshot }} · {{ row.productNameSnapshot }} · {{ row.deliveredQuantity }}</small>
            <small>{{ row.deliveredValueSnapshot | currency:'INR':'symbol':'1.2-2' }} · {{ row.challanDate | date:'mediumDate' }}</small></span>
        </label>
        <fieldset class="form-grouping"><legend>Invoice details</legend>
        <label>Invoice date<input class="compact-date" type="date" [(ngModel)]="invoiceDate"></label>
        <label>Notes<textarea [(ngModel)]="notes"></textarea></label>
        <p class="notice" *ngIf="selectedIds.size">Customer billing mode: <strong>{{ selectedBillingMode() || 'Not configured or inconsistent' }}</strong>. The server validates grouping against delivery dates and sales-order references.</p>
        <label *ngIf="selectedIds.size">Billing-mode override
          <select [(ngModel)]="billingModeOverride">
            <option value="">Use customer setting</option>
            <option *ngFor="let mode of billingModes" [value]="mode">{{ mode }}</option>
          </select>
        </label>
        <label *ngIf="requiresBillingModeReason()">Override reason<textarea [(ngModel)]="billingModeOverrideReason" maxlength="1000" required></textarea></label>
        </fieldset>
        <section *ngIf="selectedIds.size" class="sub-box">
          <h3>Charges & tax controls</h3>
          <p class="muted" *ngIf="selectedTripChargeTotal() > 0">Trip waiting/part-load charges detected: {{ selectedTripChargeTotal() | currency:'INR':'symbol':'1.2-2' }} (included automatically unless overridden).</p>
          <div class="charge-row" *ngFor="let ch of draftCharges; let i = index">
            <input [(ngModel)]="ch.chargeCode" aria-label="Charge code" placeholder="Code (PUMPING/TRANSPORT)" [name]="'cc-'+i">
            <input [(ngModel)]="ch.description" aria-label="Charge description" placeholder="Description" [name]="'cd-'+i">
            <input [(ngModel)]="ch.sacCode" aria-label="Service accounting code" placeholder="SAC" [name]="'cs-'+i">
            <input type="number" min="0" step="0.01" [(ngModel)]="ch.amount" aria-label="Charge amount" placeholder="Amount" [name]="'ca-'+i">
            <input type="number" min="0" step="0.01" [(ngModel)]="ch.taxPercent" aria-label="GST percentage" placeholder="GST %" [name]="'ct-'+i">
            <button class="secondary compact" type="button" (click)="draftCharges.splice(i, 1)">Remove</button>
          </div>
          <button class="secondary compact" type="button" (click)="addDraftCharge()">Add charge line</button>
          <label>Place-of-supply override (state code, optional)<input [(ngModel)]="posOverride" maxlength="8" placeholder="Leave blank for delivery site state"></label>
          <label *ngIf="posOverride.trim()">Place-of-supply override reason<textarea [(ngModel)]="posOverrideReason" maxlength="1000"></textarea></label>
          <label>TCS applicability
            <select [(ngModel)]="tcsOverrideMode">
              <option value="">Use customer & tenant setting</option>
              <option value="apply">Apply TCS</option>
              <option value="skip">Exempt / skip TCS</option>
            </select>
          </label>
          <label *ngIf="tcsOverrideMode">TCS override reason<textarea [(ngModel)]="tcsOverrideReason" maxlength="1000"></textarea></label>
        </section>
        <footer class="transaction-actions"><span role="status">{{ selectedIds.size }} selected</span><button class="primary" type="button" [disabled]="saving() || !canCreateDraft()" (click)="createDraft()">Save draft</button></footer>
      </dialog>
      <dialog appModal class="drawer" *ngIf="detail()" aria-label="Invoice detail and preview" (cancel)="detail.set(null)" (dismiss)="detail.set(null)">
        <header><div><h2>{{ detail().invoice.number || 'Invoice draft' }}</h2></div>
          <button class="crystal-icon-button" type="button" (click)="detail.set(null)" aria-label="Close"><app-icon name="close" /></button></header>
        <p>{{ detail().invoice.customerNameSnapshot }} · {{ detail().invoice.customerGstinSnapshot || 'No GSTIN' }}</p>
        <p><span class="chip">{{ detail().invoice.taxTreatment }}</span> · Place of supply {{ detail().invoice.placeOfSupplyStateCode }}</p>
        <div class="facts"><div><small>Taxable value</small><strong>{{ detail().invoice.taxableAmount | currency:'INR':'symbol':'1.2-2' }}</strong></div>
          <div><small>CGST / SGST / IGST</small><strong>{{ detail().invoice.cgstAmount | currency:'INR':'symbol':'1.2-2' }} / {{ detail().invoice.sgstAmount | currency:'INR':'symbol':'1.2-2' }} / {{ detail().invoice.igstAmount | currency:'INR':'symbol':'1.2-2' }}</strong></div>
          <div><small>TCS (206C(1H))</small><strong>{{ (detail().invoice.tcsAmount || 0) | currency:'INR':'symbol':'1.2-2' }}</strong></div>
          <div><small>Round-off</small><strong>{{ detail().invoice.roundOffAmount | currency:'INR':'symbol':'1.2-2' }}</strong></div>
          <div><small>Invoice total</small><strong>{{ detail().invoice.totalAmount | currency:'INR':'symbol':'1.2-2' }}</strong></div>
        </div>
        <h3>Lines</h3><div class="line" *ngFor="let line of detail().lines">
          <strong>{{ line.productNameSnapshot }} · {{ line.quantity }} {{ line.unitCodeSnapshot }}</strong>
          <small>HSN {{ line.hsnCodeSnapshot }} · rate {{ line.rate }} · taxable {{ line.taxableAmount | currency:'INR':'symbol':'1.2-2' }}</small>
          <small>Challans: {{ line.challanReferencesJson }}</small>
        </div>
        <h3 *ngIf="detail().charges?.length">Charges</h3><div class="line" *ngFor="let charge of detail().charges">
          <strong>{{ charge.description }} ({{ charge.chargeCode }})</strong>
          <small>SAC {{ charge.sacCode || '—' }} · {{ charge.isWaived ? 'Waived: ' + charge.waiverReason : (charge.taxableAmount | currency:'INR':'symbol':'1.2-2') + ' + GST ' + charge.taxPercent + '%' }}</small>
        </div>
        <h3>Selected challans</h3><div class="line" *ngFor="let challan of detail().challans">
          <strong>{{ challan.number }} · {{ challan.status }}</strong><small>Quantity {{ challan.quantity }}</small>
        </div>
        <p class="notice">Consequence preview is draft-only. No voucher, receivable, GST liability, invoice number or due date has been created.</p>
        <p class="notice" *ngIf="detail().invoice.status === 'Draft' && detail().invoice.invoiceType === 'Unresolved'">Posting is blocked: configure the branch GST registration treatment so the server can choose tax invoice versus bill of supply.</p>
        <button *ngIf="detail().invoice.status === 'Draft'" class="primary" type="button" [disabled]="saving()" (click)="postInvoice()">Post invoice</button>
        <button *ngIf="detail().invoice.status === 'Draft'" class="danger" type="button" [disabled]="saving()" (click)="cancelDraft()">Cancel draft and release challans</button>
        <section *ngIf="detail().invoice.status === 'Posted'" class="cancellation">
          <h3>E-invoice IRN & E-way bill</h3>
          <p class="notice" *ngIf="detail().invoice.irn">IRN: <code>{{ detail().invoice.irn }}</code> · Status: <strong>{{ detail().invoice.eInvoiceStatus }}</strong></p>
          <p *ngIf="detail().invoice.ewayBillNumber">
            E-way bill {{ detail().invoice.ewayBillNumber }} ·
            {{ detail().invoice.ewayBillValidUntil ? (detail().invoice.ewayBillValidUntil | date:'medium':'+0530') + ' IST' : 'Validity date not recorded' }}
          </p>
          <div *ngIf="!detail().invoice.irn" class="sub-box">
            <label>IRN<input [(ngModel)]="irnForm.irn" maxlength="100"></label>
            <label>Ack number<input [(ngModel)]="irnForm.ackNumber" maxlength="64"></label>
            <label>Ack timestamp<input type="datetime-local" [(ngModel)]="irnForm.ackAt"></label>
            <label>E-way bill number (optional)<input [(ngModel)]="irnForm.ewayBillNumber" maxlength="32"></label>
            <label *ngIf="irnForm.ewayBillNumber.trim()">E-way bill valid until (IST, optional)
              <input type="datetime-local" [(ngModel)]="irnForm.ewayBillValidUntil">
            </label>
            <button class="secondary" type="button" [disabled]="saving() || !irnForm.irn.trim() || !irnForm.ackNumber.trim()" (click)="recordEInvoice()">Record IRN</button>
          </div>
          <div *ngIf="detail().invoice.irn && !detail().invoice.irnCancelledAt" class="sub-box">
            <label>Portal IRN cancellation reason<textarea [(ngModel)]="irnCancelReason" maxlength="1000"></textarea></label>
            <button class="secondary" type="button" [disabled]="saving() || !irnCancelReason.trim()" (click)="cancelIrn()">Record portal IRN cancellation</button>
          </div>
          <h3>Cancel posted invoice</h3>
        <p class="notice">Cancellation posts a linked accounting reversal and releases delivery quantities. Unallocate receipts first. An invoice with an IRN also requires a recorded portal cancellation.</p>
          <label>Reason for cancellation<textarea [(ngModel)]="cancelReason" maxlength="1000" required></textarea></label>
          <button class="danger" type="button" [disabled]="saving() || !cancelReason.trim()" (click)="cancelPostedInvoice()">Cancel invoice and reverse voucher</button>
        </section>
      </dialog>
      <dialog appModal class="drawer" *ngIf="settingsOpen()" aria-label="Tax and e-invoice settings" (cancel)="settingsOpen.set(false)" (dismiss)="settingsOpen.set(false)">
        <header><div><h2>TCS & IRN policy</h2></div>
          <button class="crystal-icon-button" type="button" (click)="settingsOpen.set(false)" aria-label="Close"><app-icon name="close" /></button></header>
        <label><input type="checkbox" [(ngModel)]="settingsForm.tcsEnabled"> Enable TCS (Sec. 206C(1H))</label>
        <label>Annual threshold (INR)<input type="number" min="0" step="0.01" [(ngModel)]="settingsForm.tcsAnnualThreshold"></label>
        <label>TCS rate (%)<input type="number" min="0" step="0.01" [(ngModel)]="settingsForm.tcsRatePercent"></label>
        <label>IRN portal cancellation window (hours)<input type="number" min="1" max="168" [(ngModel)]="settingsForm.eInvoiceCancellationWindowHours"></label>
        <button class="primary" type="button" [disabled]="saving()" (click)="saveSettings()">{{ saving() ? 'Saving settings…' : 'Save settings' }}</button>
      </dialog>
    </main>
  `,
  styles: [`
    .workspace{color:var(--ink,#292723)}
    .page-head{display:flex;justify-content:space-between;align-items:flex-start;gap:var(--space-5)}
    .eyebrow{font-size:var(--font-size-xs);letter-spacing:.12em;color:var(--brand);font-weight:700}
    h1{font-size:var(--font-page-title);margin:var(--space-1) 0}.muted,small{color:var(--text-secondary)}small{display:block;margin-top:var(--space-1)}
    .primary,.secondary,.danger{border:0;border-radius:var(--radius-md);padding:var(--space-3) var(--space-3);cursor:pointer}
    .primary{background:var(--copper-action);color:var(--text-inverse)}.secondary{background:var(--surface-hover);color:var(--text-primary)}.danger{background:var(--danger-light);color:var(--danger)}
    .notice{background:var(--info-light);padding:var(--space-3);border-radius:var(--radius-md);font-size:var(--font-size-sm);line-height:1.5}
    .error{color:var(--danger)}.success{color:var(--success)}
    .panel{margin-top:var(--space-4);background:var(--surface-raised);border:1px solid var(--border-default);border-radius:var(--radius-lg);padding:var(--space-4)}
    .table-wrap{overflow:auto}table{width:100%;border-collapse:collapse}td,th{text-align:left;padding:var(--space-3);border-bottom:1px solid var(--border-default);font-size:var(--font-size-sm)}
    th{color:var(--text-secondary);white-space:nowrap}.chip{background:var(--surface-hover);border-radius:var(--radius-md);padding:var(--space-1) var(--space-2);font-size:var(--font-size-xs)}
    .compact{padding:var(--space-2) var(--space-3);font-size:var(--font-size-xs)}.empty{padding:var(--space-4);color:var(--text-secondary)}.drawer{position:fixed;right:0;top:0;bottom:0;width:min(680px,95vw);overflow:auto;background:var(--surface-hover);padding:var(--space-6);z-index:11}
    .drawer header{display:flex;justify-content:space-between;align-items:center;border-bottom:1px solid var(--border-default);padding-bottom:16px}
    .drawer h2{margin:var(--space-1) 0}.icon{border:0;background:none;font-size:var(--font-size-3xl);cursor:pointer}.check-row,.line{display:flex;align-items:center;gap:var(--space-3);padding:var(--space-3);margin:var(--space-2) 0;background:var(--surface-raised);border:1px solid var(--border-default);border-radius:var(--radius-md)}
    .check-row>div{flex:1}.drawer label{display:grid;gap:var(--space-2);margin:var(--space-3) 0}.drawer input,.drawer textarea{padding:var(--space-3);border:1px solid var(--control-border);border-radius:var(--radius-md)}
    .facts{display:grid;grid-template-columns:1fr 1fr;gap:var(--space-3);margin:var(--space-4) 0}.facts div{padding:var(--space-3);background:var(--surface-raised);border-radius:var(--radius-md)}
    .cancellation{margin-top:var(--space-5);padding-top:12px;border-top:1px solid var(--border-default)}
    .actions-head{display:flex;gap:var(--space-2)}.sub-box{margin:var(--space-3) 0;padding:var(--space-3);background:var(--surface-raised);border:1px solid var(--border-default);border-radius:var(--radius-md)}
    .charge-row{display:grid;grid-template-columns:1fr 1.4fr .7fr .8fr .7fr auto;gap:var(--space-2);margin:var(--space-2) 0;align-items:center}
    @media(max-width:740px){.workspace{}.page-head{align-items:center}.facts{grid-template-columns:1fr}.charge-row{grid-template-columns:1fr}}
  `],
})
export class M10Page implements OnInit, OnDestroy {
  private readonly api = inject(ApiClient);
  readonly items = signal<any[]>([]);
  readonly eligible = signal<any[]>([]);
  readonly eligibilityLoading = signal(false);
  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly error = signal('');
  readonly notice = signal('');
  readonly draftOpen = signal(false);
  readonly settingsOpen = signal(false);
  readonly detail = signal<any | null>(null);
  statuses = ['Draft', 'Posted', 'Overdue', 'Paid', 'Cancelled'];
  filter = 'Draft';
  page = 1;
  readonly pageSize = 50;
  invoiceDate = new Date().toISOString().slice(0, 10);
  notes = '';
  cancelReason = '';
  irnCancelReason = '';
  billingModeOverride = '';
  billingModeOverrideReason = '';
  posOverride = '';
  posOverrideReason = '';
  tcsOverrideMode = '';
  tcsOverrideReason = '';
  draftCharges: Array<{ chargeCode: string; description: string; sacCode: string; amount: number; taxPercent: number | null }> = [];
  irnForm = this.newIrnForm();
  settingsForm = { version: 0, tcsEnabled: false, tcsAnnualThreshold: 0, tcsRatePercent: 0, eInvoiceCancellationWindowHours: 24 };
  readonly billingModes = ['PerChallan', 'Daily', 'PerOrder', 'Monthly'];
  selectedIds = new Set<string>();
  private idempotencyKey = '';

  private readonly evidenceUpdated = () => {
    this.load();
    if (this.draftOpen()) this.refreshEligible();
  };

  private readonly route = inject(ActivatedRoute, { optional: true });

  ngOnInit(): void {
    this.load();
    const record = linkedRecordId(this.route);
    if (record) this.openDetail(record);
    window.addEventListener('m08:evidence-updated', this.evidenceUpdated);
  }

  ngOnDestroy(): void {
    window.removeEventListener('m08:evidence-updated', this.evidenceUpdated);
  }

  load(): void {
    this.loading.set(true);
    this.api.get<any>(`/m10/invoices?status=${encodeURIComponent(this.filter)}&page=${this.page}&pageSize=${this.pageSize}`).subscribe({
      next: (data) => { this.items.set(data.items); this.loading.set(false); },
      error: () => { this.error.set('Invoices unavailable. Check M10 activation and your role.'); this.loading.set(false); },
    });
  }

  setFilter(status: string): void { this.filter = status; this.page = 1; this.load(); }

  openDraft(): void {
    this.selectedIds.clear();
    this.billingModeOverride = '';
    this.billingModeOverrideReason = '';
    this.posOverride = '';
    this.posOverrideReason = '';
    this.tcsOverrideMode = '';
    this.tcsOverrideReason = '';
    this.draftCharges = [];
    this.idempotencyKey = crypto.randomUUID();
    this.draftOpen.set(true);
    this.refreshEligible();
  }

  openSettings(): void {
    this.error.set('');
    this.settingsOpen.set(true);
    this.api.get<any>('/m10/settings').subscribe({
      next: (data) => {
        this.settingsForm = {
          version: data.version ?? 0,
          tcsEnabled: !!data.tcsEnabled,
          tcsAnnualThreshold: Number(data.tcsAnnualThreshold ?? 0),
          tcsRatePercent: Number(data.tcsRatePercent ?? 0),
          eInvoiceCancellationWindowHours: Number(data.eInvoiceCancellationWindowHours ?? 24),
        };
      },
      error: (err) => this.error.set(err?.error?.detail ?? 'M10 settings unavailable.'),
    });
  }

  saveSettings(): void {
    if (this.saving()) return;
    this.saving.set(true);
    this.api.put<any, any>('/m10/settings', this.settingsForm).subscribe({
      next: () => {
        this.saving.set(false);
        this.settingsOpen.set(false);
        this.notice.set('TCS and e-invoice settings saved.');
      },
      error: (err) => { this.saving.set(false); this.error.set(err?.error?.detail ?? 'Could not save invoice settings.'); },
    });
  }

  addDraftCharge(): void {
    this.draftCharges.push({ chargeCode: 'OTHER', description: '', sacCode: '', amount: 0, taxPercent: null });
  }

  selectedTripChargeTotal(): number {
    return this.eligible()
      .filter(row => this.selectedIds.has(row.challanId))
      .reduce((sum, row) => sum + Number(row.waitingCharge || 0) + Number(row.partLoadCharge || 0), 0);
  }

  refreshEligible(): void {
    this.eligibilityLoading.set(true);
    this.error.set('');
    this.api.get<any>('/m10/eligible-challans').subscribe({
      next: (data) => {
        this.eligible.set(data.items);
        this.selectedIds.clear();
        this.eligibilityLoading.set(false);
      },
      error: () => {
        this.error.set('Eligible challans are unavailable. Refresh after checking M09 and M08 access.');
        this.eligibilityLoading.set(false);
      },
    });
  }

  toggle(id: string, event: Event): void {
    const checked = (event.target as HTMLInputElement).checked;
    if (checked) this.selectedIds.add(id); else this.selectedIds.delete(id);
  }

  selectedBillingMode(): string | null {
    const selected = this.eligible().filter(row => this.selectedIds.has(row.challanId));
    if (!selected.length) return null;
    const modes = new Set(selected.map(row => row.billingMode as string | null));
    return modes.size === 1 ? (selected[0].billingMode ?? null) : null;
  }

  requiresBillingModeReason(): boolean {
    const configured = this.selectedBillingMode();
    return !!this.billingModeOverride && this.billingModeOverride !== configured;
  }

  canCreateDraft(): boolean {
    return this.selectedIds.size > 0 && this.selectedBillingMode() !== null &&
      (!this.requiresBillingModeReason() || !!this.billingModeOverrideReason.trim());
  }

  createDraft(): void {
    if (this.saving()) return;
    if (!this.canCreateDraft()) {
      this.error.set(this.selectedBillingMode()
        ? 'Provide a reason for changing the customer billing mode.'
        : 'Configure one consistent customer billing mode before creating an invoice.');
      return;
    }
    this.saving.set(true);
    this.api.post<any, any>('/m10/invoices/drafts', {
      challanIds: [...this.selectedIds], invoiceDate: this.invoiceDate, notes: this.notes,
      idempotencyKey: this.idempotencyKey,
      ...(this.billingModeOverride ? {
        billingModeOverride: this.billingModeOverride,
        billingModeOverrideReason: this.billingModeOverrideReason.trim(),
      } : {}),
      ...(this.draftCharges.length ? {
        charges: this.draftCharges.map(c => ({
          sourceTripId: null, chargeTypeId: null,
          chargeCode: c.chargeCode.trim(), description: c.description.trim(),
          sacCode: c.sacCode.trim() || null, amount: Number(c.amount || 0),
          taxPercent: c.taxPercent !== null ? Number(c.taxPercent) : null,
        })),
      } : {}),
      ...(this.posOverride.trim() ? {
        placeOfSupplyStateCodeOverride: this.posOverride.trim(),
        placeOfSupplyOverrideReason: this.posOverrideReason.trim(),
      } : {}),
      ...(this.tcsOverrideMode ? {
        tcsOverrideApply: this.tcsOverrideMode === 'apply',
        tcsOverrideReason: this.tcsOverrideReason.trim(),
      } : {}),
    }).subscribe({
      next: (result) => {
        this.saving.set(false); this.draftOpen.set(false);
        this.notice.set('Invoice draft saved. Review the persisted draft and any server-side posting prerequisites.');
        this.load();
        this.openDetail(result.invoiceId);
      },
      error: (error) => { this.saving.set(false); this.error.set(error?.error?.detail ?? 'Invoice draft could not be created.'); },
    });
  }

  openDetail(id: string): void {
    if (this.detail()?.invoice.invoiceId !== id) this.irnForm = this.newIrnForm();
    this.api.get<any>(`/m10/invoices/${id}`).subscribe({
      next: (data) => this.detail.set(data),
      error: () => this.error.set('Invoice detail is unavailable.'),
    });
  }

  postInvoice(): void {
    if (this.saving()) return;
    const invoice = this.detail()?.invoice;
    if (!invoice) return;
    this.saving.set(true);
    this.api.post<any, any>(`/m10/invoices/${invoice.invoiceId}/post`, {
      version: invoice.version, reason: 'Posted after invoice preview review',
    }).subscribe({
      next: (result) => { this.saving.set(false); this.notice.set(`Invoice ${result.number} posted to M12.`); this.openDetail(invoice.invoiceId); this.load(); },
      error: (error) => { this.saving.set(false); this.error.set(error?.error?.detail ?? 'Invoice could not be posted.'); },
    });
  }
  cancelDraft(): void {
    const draft = this.detail()?.invoice;
    if (!draft) return;
    this.saving.set(true);
    this.api.post<any, any>(`/m10/invoices/${draft.invoiceId}/cancel-draft`, {
      version: draft.version, reason: 'Draft cancelled by authorized user',
    }).subscribe({
      next: () => {
        this.saving.set(false); this.detail.set(null);
        this.notice.set('Draft cancelled; linked challans have been released.'); this.load();
      },
      error: (error) => { this.saving.set(false); this.error.set(error?.error?.detail ?? 'Draft cancellation failed.'); },
    });
  }

  recordEInvoice(): void {
    const invoice = this.detail()?.invoice;
    if (this.saving() || !invoice || !this.irnForm.irn.trim() || !this.irnForm.ackNumber.trim()) return;
    const ackAt = new Date(this.irnForm.ackAt);
    const ewayBillNumber = this.irnForm.ewayBillNumber.trim() || null;
    const validity = ewayBillNumber && this.irnForm.ewayBillValidUntil
      ? new Date(this.irnForm.ewayBillValidUntil + '+05:30') : null;
    if (!Number.isFinite(ackAt.getTime()) || validity && !Number.isFinite(validity.getTime())) {
      this.error.set('Enter a valid acknowledgement timestamp and e-way bill validity if supplied.');
      return;
    }
    this.error.set('');
    this.saving.set(true);
    this.api.post<any, any>(`/m10/invoices/${invoice.invoiceId}/einvoice`, {
      version: invoice.version,
      irn: this.irnForm.irn.trim(),
      ackNumber: this.irnForm.ackNumber.trim(),
      ackAt: ackAt.toISOString(),
      ewayBillNumber,
      ewayBillValidUntil: validity?.toISOString() ?? null,
    }).subscribe({
      next: () => {
        this.saving.set(false);
        this.notice.set('E-invoice IRN recorded.');
        this.openDetail(invoice.invoiceId);
        this.load();
      },
      error: (err) => { this.saving.set(false); this.error.set(err?.error?.detail ?? 'Could not record IRN.'); },
    });
  }

  private newIrnForm() {
    return { irn: '', ackNumber: '', ackAt: new Date().toISOString().slice(0, 16), ewayBillNumber: '', ewayBillValidUntil: '' };
  }

  cancelIrn(): void {
    const invoice = this.detail()?.invoice;
    const reason = this.irnCancelReason.trim();
    if (!invoice || !reason) return;
    this.saving.set(true);
    this.api.post<any, any>(`/m10/invoices/${invoice.invoiceId}/einvoice/cancel`, {
      version: invoice.version, reason,
    }).subscribe({
      next: () => {
        this.saving.set(false);
        this.irnCancelReason = '';
        this.notice.set('Portal IRN cancellation recorded. Invoice can now be cancelled.');
        this.openDetail(invoice.invoiceId);
        this.load();
      },
      error: (err) => { this.saving.set(false); this.error.set(err?.error?.detail ?? 'Portal IRN cancellation failed.'); },
    });
  }

  cancelPostedInvoice(): void {
    const invoice = this.detail()?.invoice;
    const reason = this.cancelReason.trim();
    if (!invoice || invoice.status !== 'Posted' || !reason) return;
    this.saving.set(true);
    this.api.post<any, any>(`/m10/invoices/${invoice.invoiceId}/cancel`, {
      version: invoice.version, reason,
    }).subscribe({
      next: (result) => {
        this.saving.set(false);
        this.cancelReason = '';
        this.notice.set(`Invoice cancelled. Reversal voucher ${result.reversalVoucherNumber} posted; ${result.releasedChallanCount} challan(s) released.`);
        this.openDetail(invoice.invoiceId);
        this.load();
      },
      error: (error) => {
        this.saving.set(false);
        this.error.set(error?.error?.detail ?? 'Posted invoice cancellation failed.');
      },
    });
  }
}
