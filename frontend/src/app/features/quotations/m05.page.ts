import { linkedRecordId } from '../../core/layout/linked-record';
import { CommonModule } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { finalize } from 'rxjs';
import { SearchSelectComponent } from '../../shared/ui/search-select.component';
import { IconComponent } from '../../shared/ui/icon.component';
import { ModalDialogDirective } from '../../shared/ui/modal-dialog.directive';
import { GuidedWorkflowComponent } from '../../shared/ui/guided-workflow.component';
import { ApiClient } from '../../core/api/api-client.service';
import { M03CreateInContextDrawerComponent } from '../masters/m03-create-in-context-drawer.component';
import { contextualMasterAccess } from '../masters/contextual-master-access';

type QuoteMasterTarget =
  | { resource: 'customer' | 'site' | 'contact' }
  | { resource: 'product'; lineIndex: number };

@Component({
  selector: 'app-m05-page',
  standalone: true,
  imports: [CommonModule, FormsModule, IconComponent, ModalDialogDirective, SearchSelectComponent, GuidedWorkflowComponent, M03CreateInContextDrawerComponent],
  template: `
    <main class="workspace">
      <header class="page-head">
        <div><h1>Quotations</h1><p class="muted">Prepare customer offers from approved product rates and tax rules.</p></div>
        <button class="primary" type="button" (click)="openNew()">＋ New quotation</button>
      </header>
      <div class="toolbar">
        <div class="filters">
          <input type="search" aria-label="Search quotations" placeholder="Search quote or customer" [(ngModel)]="search" (keyup.enter)="load()">
          <select aria-label="Filter quotation status" [(ngModel)]="statusFilter" (change)="load()">
            <option value="">All statuses</option><option *ngFor="let status of statuses" [value]="status">{{ status }}</option>
          </select><button class="secondary" (click)="load()">Apply</button>
        </div>
      </div>
      <p class="error" role="alert" *ngIf="error()">{{ error() }}</p>
      <p class="loading" role="status" *ngIf="loading()">Loading quotations…</p>
      <section class="crystal-table-region" role="region" aria-label="Quotations" tabindex="0" *ngIf="!loading()">
        <table><thead><tr><th>Quotation</th><th>Customer</th><th>Revision</th><th>Status</th><th>Valid until</th><th class="numeric">Total</th><th>Actions</th></tr></thead>
          <tbody><tr *ngFor="let row of rows()">
            <td><button class="text-button" (click)="openDetail(row)">{{ row.number || 'Draft' }}</button><small>{{ row.priceBasis }} · {{ row.createdAt | date:'mediumDate' }}</small></td>
            <td>{{ row.customerNameSnapshot }}</td><td>v{{ row.revisionNumber }}</td>
            <td><span class="chip" [attr.data-status]="row.status">{{ row.status }}</span></td>
            <td>{{ row.validUntil | date:'mediumDate' }}</td><td class="numeric">{{ row.total | currency:'INR':'symbol':'1.2-2' }}</td>
            <td><button *ngIf="row.status === 'Approved'" class="secondary compact" (click)="issue(row)">Issue</button></td>
          </tr></tbody>
        </table>
        <div class="empty" *ngIf="!rows().length">No quotations match these filters.</div>
      </section>
      <dialog appModal class="drawer editor" *ngIf="creating()" aria-labelledby="quote-editor-title" (cancel)="creating.set(false)" (dismiss)="creating.set(false)">
        <header><div><p class="eyebrow">{{ fromEnquiryId ? 'ENQUIRY HANDOFF' : 'DIRECT QUOTE' }}</p><h2 id="quote-editor-title">{{ fromEnquiryId ? 'Create from enquiry' : 'New quotation' }}</h2></div><button type="button" class="crystal-icon-button" (click)="creating.set(false)" aria-label="Close quotation form"><app-icon name="close" /></button></header>
        <p class="notice" *ngIf="fromEnquiryId">Enquiry data is copied as a snapshot. The source enquiry is not overwritten.</p>
        <app-guided-workflow
          [nextStep]="!fromEnquiryId && !draft.customerPartyId ? 'Choose a customer.'
            : !fromEnquiryId && !draft.lines[0]?.productId ? 'Add the requested products and quantities.'
            : !draft.validUntil || !draft.placeOfSupplyStateCode ? 'Set the validity date and place of supply.'
            : !draft.deliveryTerms || !draft.termsAndConditions ? 'Complete the terms.'
            : 'Review and save the quotation.'"
          help="Saving checks approved rates and GST. Issue the quotation after any required approval." />
        <form (ngSubmit)="save()" [attr.aria-busy]="saving()">
          <ng-container *ngIf="!fromEnquiryId">
            <fieldset class="field-section parties"><legend>Customer and site</legend>
              <div class="master-field">
                <app-search-select label="Customer" name="customer" [options]="customerOptions()"
                  placeholder="Select customer" [(ngModel)]="draft.customerPartyId" (ngModelChange)="customerChanged()" [required]="true" />
                <button *ngIf="canCreateMasters()" type="button" class="secondary compact" (click)="masterTarget.set({resource: 'customer'})">New customer</button>
              </div>
              <div class="master-field">
                <label>Site<select name="site" [(ngModel)]="draft.siteId" (change)="siteChanged()"><option value="">No site</option><option *ngFor="let site of customerSites()" [value]="site.siteId">{{ site.name }}</option></select></label>
                <button *ngIf="canCreateMasters()" type="button" class="secondary compact" [disabled]="!draft.customerPartyId"
                  (click)="masterTarget.set({resource: 'site'})">New site</button>
              </div>
              <div class="master-field">
                <label>Contact<select name="contact" [(ngModel)]="draft.contactId"><option value="">No contact</option><option *ngFor="let contact of customerContacts()" [value]="contact.contactId">{{ contact.name }}</option></select></label>
                <button *ngIf="canCreateMasters()" type="button" class="secondary compact" [disabled]="!draft.customerPartyId"
                  (click)="masterTarget.set({resource: 'contact'})">New contact</button>
              </div>
            </fieldset>
            <fieldset class="field-section"><legend>Products and quantities</legend>
            <section class="quote-line" *ngFor="let line of draft.lines; let i = index">
              <header><h3>Product line {{ i + 1 }}</h3><button *ngIf="draft.lines.length > 1" type="button" class="secondary compact" (click)="removeLine(i)">Remove</button></header>
              <app-search-select label="Product" [name]="'product'+i" [options]="productOptions()"
                placeholder="Select product" [(ngModel)]="line.productId" (ngModelChange)="lineProductChanged(i)" [required]="true" />
              <button *ngIf="canCreateMasters()" type="button" class="secondary compact" [attr.aria-label]="'New product for line ' + (i + 1)"
                (click)="masterTarget.set({resource: 'product', lineIndex: i})">New product</button>
              <ng-container *ngIf="productForLine(line)?.category === 'RMC'">
                <p class="notice">Choose the approved rate card for the specified grade, slump, admixture and pump.</p>
                <label>RMC grade<select [name]="'rmcGrade' + i" [(ngModel)]="line.rmcGrade" (change)="lineRmcGradeChanged(i)"><option value="">Select grade</option><option *ngFor="let grade of lineRmcGrades(i)" [value]="grade">{{ grade }}</option></select></label>
                <label>Slump band<select [name]="'rmcSlump' + i" [(ngModel)]="line.rmcSlumpBand"><option value="">Select slump</option><option *ngFor="let value of lineRmcValues(i, 'slumpBand')" [value]="value">{{ value }}</option></select></label>
                <label>Admixture<select [name]="'rmcAdmixture' + i" [(ngModel)]="line.rmcAdmixtureCode"><option value="">Select admixture</option><option *ngFor="let value of lineRmcValues(i, 'admixtureCode')" [value]="value">{{ value }}</option></select></label>
                <label>Pump type<select [name]="'rmcPump' + i" [(ngModel)]="line.rmcPumpType"><option value="">Select pump type</option><option *ngFor="let value of lineRmcValues(i, 'pumpType')" [value]="value">{{ value }}</option></select></label>
              </ng-container>
              <div class="line-numbers"><label>Quantity<input [name]="'quantity' + i" type="number" min="0.001" step="0.001" [(ngModel)]="line.quantity" required></label><label>Unit<input [name]="'unit' + i" [value]="line.unitCode" readonly></label>
              <label>Discount %<input [name]="'discount' + i" type="number" min="0" max="100" step="0.0001" [(ngModel)]="line.discountPercent"></label></div>
            </section>
            <button type="button" class="secondary" (click)="addLine()">＋ Add product line</button>
            </fieldset>
          </ng-container>
          <fieldset class="field-section charge-editor"><legend>Additional charges</legend>
            <div class="charge-row" *ngFor="let charge of draft.charges; let i = index">
              <label>Charge type<select [name]="'chargeType' + i" [(ngModel)]="charge.chargeTypeId"><option value="">Unclassified charge (0% tax)</option><option *ngFor="let type of chargeTypes()" [value]="type.chargeTypeId">{{ type.name }} · {{ type.defaultTaxRatePercent }}%</option></select></label>
              <label>Description<input [name]="'chargeDescription' + i" [(ngModel)]="charge.description" maxlength="200" required></label>
              <label>Amount<input [name]="'chargeAmount' + i" type="number" min="0" step="0.01" [(ngModel)]="charge.amount" required></label>
              <button type="button" class="secondary compact" (click)="removeCharge(i)" aria-label="Remove charge">Remove</button>
            </div>
            <button type="button" class="secondary" (click)="addCharge()">＋ Add charge</button>
          </fieldset>
          <fieldset class="field-section terms-grid"><legend>Pricing and validity</legend>
          <label>Price basis<select name="basis" [(ngModel)]="draft.priceBasis"><option>ExPlant</option><option>Delivered</option><option>Site</option></select></label><label>Valid until<input name="validUntil" type="date" [(ngModel)]="draft.validUntil" required></label>
          <label>Place of supply state code<input name="placeOfSupply" [(ngModel)]="draft.placeOfSupplyStateCode" maxlength="2" inputmode="numeric" placeholder="e.g. 27" required></label>
          <label>Payment terms<select name="paymentTerm" [(ngModel)]="draft.paymentTermId"><option value="">Customer default</option><option *ngFor="let term of paymentTerms()" [value]="term.paymentTermId">{{ term.name }} · {{ term.dueDays }} days</option></select></label>
          </fieldset>
          <fieldset class="field-section terms-grid"><legend>Terms and notes</legend>
          <label class="full">Delivery terms<textarea name="deliveryTerms" [(ngModel)]="draft.deliveryTerms" maxlength="2000" required></textarea></label>
          <label class="full">Terms and conditions<textarea name="terms" [(ngModel)]="draft.termsAndConditions" maxlength="8000" required></textarea></label>
          <label class="full">Internal notes<textarea name="notes" [(ngModel)]="draft.internalNotes" maxlength="4000"></textarea></label>
          </fieldset>
          <p class="notice notice-info">The saved quotation shows approved rates and GST totals.</p>
          <p class="error" role="alert" *ngIf="error()">{{ error() }}</p>
          <footer><button type="button" class="secondary" (click)="creating.set(false)">Cancel</button><button class="primary" type="submit" [disabled]="saving()">{{ saving() ? 'Saving…' : 'Save quotation' }}</button></footer>
        </form>
      </dialog>
      @if (creating() && masterTarget(); as target) {
        <app-m03-create-in-context-drawer [open]="true" [resource]="target.resource"
          [context]="masterContext(target)" (created)="selectCreatedMaster(target, $event)"
          (closed)="masterTarget.set(null)" />
      }
      <dialog appModal class="drawer detail" *ngIf="detail()" aria-labelledby="quote-detail-title" (cancel)="detail.set(null)" (dismiss)="detail.set(null)">
        <header><div><p class="eyebrow">{{ detail()?.number || 'DRAFT' }} · REVISION {{ detail()?.revisionNumber }}</p><h2 id="quote-detail-title">{{ detail()?.customerNameSnapshot }}</h2></div><button type="button" class="crystal-icon-button" (click)="detail.set(null)" aria-label="Close quotation details"><app-icon name="close" /></button></header>
        <p><span class="chip" [attr.data-status]="detail()?.status">{{ detail()?.status }}</span> · {{ detail()?.priceBasis }} · Valid to {{ detail()?.validUntil | date:'mediumDate' }}</p>
        <p *ngIf="detail()?.sourceEnquiryId">Source enquiry: {{ detail()?.sourceEnquiryId }}</p>
        <p class="notice" *ngIf="detail()?.approvalStatus === 'Pending'">Awaiting approval before issue.</p>
        <p class="error" *ngIf="detail()?.approvalStatus === 'Rejected'">Approval was rejected. Revise the quotation before issue.</p>
        <h3>Commercial terms</h3><p>{{ detail()?.deliveryTerms }}</p><p>{{ detail()?.termsAndConditions }}</p>
        <h3>Lines</h3><div class="line" *ngFor="let line of detail()?.lines">
          <strong>{{ line.description }}</strong><small>{{ line.quantity }} {{ line.unitCode }} × {{ line.rate | number:'1.2-4' }} · Discount {{ line.discountPercent }}%</small>
          <small>GST {{ line.gstPercent }}% · tax {{ line.taxAmount | currency:'INR':'symbol':'1.2-2' }}</small>
          <small>Converted {{ line.consumedQuantity || 0 }} · remaining {{ line.remainingQuantity ?? line.quantity }} {{ line.unitCode }}</small>
          <b>{{ line.total | currency:'INR':'symbol':'1.2-2' }}</b>
        </div>
        <h3>Charges</h3><div class="line" *ngFor="let charge of detail()?.charges"><strong>{{ charge.description }}</strong><small>{{ charge.amount | currency:'INR':'symbol':'1.2-2' }} · GST {{ charge.taxRatePercent }}% · CGST {{ charge.cgstAmount | currency:'INR':'symbol':'1.2-2' }} · SGST {{ charge.sgstAmount | currency:'INR':'symbol':'1.2-2' }} · IGST {{ charge.igstAmount | currency:'INR':'symbol':'1.2-2' }}</small><b>{{ charge.total | currency:'INR':'symbol':'1.2-2' }}</b></div>
        <div class="summary"><p>Subtotal <b>{{ detail()?.subtotal | currency:'INR':'symbol':'1.2-2' }}</b></p><p>Discount <b>{{ detail()?.discountTotal | currency:'INR':'symbol':'1.2-2' }}</b></p><p>Charges <b>{{ detail()?.chargesTotal | currency:'INR':'symbol':'1.2-2' }}</b></p><p>Tax <b>{{ detail()?.taxTotal | currency:'INR':'symbol':'1.2-2' }}</b></p><p class="grand">Total <b>{{ detail()?.total | currency:'INR':'symbol':'1.2-2' }}</b></p></div>
        <div class="action-row"><button class="secondary" (click)="print(detail())">Print / Save PDF</button><button class="secondary" *ngIf="detail()?.status === 'Approved'" (click)="issue(detail())">Issue quotation</button><button class="secondary" *ngIf="detail()?.status === 'Sent'" (click)="revise(detail())">Revise</button><button class="secondary" *ngIf="detail()?.status !== 'Cancelled' && detail()?.status !== 'Revised'" (click)="clone(detail())">Clone</button><button class="danger" *ngIf="['Draft','Approved','Pending approval','Sent'].includes(detail()?.status)" (click)="cancel(detail())">Cancel</button></div>
        @if (detail()?.canShare) {
          <button class="secondary" type="button" [disabled]="sharing()" (click)="openWhatsAppShare()">Share via WhatsApp</button>
          @if (whatsAppHref()) {
            <a [href]="whatsAppHref()" target="_blank" rel="noopener noreferrer">Continue to WhatsApp</a>
          }
          @if (shareError()) { <p role="alert">{{ shareError() }}</p> }
        }
        <h3>Sales orders created</h3>
        <p *ngFor="let order of detail()?.createdOrders">{{ order.number }} · {{ order.status }} · {{ order.total | currency:'INR':'symbol':'1.2-2' }}</p>
        <p *ngIf="!detail()?.createdOrders?.length" class="notice">No sales orders have been created from this quotation.</p>
        <h3>Audit timeline</h3><div class="timeline" *ngFor="let item of detail()?.activities"><b>{{ item.action }}</b><small>{{ item.at | date:'medium' }}</small></div>
      </dialog>
    </main>
  `,
  styleUrl: './m05.page.scss',
  styles: `.master-field { display: grid; gap: var(--space-2); min-width: 0; } .master-field > button { justify-self: start; }`,
})
export class M05Page implements OnInit {
  private readonly api = inject(ApiClient);
  private readonly route = inject(ActivatedRoute);
  readonly rows = signal<any[]>([]);
  readonly customers = signal<any[]>([]);
  readonly sites = signal<any[]>([]);
  readonly contacts = signal<any[]>([]);
  readonly products = signal<any[]>([]);
  protected readonly customerOptions = computed(() => this.customers().map(customer => ({
    value: customer.partyId, label: customer.tradeName || customer.legalName,
  })));
  protected readonly productOptions = computed(() => this.products().map(product => ({
    value: product.productId, label: product.name + ' · ' + product.baseUnitCode,
  })));
  readonly chargeTypes = signal<any[]>([]);
  private rmcCardsByLine: Record<number, any[]> = {};
  readonly paymentTerms = signal<any[]>([]);
  readonly detail = signal<any | null>(null);
  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly creating = signal(false);
  protected readonly canCreateMasters = contextualMasterAccess();
  readonly masterTarget = signal<QuoteMasterTarget | null>(null);
  readonly error = signal('');
  readonly statuses = ['Draft', 'Pending approval', 'Approved', 'Sent', 'Accepted', 'Rejected', 'Expired', 'Revised', 'Cancelled'];
  search = '';
  statusFilter = '';
  page = 1;
  fromEnquiryId = '';
  draft: any = this.emptyDraft();

  ngOnInit(): void {
    this.load();
    const record = linkedRecordId(this.route);
    if (record) this.openDetail({ quotationId: record });
    this.api.get<any[]>('/m03/parties?role=Customer').subscribe({ next: (rows) => this.customers.set(rows), error: () => this.error.set('Customer lookup is unavailable.') });
    this.api.get<any[]>('/m03/sites').subscribe({ next: (rows) => this.sites.set(rows), error: () => undefined });
    this.api.get<any[]>('/m03/contacts').subscribe({ next: (rows) => this.contacts.set(rows), error: () => undefined });
    this.api.get<any[]>('/m03/products?includeInactive=false').subscribe({ next: (rows) => this.products.set(rows), error: () => undefined });
    this.api.get<any[]>('/m03/payment-terms?includeInactive=false').subscribe({ next: (rows) => this.paymentTerms.set(rows), error: () => undefined });
    this.api.get<any[]>('/m03/charge-types?includeInactive=false').subscribe({ next: (rows) => this.chargeTypes.set(rows), error: () => undefined });
    this.route.queryParamMap.subscribe((params) => {
      const id = params.get('fromEnquiry');
      if (id && id !== this.fromEnquiryId) { this.fromEnquiryId = id; this.openNew(); }
    });
  }

  load(): void {
    this.loading.set(true); this.error.set('');
    const params = new URLSearchParams({ page: String(this.page), pageSize: '50' });
    if (this.search.trim()) params.set('q', this.search.trim());
    if (this.statusFilter) params.set('status', this.statusFilter);
    this.api.get<any>(`/m05/quotations?${params}`).subscribe({
      next: (response) => { this.rows.set(response.rows ?? []); this.loading.set(false); },
      error: (error) => { this.error.set(error?.error?.detail ?? 'Could not load quotations. Check M05 access.'); this.loading.set(false); },
    });
  }

  openNew(): void {
    this.error.set('');
    this.masterTarget.set(null);
    this.draft = this.emptyDraft();
    if (this.fromEnquiryId) {
      this.api.get<any>(`/m04/enquiries/${this.fromEnquiryId}`).subscribe({
        next: (detail) => {
          const enquiry = detail.enquiry;
          this.draft.customerPartyId = enquiry.customerPartyId ?? '';
          this.draft.siteId = enquiry.siteId ?? '';
          this.draft.contactId = enquiry.contactId ?? '';
          this.draft.branchId = enquiry.branchId ?? '';
          const site = this.sites().find((x) => x.siteId === enquiry.siteId);
          const customer = this.customers().find((x) => x.partyId === enquiry.customerPartyId);
          this.draft.placeOfSupplyStateCode = site?.stateCode ?? customer?.stateCode ?? '';
          this.creating.set(true);
        },
        error: (error) => this.error.set(error?.error?.detail ?? 'The source enquiry could not be loaded.'),
      });
    } else {
      this.creating.set(true);
    }
  }

  customerSites(): any[] { return this.sites().filter((x) => x.customerPartyId === this.draft.customerPartyId); }
  customerContacts(): any[] { return this.contacts().filter((x) => x.partyId === this.draft.customerPartyId); }

  masterContext(target: QuoteMasterTarget): Record<string, unknown> {
    if (target.resource === 'site') return { customerPartyId: this.draft.customerPartyId };
    if (target.resource === 'contact') return { partyId: this.draft.customerPartyId };
    return {};
  }

  selectCreatedMaster(target: QuoteMasterTarget, row: Record<string, unknown>): void {
    switch (target.resource) {
      case 'customer':
        this.customers.update(rows => [...rows, row]);
        this.draft.customerPartyId = row['partyId'];
        this.customerChanged();
        break;
      case 'site':
        this.sites.update(rows => [...rows, row]);
        this.draft.siteId = row['siteId'];
        this.siteChanged();
        break;
      case 'contact':
        this.contacts.update(rows => [...rows, row]);
        this.draft.contactId = row['contactId'];
        break;
      case 'product':
        this.products.update(rows => [...rows, row]);
        this.draft.lines[target.lineIndex].productId = row['productId'];
        this.lineProductChanged(target.lineIndex);
        break;
    }
  }
  customerChanged(): void {
    this.draft.siteId = ''; this.draft.contactId = ''; this.draft.branchId = '';
    const customer = this.customers().find((x) => x.partyId === this.draft.customerPartyId);
    this.draft.placeOfSupplyStateCode = customer?.stateCode ?? '';
  }
  siteChanged(): void {
    const site = this.customerSites().find((x) => x.siteId === this.draft.siteId);
    this.draft.branchId = site?.branchId ?? '';
    this.draft.placeOfSupplyStateCode = site?.stateCode ?? this.draft.placeOfSupplyStateCode;
  }
  addLine(): void {
    if (this.draft.lines.length < 100) this.draft.lines.push(this.emptyLine());
  }

  removeLine(index: number): void {
    this.draft.lines.splice(index, 1);
    this.rmcCardsByLine = {};
  }

  lineProductChanged(index: number): void {
    const line = this.draft.lines[index];
    const product = this.products().find((x) => x.productId === line.productId);
    line.unitCode = product?.baseUnitCode ?? '';
    line.rmcGrade = ''; line.rmcSlumpBand = ''; line.rmcAdmixtureCode = ''; line.rmcPumpType = '';
    this.rmcCardsByLine[index] = [];
    if (product?.category === 'RMC')
      this.api.get<any[]>(`/m03/rmc-rate-cards?productId=${encodeURIComponent(line.productId)}`)
        .subscribe({ next: (rows) => { this.rmcCardsByLine[index] = rows; }, error: () => this.error.set('RMC rate-card lookup is unavailable.') });
  }

  productForLine(line: any): any { return this.products().find((x) => x.productId === line.productId); }
  lineRmcGrades(index: number): string[] { return [...new Set((this.rmcCardsByLine[index] ?? []).map((x) => x.grade))].sort(); }
  lineRmcValues(index: number, field: 'slumpBand' | 'admixtureCode' | 'pumpType'): string[] {
    const line = this.draft.lines[index];
    return [...new Set((this.rmcCardsByLine[index] ?? []).filter((x) => !line.rmcGrade || x.grade === line.rmcGrade).map((x) => x[field]))].filter(Boolean).sort();
  }
  lineRmcGradeChanged(index: number): void {
    const line = this.draft.lines[index];
    const match = (this.rmcCardsByLine[index] ?? []).find((x) => x.grade === line.rmcGrade);
    line.rmcSlumpBand = match?.slumpBand ?? '';
    line.rmcAdmixtureCode = match?.admixtureCode ?? '';
    line.rmcPumpType = match?.pumpType ?? '';
  }

  save(): void {
    if (this.saving()) return;
    const lines = this.draft.lines?.length ? this.draft.lines : [{
      productId: this.draft.productId, quantity: this.draft.quantity, unitCode: this.draft.unitCode,
      discountPercent: this.draft.discountPercent, rmcGrade: this.draft.rmcGrade,
      rmcSlumpBand: this.draft.rmcSlumpBand, rmcAdmixtureCode: this.draft.rmcAdmixtureCode,
      rmcPumpType: this.draft.rmcPumpType,
    }];
    if (!this.draft.validUntil || !this.draft.placeOfSupplyStateCode ||
      (!this.fromEnquiryId && (!this.draft.customerPartyId || lines.length === 0 ||
        lines.some((line: any) => !line.productId || !line.unitCode || Number(line.quantity) <= 0)))) {
      this.error.set('Complete customer, each product line, validity and place-of-supply fields.'); return;
    }
    this.saving.set(true); this.error.set('');
    const terms = {
      priceBasis: this.draft.priceBasis, validUntil: this.draft.validUntil,
      paymentTermId: this.draft.paymentTermId || null,
      placeOfSupplyStateCode: this.draft.placeOfSupplyStateCode,
      deliveryTerms: this.draft.deliveryTerms || 'As mutually agreed',
      termsAndConditions: this.draft.termsAndConditions || 'Prices are valid until the date shown.',
      internalNotes: this.draft.internalNotes || '', idempotencyKey: crypto.randomUUID(),
    };
    const body = this.fromEnquiryId ? { ...terms, discountPercent: Number(this.draft.discountPercent || 0) } : {
      customerPartyId: this.draft.customerPartyId, siteId: this.draft.siteId || null,
      contactId: this.draft.contactId || null, branchId: this.draft.branchId || null,
      ...terms,
      lines: lines.map((line: any) => ({ productId: line.productId, quantity: Number(line.quantity),
        unitCode: line.unitCode, rate: null, discountPercent: Number(line.discountPercent || 0),
        rmcGrade: line.rmcGrade || null, rmcSlumpBand: line.rmcSlumpBand || null,
        rmcAdmixtureCode: line.rmcAdmixtureCode || null, rmcPumpType: line.rmcPumpType || null })),
      charges: this.draft.charges.map((charge: any) => ({
        chargeTypeId: charge.chargeTypeId || null, description: charge.description,
        amount: Number(charge.amount),
      })),
    };
    const path = this.fromEnquiryId
      ? `/m05/quotations/from-enquiry/${this.fromEnquiryId}`
      : '/m05/quotations';
    this.api.post<any, any>(path, body).subscribe({
      next: (result) => { this.saving.set(false); this.creating.set(false); this.load(); this.openDetail({ quotationId: result.quotationId }); },
      error: (error) => { this.saving.set(false); this.error.set(error?.error?.detail ?? 'Quotation could not be saved.'); },
    });
  }

  openDetail(row: any): void {
    if (!row?.quotationId) return;
    this.whatsAppHref.set(null);
    this.shareError.set('');
    this.api.get<any>(`/m05/quotations/${row.quotationId}`).subscribe({
      next: (result) => this.detail.set(result),
      error: (error) => this.error.set(error?.error?.detail ?? 'Could not load quotation details.'),
    });
  }

  issue(row: any): void {
    this.whatsAppHref.set(null);
    this.api.post<any, object>(`/m05/quotations/${row.quotationId}/issue`, {}).subscribe({
      next: () => {
        this.error.set('Quotation issued.');
        this.load();
        this.openDetail(row);
      },
      error: (error) => this.error.set(error?.error?.detail ?? 'Quotation issue was rejected.'),
    });
  }

  readonly whatsAppHref = signal<string | null>(null);
  readonly sharing = signal(false);
  readonly shareError = signal('');

  openWhatsAppShare(): void {
    const quote = this.detail();
    if (!quote?.canShare || this.sharing()) return;
    this.sharing.set(true);
    this.shareError.set('');
    this.whatsAppHref.set(null);
    this.api.post<{ mobile: string; customerLink: string }, object>(
      `/m05/quotations/${quote.quotationId}/whatsapp-share`, {}).subscribe({
      next: ({ mobile, customerLink }) => {
        this.sharing.set(false);
        if (this.detail()?.quotationId !== quote.quotationId ||
            !/^[1-9][0-9]{7,14}$/.test(mobile) || !/^\/public\/quotes\/[A-Za-z0-9_-]+$/.test(customerLink)) return;
        const quoteUrl = new URL(customerLink, window.location.origin);
        const share = new URL(`https://wa.me/${mobile}`);
        share.searchParams.set('text', quoteUrl.href);
        this.whatsAppHref.set(share.href);
      },
      error: response => {
        this.sharing.set(false);
        this.shareError.set(response?.error?.detail || 'The quote link or consenting contact is unavailable.');
      },
    });
  }

  cancel(row: any): void {
    this.api.post<any, object>(`/m05/quotations/${row.quotationId}/cancel`, {}).subscribe({
      next: () => { this.detail.set(null); this.load(); },
      error: (error) => this.error.set(error?.error?.detail ?? 'Quotation could not be cancelled.'),
    });
  }

  print(row: any): void {
    this.api.getText(`/m05/quotations/${row.quotationId}/print`).subscribe({
      next: (html) => {
        const url = URL.createObjectURL(new Blob([html], { type: 'text/html' }));
        const popup = window.open(url, '_blank', 'noopener');
        if (!popup) this.error.set('Allow pop-ups to open the print view.');
        window.setTimeout(() => URL.revokeObjectURL(url), 60_000);
      },
      error: (error) => this.error.set(error?.error?.detail ?? 'Print view could not be opened.'),
    });
  }

  addCharge(): void {
    if (this.draft.charges.length < 100) this.draft.charges.push({ description: '', amount: 0 });
  }

  removeCharge(index: number): void { this.draft.charges.splice(index, 1); }

  revise(row: any): void {
    if (this.saving()) return;
    const quote = this.detail();
    if (!quote || quote.quotationId !== row.quotationId) { this.openDetail(row); return; }
    if (!window.confirm('Create a new revision? M03 prices and tax will be re-resolved for today.')) return;
    this.saving.set(true);
    const request = this.quoteWrite(quote);
    this.api.post<any, any>(`/m05/quotations/${quote.quotationId}/revise`, request)
      .pipe(finalize(() => this.saving.set(false))).subscribe({
      next: (result) => {
        this.error.set('Revision created. Review the new server-resolved rates before issuing.');
        this.load(); this.openDetail({ quotationId: result.quotationId });
      },
      error: (error) => this.error.set(error?.error?.detail ?? 'Quotation revision could not be created.'),
    });
  }

  clone(row: any): void {
    this.api.get<any>(`/m05/quotations/${row.quotationId}`).subscribe({
      next: (quote) => {
        this.error.set('');
        this.detail.set(null);
        this.fromEnquiryId = '';
        this.draft = {
          customerPartyId: quote.customerPartyId, siteId: quote.siteId ?? '',
          contactId: quote.contactId ?? '', branchId: quote.branchId ?? '',
          lines: (quote.lines ?? []).map((line: any) => ({
            productId: line.productId, quantity: line.quantity, unitCode: line.unitCode,
            rmcGrade: line.rmcGrade ?? '', rmcSlumpBand: line.rmcSlumpBand ?? '',
            rmcAdmixtureCode: line.rmcAdmixtureCode ?? '', rmcPumpType: line.rmcPumpType ?? '',
            discountPercent: line.discountPercent ?? 0,
          })), priceBasis: quote.priceBasis,
          validUntil: new Date(Date.now() + 14 * 86400000).toISOString().slice(0, 10),
          paymentTermId: quote.paymentTermId ?? '', placeOfSupplyStateCode: quote.placeOfSupplyStateCode,
          deliveryTerms: quote.deliveryTerms, termsAndConditions: quote.termsAndConditions,
          internalNotes: quote.internalNotes, charges: (quote.charges ?? []).map((charge: any) => ({
            chargeTypeId: charge.chargeTypeId ?? null, description: charge.description, amount: charge.amount,
          })),
        };
        this.creating.set(true);
      },
      error: (error) => this.error.set(error?.error?.detail ?? 'Quotation could not be cloned.'),
    });
  }

  private quoteWrite(quote: any): any {
    return {
      customerPartyId: quote.customerPartyId, siteId: quote.siteId ?? null,
      contactId: quote.contactId ?? null, branchId: quote.branchId ?? null,
      priceBasis: quote.priceBasis,
      validUntil: new Date(Date.now() + 14 * 86400000).toISOString().slice(0, 10),
      paymentTermId: quote.paymentTermId ?? null,
      placeOfSupplyStateCode: quote.placeOfSupplyStateCode,
      deliveryTerms: quote.deliveryTerms, termsAndConditions: quote.termsAndConditions,
      internalNotes: quote.internalNotes,
      lines: (quote.lines ?? []).map((line: any) => ({
        productId: line.productId, quantity: line.quantity, unitCode: line.unitCode,
        rate: null, discountPercent: line.discountPercent,
        rmcGrade: line.rmcGrade ?? null, rmcSlumpBand: line.rmcSlumpBand ?? null,
        rmcAdmixtureCode: line.rmcAdmixtureCode ?? null, rmcPumpType: line.rmcPumpType ?? null,
      })),
      charges: (quote.charges ?? []).map((charge: any) => ({
        chargeTypeId: charge.chargeTypeId ?? null, description: charge.description, amount: charge.amount,
      })),
      idempotencyKey: crypto.randomUUID(), version: quote.version,
    };
  }

  private emptyLine(): any {
    return { productId: '', quantity: 1, unitCode: '', rmcGrade: '', rmcSlumpBand: '', rmcAdmixtureCode: '', rmcPumpType: '', discountPercent: 0 };
  }

  private emptyDraft(): any {
    return { customerPartyId: '', siteId: '', contactId: '', branchId: '', lines: [this.emptyLine()], discountPercent: 0, charges: [], priceBasis: 'ExPlant', validUntil: new Date(Date.now() + 14 * 86400000).toISOString().slice(0, 10), paymentTermId: '', placeOfSupplyStateCode: '', deliveryTerms: '', termsAndConditions: '', internalNotes: '' };
  }
}

@Component({
  selector: 'app-m05-public-page',
  standalone: true,
  imports: [CommonModule, FormsModule, IconComponent],
  template: `
    <main class="public-page">
      <div class="document-brand"><span class="crystal-brand"><app-icon name="brand" /></span><span>Berynx Construction 360</span></div>
      <p class="notice notice-error" role="alert" *ngIf="error()">{{ error() }}</p>
      <article class="crystal-surface" *ngIf="quote() as item">
        <header><div><h1>{{ item.companyLegalNameSnapshot }}</h1><p>Quotation {{ item.number }} · Revision {{ item.revisionNumber }}</p></div><span class="chip">{{ item.status }}</span></header>
        <section><h2>Prepared for {{ item.customerNameSnapshot }}</h2><p>{{ item.customerAddressSnapshot }}</p><p *ngIf="item.siteAddressSnapshot">Site: {{ item.siteAddressSnapshot }}</p></section>
        <p>Price basis: {{ item.priceBasis }} · Valid through {{ item.validUntil | date:'longDate' }}</p>
        <section class="items crystal-table-region" tabindex="0" role="region" aria-label="Quotation lines"><div class="item heading"><b>Description</b><b>Quantity</b><b>Unit rate</b><b>Tax</b><b>Total</b></div>
          <div class="item" *ngFor="let line of item.lines"><span>{{ line.description }}</span><span>{{ line.quantity }} {{ line.unitCode }}</span><span>{{ line.rate | currency:'INR':'symbol':'1.2-4' }}</span><span>CGST {{ line.cgstAmount | currency:'INR':'symbol':'1.2-2' }} · SGST {{ line.sgstAmount | currency:'INR':'symbol':'1.2-2' }} · IGST {{ line.igstAmount | currency:'INR':'symbol':'1.2-2' }}</span><b>{{ line.total | currency:'INR':'symbol':'1.2-2' }}</b></div>
          <div class="item" *ngFor="let charge of item.charges"><span>{{ charge.description }} (charge)</span><span>1</span><span>{{ charge.amount | currency:'INR':'symbol':'1.2-2' }}</span><span>CGST {{ charge.cgstAmount | currency:'INR':'symbol':'1.2-2' }} · SGST {{ charge.sgstAmount | currency:'INR':'symbol':'1.2-2' }} · IGST {{ charge.igstAmount | currency:'INR':'symbol':'1.2-2' }}</span><b>{{ charge.total | currency:'INR':'symbol':'1.2-2' }}</b></div>
        </section>
        <section class="summary"><p>Subtotal <b>{{ item.subtotal | currency:'INR':'symbol':'1.2-2' }}</b></p><p>Discount <b>{{ item.discountTotal | currency:'INR':'symbol':'1.2-2' }}</b></p><p>Charges <b>{{ item.chargesTotal | currency:'INR':'symbol':'1.2-2' }}</b></p><p>Tax <b>{{ item.taxTotal | currency:'INR':'symbol':'1.2-2' }}</b></p><h2>Total <b>{{ item.total | currency:'INR':'symbol':'1.2-2' }}</b></h2></section>
        <section><h3>Delivery and terms</h3><p>{{ item.deliveryTerms }}</p><p>{{ item.termsAndConditions }}</p></section>
        <section *ngIf="item.status === 'Sent' && item.status !== 'Expired'">
          <h3>Respond to this quotation</h3><p class="notice">A verified customer OTP provider is required. No decision is recorded unless verification succeeds.</p>
          <form (ngSubmit)="sendOtp()"><label>Mobile number<input name="mobile" [(ngModel)]="mobile" autocomplete="tel" required></label><button class="secondary" type="submit" [disabled]="busy()">Request OTP</button></form>
          <form (ngSubmit)="decide()"><label>OTP code<input name="otp" [(ngModel)]="otp" inputmode="numeric" autocomplete="one-time-code" required></label><label>Decision<select name="decision" [(ngModel)]="decision"><option>Accepted</option><option>Rejected</option></select></label><label *ngIf="decision === 'Rejected'">Reason<input name="reason" [(ngModel)]="reason" required></label><button class="primary" type="submit" [disabled]="busy()">Submit decision</button></form>
        </section>
      </article>
      <p class="notice notice-info" role="status" *ngIf="!quote() && !error()">Loading quotation…</p>
    </main>
  `,
  styles: `
    .public-page { max-width: var(--content-max-width); margin-inline: auto; padding: var(--page-padding); }
    .document-brand { display: flex; align-items: center; gap: var(--space-3); margin-block-end: var(--space-4); font-weight: var(--font-weight-semibold); }
    article { padding: var(--page-padding); overflow-wrap: anywhere; }
    header { display: flex; justify-content: space-between; align-items: start; flex-wrap: wrap; gap: var(--space-3); border-bottom: 1px solid var(--border-default); padding-block-end: var(--space-4); }
    article > section { padding-block: var(--space-4); border-bottom: 1px solid var(--border-light); }
    article p { color: var(--text-secondary); }
    .items { margin-block: var(--space-4); padding-block: 0; }
    .item { display: grid; grid-template-columns: 1.4fr .65fr 1fr 1.85fr 1fr; min-inline-size: 38rem; gap: var(--space-3); padding: var(--space-3); border-bottom: 1px solid var(--border-light); font-size: var(--font-size-sm); font-variant-numeric: tabular-nums; }
    .item > :not(:first-child) { text-align: end; }
    .heading { background: var(--surface-hover); color: var(--text-secondary); font-size: var(--font-size-xs); }
    .summary { max-width: 25rem; margin-inline-start: auto; font-variant-numeric: tabular-nums; }
    .summary :is(p, h2) { display: flex; justify-content: space-between; gap: var(--space-3); padding-block: var(--space-1); }
    .summary h2 { margin-block-start: var(--space-2); border-top: 1px solid var(--border-default); }
    form { display: flex; gap: var(--space-3); align-items: end; flex-wrap: wrap; margin-block: var(--space-3); }
    label { display: grid; gap: var(--space-1); }
  `,
})
export class M05PublicPage implements OnInit {
  private readonly api = inject(ApiClient);
  private readonly route = inject(ActivatedRoute);
  readonly quote = signal<any | null>(null);
  readonly error = signal('');
  readonly busy = signal(false);
  mobile = '';
  otp = '';
  decision = 'Accepted';
  reason = '';
  token = '';

  ngOnInit(): void {
    this.route.paramMap.subscribe((params) => {
      this.token = params.get('token') ?? '';
      this.api.get<any>(`/m05/public/quotes/${encodeURIComponent(this.token)}`).subscribe({
        next: (quote) => this.quote.set(quote),
        error: (error) => this.error.set(error?.error?.detail ?? 'This quotation link is unavailable or expired.'),
      });
    });
  }

  sendOtp(): void {
    this.busy.set(true);
    this.api.post<any, any>(`/m05/public/quotes/${encodeURIComponent(this.token)}/otp`, { token: this.token, mobile: this.mobile }).subscribe({
      next: () => { this.error.set('OTP sent.'); this.busy.set(false); },
      error: (error) => { this.error.set(error?.error?.detail ?? 'OTP provider is not configured; no code was sent.'); this.busy.set(false); },
    });
  }

  decide(): void {
    this.busy.set(true);
    this.api.post<any, any>(`/m05/public/quotes/${encodeURIComponent(this.token)}/decision`, {
      token: this.token, mobile: this.mobile, otp: this.otp, decision: this.decision,
      rejectionReason: this.reason || null,
    }).subscribe({
      next: (result) => { this.error.set(`Decision recorded: ${result.status}`); this.busy.set(false); },
      error: (error) => { this.error.set(error?.error?.detail ?? 'Customer decision was not recorded.'); this.busy.set(false); },
    });
  }
}
