import { linkedRecordId } from '../../core/layout/linked-record';
import { ActivatedRoute } from '@angular/router';
import { CommonModule } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ModalDialogDirective } from '../../shared/ui/modal-dialog.directive';
import { IconComponent } from '../../shared/ui/icon.component';
import { ApiClient } from '../../core/api/api-client.service';
import { SupplierInvoiceComponent } from './supplier-invoice.component';
import { SupplierPayablesComponent } from './supplier-payables.component';
import { SupplierPaymentsComponent } from './supplier-payments.component';
import { SupplierStatementComponent } from './supplier-statement.component';
import { SupplierOffer, SupplierSourcingComponent } from './supplier-sourcing.component';
import { M03CreateInContextDrawerComponent } from '../masters/m03-create-in-context-drawer.component';
import { contextualMasterAccess } from '../masters/contextual-master-access';

type PurchaseMasterTarget = { resource: 'supplier' } | { resource: 'product'; lineIndex: number };

interface DirectSiteLoad { tripId: string; number: string; purchaseOrderLineId: string; loadedQuantity: number }

@Component({
  selector: 'app-m07-page',
  standalone: true,
  imports: [CommonModule, FormsModule, ModalDialogDirective, IconComponent, SupplierInvoiceComponent, SupplierPayablesComponent, SupplierPaymentsComponent, SupplierStatementComponent, M03CreateInContextDrawerComponent, SupplierSourcingComponent],
  template: `
    <main class="workspace workroom">
      <header class="page-head">
        <div><h1>Purchase orders</h1>
          <p class="muted">Supplier commitments and purchase-order-matched goods receipts.</p></div>
        <div class="head-actions">
          @if (sourcingAccess().view || sourcingAccess().compare) {
            <button class="secondary" type="button" (click)="showSourcing.set(!showSourcing())">Supplier sourcing</button>
          }
          @if (canViewPayables()) {
            <button class="secondary" type="button" (click)="showPayables.set(true)">Supplier payables</button>
          }
          @if (canViewPayables() && paymentAccess().view) {
            <button class="secondary" type="button" (click)="showStatement.set(true)">Supplier statement</button>
          }
          @if (paymentAccess().view || paymentAccess().post || paymentAccess().configure) {
            <button class="secondary" type="button" (click)="showPayments.set(true)">Supplier payments</button>
          }
          <button class="secondary" type="button" (click)="load()">Refresh</button>
          <button class="secondary" type="button" (click)="loadTolerances()">Receipt tolerances</button>
          <button class="primary" type="button" (click)="openCreate()">＋ New purchase order</button>
        </div>
      </header>
      @if (showSourcing() && (sourcingAccess().view || sourcingAccess().compare)) {
        <app-supplier-sourcing [products]="products()" [suppliers]="suppliers()" [canManage]="sourcingAccess().manage"
          [canCompare]="sourcingAccess().compare" [comparisonOnly]="!sourcingAccess().view" />
      }
      <section class="snapshot" *ngIf="tolerances() as settings">
        <h3>Goods-receipt overage limits</h3>
        <div class="filters">
          <label>Steel tolerance %<input [(ngModel)]="settings.steelPercent" type="number" min="0" max="100" step="0.0001"></label>
          <label>Cement tolerance %<input [(ngModel)]="settings.cementPercent" type="number" min="0" max="100" step="0.0001"></label>
          <button class="primary" type="button" (click)="saveTolerances()">Save tolerances</button>
          <button class="secondary" type="button" (click)="tolerances.set(null)">Close</button>
        </div>
      </section>
      <div class="toolbar"><div class="filters">
        <select aria-label="Filter purchase order status" [(ngModel)]="statusFilter" (change)="applyFilters()">
          <option value="">All statuses</option><option *ngFor="let status of statuses" [value]="status">{{ status }}</option>
        </select>
        <input aria-label="Supplier ID filter" placeholder="Supplier ID" [(ngModel)]="supplierFilter">
        <input aria-label="Sales order ID filter" placeholder="Sales order ID" [(ngModel)]="salesOrderFilter">
        <button class="secondary" type="button" (click)="applyFilters()">Apply</button>
      </div></div>
      <p class="error" role="alert" *ngIf="error()">{{ error() }}</p>
      <p class="success" role="status" *ngIf="notice()">{{ notice() }}</p>
      <p class="loading" *ngIf="loading()">Loading purchase orders…</p>
      <section class="table-wrap crystal-table-region" tabindex="0" role="region" aria-label="Results table" *ngIf="!loading()">
        <table><thead><tr><th scope="col">Purchase order</th><th scope="col">Supplier</th><th scope="col">Sales order</th><th scope="col">Status</th><th scope="col">Expected</th><th scope="col" class="numeric">Value</th><th scope="col">Actions</th></tr></thead>
          <tbody><tr *ngFor="let row of rows()">
            <td><button class="text-button" type="button" (click)="openDetail(row)">{{ row.number }}</button>
              <small>{{ row.orderDate | date:'mediumDate' }}</small></td>
            <td>{{ row.supplierNameSnapshot }}<small>{{ row.supplierPartyId }}</small></td>
            <td>{{ row.sourceSalesOrderId || 'Direct purchase' }}</td>
            <td><span class="chip" [attr.data-status]="row.status">{{ row.status }}</span></td>
            <td>{{ row.expectedDate ? (row.expectedDate | date:'mediumDate') : '—' }}</td>
            <td class="numeric">{{ row.total === null ? 'Restricted' : (row.total | currency:'INR':'symbol':'1.2-2') }}</td>
            <td class="actions">
              <button *ngIf="row.status === 'Draft'" class="secondary compact" type="button" (click)="requestApproval(row)">Request approval</button>
              <button *ngIf="row.status === 'Pending approval'" class="secondary compact" type="button" (click)="release(row)">Release if approved</button>
              <button *ngIf="row.status === 'Approved'" class="secondary compact" type="button" (click)="markSent(row)">Record supplier dispatch</button>
              <button *ngIf="row.sourceSalesOrderId && (row.status === 'Sent' || row.status === 'Partially received')" class="secondary compact" type="button" (click)="markSent(row)">Record supplier acknowledgement</button>
              <button *ngIf="canReceive(row)" class="secondary compact" type="button" (click)="openReceipt(row)">Receive goods</button>
              <button class="secondary compact" type="button" (click)="openDetail(row)">Open</button>
            </td>
          </tr></tbody>
        </table>
        <div class="empty" *ngIf="!rows().length">No purchase orders match these filters.</div>
      </section>
      <nav class="pager" aria-label="Purchase order pages">
        <button class="secondary compact" type="button" (click)="previousPage()" [disabled]="loading() || page <= 1">Previous</button>
        <span>Page {{ page }} · {{ total() }} orders</span>
        <button class="secondary compact" type="button" (click)="nextPage()" [disabled]="loading() || page * pageSize >= total()">Next</button>
      </nav>

      <dialog appModal class="drawer form-drawer" *ngIf="creating()" aria-label="Purchase order form" (cancel)="creating.set(false)" (dismiss)="creating.set(false)">
        <header><div><h2>New purchase order</h2></div>
          <button class="crystal-icon-button" type="button" (click)="creating.set(false)" aria-label="Close"><app-icon name="close" /></button></header>
        <form class="form-section" (ngSubmit)="create()">
          <fieldset class="form-grouping adhoc-grid"><legend>Supplier and delivery</legend>
          <label>Branch ID<input [(ngModel)]="draft.branchId" name="branchId" required></label>
          <label>Supplier<select [(ngModel)]="draft.supplierPartyId" name="supplierPartyId" required>
            <option value="">Select supplier</option>
            <option *ngFor="let supplier of suppliers()" [value]="supplier.partyId">{{ supplier.tradeName || supplier.legalName }}</option>
          </select></label>
          <button *ngIf="canCreateMasters()" class="secondary compact" type="button"
            (click)="masterTarget.set({resource: 'supplier'})">New supplier</button>
          <label>Source sales order ID <span class="muted">(optional)</span><input [(ngModel)]="draft.sourceSalesOrderId" name="salesOrderId"></label>
          <label>Delivery site ID <span class="muted">(optional)</span><input [(ngModel)]="draft.siteId" name="siteId"></label>
          <div class="two full-field"><label>Order date<input [(ngModel)]="draft.orderDate" name="orderDate" type="date" required></label>
            <label>Expected date<input [(ngModel)]="draft.expectedDate" name="expectedDate" type="date"></label></div>
          <label>Payment terms<input [(ngModel)]="draft.paymentTerms" name="paymentTerms" maxlength="1000" required></label>
          <label>Delivery terms<input [(ngModel)]="draft.deliveryTerms" name="deliveryTerms" maxlength="1000" required></label>
          <label class="full-field">Notes<textarea [(ngModel)]="draft.notes" name="notes" maxlength="4000"></textarea></label>
          </fieldset>
          <fieldset class="form-grouping"><legend>Products and quantities</legend>
          <div class="line" *ngFor="let line of draft.lines; let i = index">
            @if (draft.branchId && line.productId && sourcingAccess().compare) {
              <button class="secondary" type="button" (click)="sourcingLine = sourcingLine === i ? null : i">Compare suppliers</button>
              @if (sourcingLine === i) {
                <app-supplier-sourcing ngModelGroup="sourcing" [products]="products()" [suppliers]="suppliers()"
                  [initialBranch]="draft.branchId" [initialProduct]="line.productId" [initialQuantity]="+line.quantity || null"
                  [initialDate]="draft.expectedDate || draft.orderDate" [siteId]="draft.siteId"
                  [salesOrderLineId]="line.sourceSalesOrderLineId || ''" [contextual]="true" [canManage]="sourcingAccess().manage"
                  [comparisonOnly]="true"
                  (selected)="applyOffer(i, $event)" />
              }
              @if (line.supplierOfferId) {
                <label>Rate override reason<input [(ngModel)]="line.supplierRateOverrideReason" [name]="'override'+i" maxlength="1000"></label>
              }
            }
            <label>Product<select [(ngModel)]="line.productId" [name]="'product' + i" required>
              <option value="">Select product</option><option *ngFor="let product of products()" [value]="product.productId">{{ product.code }} · {{ product.name }}</option>
            </select></label>
            <button *ngIf="canCreateMasters() && !draft.sourceSalesOrderId.trim()" class="secondary compact" type="button"
              [attr.aria-label]="'New product for line ' + (i + 1)"
              (click)="masterTarget.set({resource: 'product', lineIndex: i})">New product</button>
            <label>Source sales-order line ID <span class="muted">(required for linked orders)</span>
              <input [(ngModel)]="line.sourceSalesOrderLineId" [name]="'sourceLine' + i"></label>
            <div class="two"><label>Quantity<input [(ngModel)]="line.quantity" [name]="'quantity' + i" type="number" min="0.001" step="0.001" required></label>
              <label>Unit rate<input [(ngModel)]="line.rate" [name]="'rate' + i" type="number" min="0.0001" step="0.0001" required></label></div>
          </div>
          <button class="secondary" type="button" (click)="draft.lines.push(newLine())">＋ Add line</button>
          </fieldset>
          <p class="notice">This order records the effective tax rates. Match the supplier’s invoice against posted goods receipts from the purchase order details.</p>
          <button class="primary" type="submit" [disabled]="saving()">Create draft PO</button>
        </form>
      </dialog>

      @if (creating() && masterTarget(); as target) {
        <app-m03-create-in-context-drawer [open]="true" [resource]="target.resource"
          (created)="selectCreatedMaster(target, $event)" (closed)="masterTarget.set(null)" />
      }
      <dialog appModal class="drawer form-drawer" *ngIf="supplierDispatch() as order" aria-labelledby="supplier-dispatch-title" (cancel)="supplierDispatch.set(null)" (dismiss)="supplierDispatch.set(null)">
        <header class="drawer-header"><h2 id="supplier-dispatch-title">{{ order.status === 'Approved' ? 'Record supplier dispatch' : 'Record supplier acknowledgement' }}</h2>
          <button class="secondary compact" type="button" (click)="supplierDispatch.set(null)">Close</button>
        </header>
        <form class="form-section" (ngSubmit)="saveSupplierDispatch(order)">
          <label>Supplier acknowledgement
            <textarea [(ngModel)]="supplierAcknowledgement" name="supplierAcknowledgement" maxlength="1000" [required]="order.status !== 'Approved'"></textarea>
          </label>
          <p class="notice">Enter the supplier’s confirmation reference or a short note identifying the confirmation. Dispatch requires acknowledgement before using this order for supplier-arranged transport.</p>
          <p *ngIf="supplierDispatchError()" class="danger" role="alert">{{ supplierDispatchError() }}</p>
          <button class="primary" type="submit" [disabled]="saving() || (order.status !== 'Approved' && !supplierAcknowledgement.trim())">{{ saving() ? 'Saving…' : 'Save' }}</button>
        </form>
      </dialog>

      <dialog appModal class="drawer" *ngIf="detail()" aria-label="Purchase order details" (cancel)="detail.set(null)" (dismiss)="detail.set(null)">
        <header><div><p class="eyebrow">PURCHASE ORDER</p><h2>{{ detail().number }}</h2></div>
          <button class="crystal-icon-button" type="button" (click)="detail.set(null)" aria-label="Close"><app-icon name="close" /></button></header>
        <p><span class="chip">{{ detail().status }}</span> · {{ detail().supplierNameSnapshot }}</p>
        <p>Source sales order: {{ detail().sourceSalesOrderId || 'None' }}</p>
        <p *ngIf="detail().total !== null">Total: {{ detail().total | currency:'INR':'symbol':'1.2-2' }}</p>
        <p *ngIf="detail().total === null" class="notice">Viewing purchase costs requires the cost and margin permission.</p>
        @if (detail().supplierOfferSnapshot?.length) {
          <details><summary>Selected commercial terms</summary>
            @for (offer of detail().supplierOfferSnapshot; track offer.offerId) {
              <p>Agreed rate {{ offer.sourceRate | currency:'INR' }} / {{ offer.purchaseUnitCode }}
                · PO rate {{ offer.selectedRate | currency:'INR' }} per base unit</p>
              @if (offer.overrideReason) { <p>Override reason {{ offer.overrideReason }}</p> }
            }
            @for (charge of detail().charges; track charge.chargeId) {
              <p>{{ charge.description }} · {{ charge.total | currency:'INR' }}</p>
            }
            <p>Payment terms {{ detail().paymentTermsSnapshot }}</p>
            <p>Delivery terms {{ detail().deliveryTermsSnapshot }}</p>
          </details>
        }
        <h3>Lines</h3><div class="line" *ngFor="let line of detail().lines">
          <strong>{{ line.productNameSnapshot }}</strong>
          <small>Ordered {{ line.orderedQuantity }} {{ line.unitCode }} · received {{ line.receivedQuantity }}</small>
          <small *ngIf="line.rate !== null">Rate {{ line.rate | currency:'INR':'symbol':'1.2-4' }} · GST {{ line.gstPercent }}%</small>
        </div>
        <h3>Goods receipts</h3>
        <p *ngIf="!detail().receipts.length" class="empty">No goods receipts are recorded.</p>
        <div class="line" *ngFor="let receipt of detail().receipts">{{ receipt.number }} · {{ receipt.status }} · {{ receipt.receiptDate | date:'mediumDate' }}
          <small *ngIf="receipt.directSiteTripId">Direct site · Supplier document {{ receipt.supplierDeliveryReference }}</small></div>
        <app-supplier-invoice [purchaseOrderId]="detail().purchaseOrderId" [canPost]="detail().canPostSupplierInvoice"
          [invoices]="detail().invoices || []" (updated)="openDetail(detail())" />
      </dialog>

      <dialog appModal class="drawer form-drawer" *ngIf="receiving()" aria-label="Goods receipt form" (cancel)="receiving.set(null)" (dismiss)="receiving.set(null)">
        <header><div><h2>Receive against {{ receiving().number }}</h2></div>
          <button class="crystal-icon-button" type="button" (click)="receiving.set(null)" aria-label="Close"><app-icon name="close" /></button></header>
        <form class="form-section" (ngSubmit)="createReceipt()">
          <fieldset class="form-section form-grouping" [disabled]="saving() || receiptDraftSaved()">
          <legend>Receipt details</legend>
          <label *ngIf="canReceiveDirectSite() && receiving().sourceSalesOrderId">Receipt type
            <select name="receiptType" [ngModel]="receiptType" (ngModelChange)="changeReceiptType($event)">
              <option value="standard">Goods receipt</option><option value="direct">Direct-site supplier acknowledgement</option>
            </select>
          </label>
          <label>Receipt date<input [(ngModel)]="receiptDraft.receiptDate" name="receiptDate" type="date" required></label>
          <label *ngIf="receiptType === 'standard'">Vehicle number<input [(ngModel)]="receiptDraft.vehicleNumber" name="vehicle" maxlength="32"></label>
          <ng-container *ngIf="receiptType === 'direct'">
            <label>Arrived supplier load
              <select name="siteLoad" [ngModel]="directSiteTripId" (ngModelChange)="selectDirectSiteLoad($event)" required>
                <option value="">Choose the supplier load</option>
                <option *ngFor="let load of directSiteLoads()" [value]="load.tripId">{{ load.number }} · {{ load.loadedQuantity }} loaded</option>
              </select>
            </label>
            <p *ngIf="directSiteLoading()" role="status">Loading arrived loads…</p>
            <p *ngIf="directSiteError()" class="error" role="alert">{{ directSiteError() }}</p>
            <p *ngIf="!directSiteLoading() && !directSiteError() && !directSiteLoads().length">No arrived supplier loads are available for this purchase order.</p>
            <label>Supplier delivery document reference<input name="supplierDeliveryReference" [(ngModel)]="supplierDeliveryReference" maxlength="100" required></label>
          </ng-container>
          <label>Attachment reference<input [(ngModel)]="receiptDraft.attachmentReference" name="attachment"></label>
          <div class="line" *ngFor="let line of receiptDraft.lines; let i = index">
            <strong>{{ line.productNameSnapshot }}</strong>
            <small>Open order balance {{ line.openQuantity }} {{ line.unitCode }}</small>
            <label>Received quantity<input [(ngModel)]="line.receivedQuantity" [name]="'receiptQty' + i" type="number" min="0.001" step="0.001" required></label>
            <div class="receipt-exceptions" *ngIf="receiptType === 'direct'">
              <label>Damaged or rejected<input [(ngModel)]="line.damagedQuantity" [name]="'damage' + i" type="number" min="0" step="0.001"></label>
              <label>Short quantity<input [(ngModel)]="line.shortQuantity" [name]="'short' + i" type="number" min="0" step="0.001"></label>
            </div>
            <label>Lot / heat number<input [(ngModel)]="line.lotOrHeatNumber" [name]="'lot' + i"></label>
            <label>MTC reference<input [(ngModel)]="line.mtcReference" [name]="'mtc' + i"></label>
            <label>Exception reason<input [(ngModel)]="line.exceptionReason" [name]="'reason' + i"></label>
          </div>
          </fieldset>
          <p class="notice">Receipts above the configured material tolerance require approval. Posting a goods receipt updates quantities.</p>
          <p *ngIf="receiptError()" class="error" role="alert">{{ receiptError() }}</p>
          <button class="primary" type="submit" [disabled]="saving() || (receiptType === 'direct' && (!directSiteTripId || !supplierDeliveryReference.trim()))">
            {{ saving() ? 'Saving receipt…' : receiptDraftSaved() ? 'Retry posting' : receiptType === 'direct' ? 'Post site acknowledgement' : 'Create and post GRN' }}
          </button>
        </form>
      </dialog>
      @if (showPayables()) {
        <app-supplier-payables (close)="showPayables.set(false)" />
      }
      @if (showStatement()) {
        <app-supplier-statement (close)="showStatement.set(false)" />
      }
      @if (showPayments()) {
        <app-supplier-payments [canView]="paymentAccess().view" [canPost]="paymentAccess().post"
          [canReverse]="paymentAccess().reverse" [canConfigure]="paymentAccess().configure" (close)="showPayments.set(false)" />
      }
    </main>
  `,
  styles: [`
    .workspace{color:var(--ink,#292723)}
    .page-head{display:flex;justify-content:space-between;align-items:flex-start;gap:var(--space-6);margin-bottom:var(--space-6)}
    .eyebrow{font-size:var(--font-size-xs);letter-spacing:.12em;color:var(--brand);font-weight:700}
    h1{font-size:var(--font-page-title);margin:var(--space-1) 0}.muted,small{color:var(--muted,#77736c)}small{display:block;margin-top:var(--space-1)}
    .head-actions,.filters,.actions,.two{display:flex;gap:var(--space-3);align-items:center}.head-actions{flex-wrap:wrap}.toolbar{margin-bottom:var(--space-4)}
    input,select,textarea{font:inherit;padding:var(--space-3) var(--space-3);border:1px solid var(--control-border);border-radius:var(--radius-md);background:var(--surface-raised);min-width:0}
    button{font:inherit;border:0;border-radius:var(--radius-md);padding:var(--space-3) var(--space-3);cursor:pointer}
    .primary{background:var(--copper-action);color:var(--text-inverse)}.secondary{background:var(--surface-hover);color:var(--text-primary)}
    .compact{padding:var(--space-2) var(--space-3);font-size:var(--font-size-xs)}.text-button{background:none;color:var(--copper,#a65d3b);padding:0;font-weight:700;text-align:left}
    .table-wrap{overflow:auto;background:var(--surface-raised);border:1px solid var(--border-default);border-radius:var(--radius-lg)}
    table{width:100%;border-collapse:collapse;min-width:1000px}th,td{text-align:left;padding:var(--space-3) var(--space-3);border-bottom:1px solid var(--border-default);vertical-align:top}
    th{font-size:var(--font-size-xs);color:var(--text-secondary);background:var(--surface-hover)}td{font-size:var(--font-size-sm)}.chip{display:inline-block;background:var(--surface-hover);border-radius:var(--radius-md);padding:var(--space-1) var(--space-2);font-size:var(--font-size-xs)}
    .pager{display:flex;align-items:center;justify-content:center;gap:var(--space-4);padding:var(--space-4)}.empty,.loading{padding:var(--space-5);color:var(--text-secondary)}
    .error{color:var(--danger)}.success{color:var(--success)}
    .drawer{position:fixed;right:0;top:0;bottom:0;width:min(640px,95vw);overflow:auto;background:var(--surface-hover);padding:var(--space-6);z-index:11;box-shadow:var(--shadow-md)}
    .drawer header{display:flex;justify-content:space-between;align-items:center;border-bottom:1px solid var(--border-default);padding-bottom:16px}
    .drawer h2{margin:var(--space-1) 0}.icon{background:transparent;font-size:var(--font-size-3xl)}.form-section{display:grid;gap:var(--space-3);padding:var(--space-4) 0}
    label{display:grid;gap:var(--space-2);font-size:var(--font-size-sm)}.two>*{flex:1}.line{border:1px solid var(--border-default);border-radius:var(--radius-md);padding:var(--space-3);display:grid;gap:var(--space-2);background:var(--surface-raised)}
    .notice{background:var(--info-light);padding:var(--space-3);border-radius:var(--radius-md);font-size:var(--font-size-sm);line-height:1.5}
    .receipt-exceptions{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:var(--space-3)}
    @media(max-width:760px){.workspace{}.page-head{display:block}.head-actions{margin-top:var(--space-4)}.filters{align-items:stretch;flex-direction:column}.two{flex-direction:column}.receipt-exceptions{grid-template-columns:minmax(0,1fr)}}
  `],
})
export class M07Page implements OnInit {
  private readonly api = inject(ApiClient);
  readonly rows = signal<any[]>([]);
  readonly suppliers = signal<any[]>([]);
  readonly showSourcing = signal(false);
  readonly sourcingAccess = signal({ view: false, compare: false, manage: false });
  sourcingLine: number | null = null;

  applyOffer(index: number, offer: SupplierOffer): void {
    if (offer.normalizedBaseRate == null) return;
    if (this.draft.lines.some((line: any, position: number) => position !== index && line.supplierOfferId) &&
        this.draft.supplierPartyId !== offer.supplierPartyId) {
      this.error.set('Use separate purchase orders for different suppliers.');
      return;
    }
    this.draft.supplierPartyId = offer.supplierPartyId;
    if (offer.paymentTerms) this.draft.paymentTerms = offer.paymentTerms;
    Object.assign(this.draft.lines[index], { rate: offer.normalizedBaseRate, supplierOfferId: offer.offerId,
      supplierOfferVersion: offer.version, supplierRateOverrideReason: '' });
    this.sourcingLine = null;
  }
  readonly products = signal<any[]>([]);
  readonly total = signal(0);
  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly error = signal('');
  readonly notice = signal('');
  readonly creating = signal(false);
  protected readonly canCreateMasters = contextualMasterAccess();
  protected readonly masterTarget = signal<PurchaseMasterTarget | null>(null);
  readonly detail = signal<any | null>(null);
  readonly receiving = signal<any | null>(null);
  readonly tolerances = signal<any | null>(null);
  readonly canViewPayables = signal(false);
  readonly showPayables = signal(false);
  readonly showStatement = signal(false);
  readonly showPayments = signal(false);
  readonly paymentAccess = signal({ view: false, post: false, reverse: false, configure: false });
  readonly statuses = ['Draft', 'Pending approval', 'Approved', 'Sent', 'Partially received', 'Received', 'Closed', 'Cancelled'];
  statusFilter = '';
  supplierFilter = '';
  salesOrderFilter = '';
  page = 1;
  pageSize = 25;
  draft = this.emptyDraft();
  receiptDraft: any = {};
  readonly receiptDraftSaved = signal(false);
  readonly canReceiveDirectSite = signal(false);
  readonly directSiteLoads = signal<DirectSiteLoad[]>([]);
  readonly receiptError = signal('');
  readonly directSiteLoading = signal(false);
  readonly directSiteError = signal('');
  receiptType: 'standard' | 'direct' = 'standard';
  directSiteTripId = '';
  supplierDeliveryReference = '';
  private receiptSubmissionId = '';

  private readonly route = inject(ActivatedRoute, { optional: true });

  ngOnInit(): void {
    this.showSourcing.set(this.route?.snapshot?.queryParamMap?.get('sourcing') === '1');
    this.load();
    const record = linkedRecordId(this.route);
    if (record) this.openDetail({ purchaseOrderId: record });
    this.api.get<{ permissions: string[] }>('/m02/context').subscribe({
      next: (access) => {
        const permissions = new Set(access.permissions ?? []);
        const cost = permissions.has('global.view_cost');
        this.sourcingAccess.set({ view: cost && permissions.has('m07.supplier_sourcing.view'),
          compare: cost && permissions.has('m07.supplier_comparison.view'),
          manage: cost && permissions.has('m07.supplier_sourcing.manage') });
        this.canViewPayables.set(cost && permissions.has('m07.purchase_orders.view'));
        this.canReceiveDirectSite.set(permissions.has('m07.goods_receipts.direct_site') && permissions.has('m08.dispatch.view'));
        this.paymentAccess.set({ view: cost && permissions.has('m07.supplier_payments.view'),
          post: cost && permissions.has('m07.supplier_payments.post'), reverse: cost && permissions.has('m07.supplier_payments.reverse'),
          configure: permissions.has('m07.supplier_payments.configure') });
      },
    });
    this.api.get<any[]>('/m03/parties?role=Supplier').subscribe({
      next: (rows) => this.suppliers.set(rows),
      error: () => this.error.set('Supplier lookup is unavailable.'),
    });
    this.api.get<any[]>('/m03/products?includeInactive=false').subscribe({
      next: (rows) => this.products.set(rows),
      error: () => this.error.set('Product lookup is unavailable.'),
    });
  }

  applyFilters(): void {
    this.page = 1;
    this.load();
  }

  previousPage(): void {
    if (this.loading() || this.page <= 1) return;
    this.page = Math.max(1, this.page - 1);
    this.load();
  }

  nextPage(): void {
    if (this.loading()) return;
    const lastPage = Math.max(1, Math.ceil(this.total() / this.pageSize));
    if (this.page >= lastPage) return;
    this.page = Math.min(lastPage, this.page + 1);
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set('');
    const query = new URLSearchParams({ page: String(this.page), pageSize: String(this.pageSize) });
    if (this.statusFilter) query.set('status', this.statusFilter);
    if (this.supplierFilter.trim()) query.set('supplierPartyId', this.supplierFilter.trim());
    if (this.salesOrderFilter.trim()) query.set('salesOrderId', this.salesOrderFilter.trim());
    this.api.get<any>(`/m07/purchase-orders?${query}`).subscribe({
      next: (response) => {
        const total = response.total ?? 0;
        const lastPage = Math.max(1, Math.ceil(total / this.pageSize));
        this.total.set(total);
        if (this.page > lastPage) {
          this.page = lastPage;
          this.loading.set(false);
          this.load();
          return;
        }
        this.rows.set(response.rows ?? []);
        this.loading.set(false);
      },
      error: () => { this.error.set('Purchase orders could not be loaded. Check M07 activation and your role.'); this.loading.set(false); },
    });
  }

  openCreate(): void {
    this.draft = this.emptyDraft();
    this.creating.set(true);
  }

  newLine(): any { return { productId: '', sourceSalesOrderLineId: '', quantity: 1, rate: 0.01 }; }

  protected selectCreatedMaster(target: PurchaseMasterTarget, row: Record<string, unknown>): void {
    if (target.resource === 'supplier') {
      this.suppliers.update(rows => [...rows, row]);
      this.draft.supplierPartyId = row['partyId'];
    } else {
      this.products.update(rows => [...rows, row]);
      this.draft.lines[target.lineIndex].productId = row['productId'];
    }
  }
  canReceive(row: any): boolean { return ['Approved', 'Sent', 'Partially received'].includes(row.status); }

  loadTolerances(): void {
    this.api.get<any>('/m07/settings/receipt-tolerances').subscribe({
      next: (value) => this.tolerances.set(value),
      error: () => this.error.set('Receipt tolerances are unavailable; check your M07 configuration permission.'),
    });
  }

  saveTolerances(): void {
    const settings = this.tolerances();
    if (!settings) return;
    this.api.put<any, any>('/m07/settings/receipt-tolerances', settings).subscribe({
      next: (value) => { this.tolerances.set(value); this.notice.set('Goods-receipt tolerances updated.'); },
      error: (error) => this.error.set(error?.error?.detail ?? 'Receipt tolerances could not be saved.'),
    });
  }

  create(): void {
    if (this.saving()) return;
    this.saving.set(true);
    const body = {
      ...this.draft,
      sourceSalesOrderId: this.draft.sourceSalesOrderId || null,
      siteId: this.draft.siteId || null,
      expectedDate: this.draft.expectedDate || null,
      idempotencyKey: crypto.randomUUID(),
      lines: this.draft.lines.map((line: any) => ({
        ...line, sourceSalesOrderLineId: line.sourceSalesOrderLineId || null,
        quantity: Number(line.quantity), rate: Number(line.rate),
      })),
      charges: [],
    };
    this.api.post<any, any>('/m07/purchase-orders', body).subscribe({
      next: (response) => {
        this.saving.set(false); this.creating.set(false);
        this.notice.set(`Draft ${response.number} created. Submit it for approval before supplier release.`);
        this.load();
      },
      error: (error) => { this.saving.set(false); this.error.set(error?.error?.detail ?? 'Purchase order could not be created.'); },
    });
  }

  requestApproval(row: any): void {
    this.transition(`/m07/purchase-orders/${row.purchaseOrderId}/request-approval`, row.version,
      'Approval request submitted.');
  }

  release(row: any): void {
    this.transition(`/m07/purchase-orders/${row.purchaseOrderId}/release`, row.version,
      'Purchase order released after M02 approval.');
  }

  markSent(row: any): void {
    this.supplierDispatchError.set('');
    this.supplierAcknowledgement = '';
    this.supplierDispatch.set(row);
  }

  readonly supplierDispatch = signal<any>(null);
  readonly supplierDispatchError = signal('');
  supplierAcknowledgement = '';

  saveSupplierDispatch(row: any): void {
    if (this.saving() || row.status !== 'Approved' && !this.supplierAcknowledgement.trim()) return;
    this.saving.set(true);
    this.supplierDispatchError.set('');
    this.api.post<{ communicationState: string }, { version: number; reason: string | null }>(
      `/m07/purchase-orders/${row.purchaseOrderId}/supplier-acknowledgement`,
      { version: row.version, reason: this.supplierAcknowledgement.trim() || null },
    ).subscribe({
      next: response => { this.saving.set(false); this.supplierDispatch.set(null); this.notice.set(response.communicationState); this.load(); },
      error: error => { this.saving.set(false); this.supplierDispatchError.set(error?.error?.detail ?? 'Supplier dispatch could not be saved.'); },
    });
  }

  private transition(path: string, version: number, success: string): void {
    this.api.post<any, any>(path, { version }).subscribe({
      next: (response) => { this.notice.set(response?.communicationState ?? success); this.load(); },
      error: (error) => this.error.set(error?.error?.detail ?? 'The purchase-order action failed.'),
    });
  }

  openDetail(row: any): void {
    this.api.get<any>(`/m07/purchase-orders/${row.purchaseOrderId}`).subscribe({
      next: (value) => this.detail.set(value),
      error: () => this.error.set('Purchase order details are unavailable.'),
    });
  }

  openReceipt(row: any): void {
    this.api.get<any>(`/m07/purchase-orders/${row.purchaseOrderId}`).subscribe({
      next: (value) => {
        this.receiving.set(value);
        this.receiptError.set('');
        this.receiptDraftSaved.set(false);
        this.receiptSubmissionId = crypto.randomUUID();
        this.receiptType = 'standard';
        this.directSiteTripId = '';
        this.supplierDeliveryReference = '';
        this.directSiteLoads.set([]);
        this.directSiteError.set('');
        this.directSiteLoading.set(false);
        this.receiptDraft = {
          receiptDate: new Date().toISOString().slice(0, 10),
          vehicleNumber: '',
          attachmentReference: '',
          lines: value.lines.filter((line: any) => line.orderedQuantity > line.receivedQuantity)
            .map((line: any) => this.receiptLineDraft(line)),
        };
      },
      error: () => this.error.set('Purchase order lines could not be loaded for receipt.'),
    });
  }

  changeReceiptType(type: 'standard' | 'direct'): void {
    const order = this.receiving();
    if (!order || this.saving() || this.receiptDraftSaved()) return;
    this.receiptType = type;
    this.directSiteTripId = '';
    this.supplierDeliveryReference = '';
    this.directSiteLoads.set([]);
    this.directSiteError.set('');
    this.directSiteLoading.set(false);
    this.receiptDraft.lines = type === 'direct' ? [] : order.lines.filter((line: any) => line.orderedQuantity > line.receivedQuantity)
      .map((line: any) => this.receiptLineDraft(line));
    if (type !== 'direct') return;
    this.directSiteLoading.set(true);
    this.api.get<{ rows: DirectSiteLoad[] }>(`/m07/purchase-orders/${order.purchaseOrderId}/direct-site-loads`).subscribe({
      next: ({ rows }) => { if (this.receiving() === order && this.receiptType === 'direct') { this.directSiteLoads.set(rows); this.directSiteLoading.set(false); } },
      error: () => { if (this.receiving() === order && this.receiptType === 'direct') { this.directSiteError.set('Supplier loads could not be loaded. Check your dispatch and procurement access.'); this.directSiteLoading.set(false); } },
    });
  }

  selectDirectSiteLoad(tripId: string): void {
    this.directSiteTripId = tripId;
    const load = this.directSiteLoads().find(x => x.tripId === tripId);
    const line = this.receiving()?.lines.find((x: any) => x.purchaseOrderLineId === load?.purchaseOrderLineId);
    this.receiptDraft.lines = load && line ? [this.receiptLineDraft(line, load.loadedQuantity)] : [];
  }

  private receiptLineDraft(line: any, receivedQuantity = Math.max(0.001, line.orderedQuantity - line.receivedQuantity)) {
    return { purchaseOrderLineId: line.purchaseOrderLineId, productNameSnapshot: line.productNameSnapshot, unitCode: line.unitCode,
      openQuantity: line.orderedQuantity - line.receivedQuantity, receivedQuantity, damagedQuantity: 0, shortQuantity: 0,
      lotOrHeatNumber: '', mtcReference: '', exceptionReason: '' };
  }

  createReceipt(): void {
    if (this.saving()) return;
    const order = this.receiving();
    if (!order) return;
    if (this.receiptType === 'direct' && (!this.directSiteTripId || !this.supplierDeliveryReference.trim() || this.receiptDraft.lines.length !== 1)) return;
    this.saving.set(true);
    this.receiptError.set('');
    const lines = this.receiptDraft.lines.map((line: any) => ({
      ...line,
      receivedQuantity: Number(line.receivedQuantity),
      exceptionReason: line.exceptionReason || null,
      lotOrHeatNumber: line.lotOrHeatNumber || null,
      mtcReference: line.mtcReference || null,
      manufacturerName: null,
    }));
    this.api.post<any, any>(`/m07/purchase-orders/${order.purchaseOrderId}/goods-receipts`, {
      ...this.receiptDraft, idempotencyKey: this.receiptSubmissionId, lines,
      directSite: this.receiptType === 'direct' ? { tripId: this.directSiteTripId, supplierDeliveryReference: this.supplierDeliveryReference.trim() } : null,
    }).subscribe({
      next: (receipt) => {
        this.receiptDraftSaved.set(true);
        if (receipt.status === 'Posted' || receipt.status === 'Pending approval') {
          this.finishReceipt(receipt);
          return;
        }
        this.api.post<any, any>(`/m07/goods-receipts/${receipt.goodsReceiptId}/post`, { version: receipt.version }).subscribe({
          next: (result) => this.finishReceipt(result),
          error: (error) => {
            this.saving.set(false);
            this.receiptError.set(error?.error?.detail ?? 'Receipt draft saved. Posting failed. Retry here.');
          },
        });
      },
      error: (error) => { this.saving.set(false); this.receiptError.set(error?.error?.detail ?? 'Goods receipt could not be created.'); },
    });
  }

  private finishReceipt(result: { status: string }): void {
    this.saving.set(false);
    this.receiving.set(null);
    this.notice.set(result.status === 'Pending approval' ? 'Goods receipt is awaiting approval.' :
      this.receiptType === 'direct' ? 'Direct-site receipt posted. Supplier quantities updated.' : 'Goods receipt posted. Quantities updated.');
    this.load();
  }

  private emptyDraft(): any {
    return {
      branchId: '', supplierPartyId: '', sourceSalesOrderId: '', siteId: '',
      orderDate: new Date().toISOString().slice(0, 10), expectedDate: '',
      paymentTerms: 'As agreed', deliveryTerms: 'As agreed', notes: '', lines: [this.newLine()],
    };
  }
}
