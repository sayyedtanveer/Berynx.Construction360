import { linkedRecordId } from '../../core/layout/linked-record';
import { ActivatedRoute } from '@angular/router';
import { CommonModule } from '@angular/common';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ModalDialogDirective } from '../../shared/ui/modal-dialog.directive';
import { IconComponent } from '../../shared/ui/icon.component';
import { ApiClient } from '../../core/api/api-client.service';

@Component({
  selector: 'app-m09-page',
  standalone: true,
  imports: [CommonModule, FormsModule, ModalDialogDirective, IconComponent],
  template: `
    <main class="workspace workroom">
      <header class="page-head">
        <div><h1>Delivery challans</h1>
          <p class="muted">Persisted trip challans, receiver-verification state, and unbilled ageing.</p></div>
        <button class="secondary" type="button" (click)="load()">Refresh</button>
      </header>
      <p class="notice">Print preview is available in the API as HTML. PDF generation, secure sharing, invoice creation, corrections and daily alerts are not connected yet.</p>
      <p class="error" role="alert" *ngIf="error()">{{ error() }}</p>
      <nav class="tabs crystal-tabs" aria-label="Challan status">
        <button *ngFor="let status of statuses" [attr.aria-pressed]="filter === status" type="button" (click)="setFilter(status)">{{ status }}</button>
      </nav>
      <section class="panel">
        <div class="filters">
          <input aria-label="Customer filter" placeholder="Customer ID" [(ngModel)]="customerId">
          <input aria-label="From date" type="date" [(ngModel)]="from">
          <input aria-label="To date" type="date" [(ngModel)]="to">
          <button class="secondary" type="button" (click)="load()">Apply filters</button>
        </div>
        <p *ngIf="loading()">Loading challans…</p>
        <p class="empty" *ngIf="!loading() && !items().length">No persisted challans match this filter.</p>
        <div class="table-wrap crystal-table-region" tabindex="0" role="region" aria-label="Results table" *ngIf="items().length">
          <table><thead><tr><th scope="col">Challan</th><th scope="col">Date</th><th scope="col">Customer / site</th><th scope="col">Order / product</th><th scope="col" class="numeric">Quantity</th><th scope="col" class="numeric">Value</th><th scope="col">Age</th><th scope="col">Status</th><th></th></tr></thead>
            <tbody><tr *ngFor="let row of items()">
              <td><strong>{{ row.number }}</strong><small>{{ row.evidenceState }}</small></td>
              <td>{{ row.challanDate | date:'mediumDate' }}</td>
              <td>{{ row.customerNameSnapshot }}<small>{{ row.siteAddressSnapshot }}</small></td>
              <td>{{ row.orderNumberSnapshot }}<small>{{ row.productNameSnapshot }}</small></td>
              <td class="numeric">{{ row.deliveredQuantity | number:'1.0-3' }}</td>
              <td class="numeric">{{ row.deliveredValueSnapshot | currency:'INR':'symbol':'1.2-2' }}</td>
              <td><span [class.aged]="row.ageDays > ageingDays">{{ row.ageDays }} days</span></td>
              <td><span class="chip">{{ row.status }}</span></td>
              <td><button class="secondary compact" type="button" (click)="open(row.challanId)">Details</button></td>
            </tr></tbody>
          </table>
        </div>
        <footer *ngIf="total()"><span>{{ total() }} challans · page {{ page }}</span>
          <div><button class="secondary compact" type="button" [disabled]="page <= 1" (click)="changePage(page - 1)">Previous</button>
            <button class="secondary compact" type="button" [disabled]="page * pageSize >= total()" (click)="changePage(page + 1)">Next</button></div></footer>
      </section>
      <dialog appModal class="drawer" *ngIf="detail()" aria-label="Challan detail" (cancel)="detail.set(null)" (dismiss)="detail.set(null)">
        <header><div><h2>{{ detail().challan.number }}</h2></div>
          <button class="crystal-icon-button" type="button" (click)="detail.set(null)" aria-label="Close"><app-icon name="close" /></button></header>
        <p><span class="chip">{{ detail().challan.status }}</span> · {{ detail().challan.evidenceState }}</p>
        <div class="facts">
          <div><small>Customer</small><strong>{{ detail().challan.customerNameSnapshot }}</strong></div>
          <div><small>Site</small><strong>{{ detail().challan.siteAddressSnapshot }}</strong></div>
          <div><small>Order / PO</small><strong>{{ detail().challan.orderNumberSnapshot }} · {{ detail().challan.customerPoNumberSnapshot || '—' }}</strong></div>
          <div><small>Product / quantity</small><strong>{{ detail().challan.productNameSnapshot }} · {{ detail().challan.deliveredQuantity }} {{ detail().challan.unitCodeSnapshot }}</strong></div>
          <div><small>Value snapshot</small><strong>{{ detail().challan.deliveredValueSnapshot | currency:'INR':'symbol':'1.2-2' }}</strong></div>
          <div><small>Delivery</small><strong>{{ detail().challan.deliveredAt | date:'medium' }}</strong></div>
          <div><small>Vehicle / driver</small><strong>{{ detail().challan.vehicleNumberSnapshot }} · {{ detail().challan.driverNameSnapshot }}</strong></div>
          <div><small>Plant / batch</small><strong>{{ detail().challan.plantNameSnapshot }} · {{ detail().challan.batchSlipNumber }}</strong></div>
          <div><small>Receiver</small><strong>{{ detail().challan.receiverName || 'Not recorded' }} · {{ detail().challan.receiverMobile || '—' }}</strong></div>
          <div><small>Invoice</small><strong>{{ detail().challan.invoiceId || 'Awaiting invoicing' }}</strong></div>
        </div>
        <h3>History</h3><div class="history" *ngFor="let event of detail().history">
          <strong>{{ event.eventType }}</strong><small>{{ event.occurredAt | date:'medium' }}</small>
        </div>
        <h3>Corrections</h3><div class="empty" *ngIf="!detail().revisions.length">No correction revisions recorded.</div>
        <div class="history" *ngFor="let revision of detail().revisions">
          <strong>Revision {{ revision.revisionNumber }} · {{ revision.status }}</strong>
          <small>{{ revision.originalQuantity }} → {{ revision.correctedQuantity }} · {{ revision.reason }}</small>
        </div>
      </dialog>
    </main>
  `,
  styles: [`
    .workspace{color:var(--ink,#292723)}
    .page-head{display:flex;align-items:flex-start;justify-content:space-between;gap:var(--space-6)}
    .eyebrow{font-size:var(--font-size-xs);letter-spacing:.12em;color:var(--brand);font-weight:700}
    h1{font-size:var(--font-page-title);margin:var(--space-1) 0}.muted,small{color:var(--text-secondary)}small{display:block;margin-top:var(--space-1)}
    .notice{background:var(--info-light);padding:var(--space-3);border-radius:var(--radius-md);font-size:var(--font-size-sm);line-height:1.5}
    .error{color:var(--danger)}
    .tabs button,.secondary{border:0;border-radius:var(--radius-md);padding:var(--space-2) var(--space-3);background:var(--surface-hover);color:var(--text-primary);cursor:pointer}.panel{margin-top:var(--space-4);background:var(--surface-raised);border:1px solid var(--border-default);border-radius:var(--radius-lg);padding:var(--space-4)}
    .filters{display:flex;gap:var(--space-3);margin-bottom:var(--space-3)}input{font:inherit;min-width:0;padding:var(--space-2) var(--space-3);border:1px solid var(--control-border);border-radius:var(--radius-md)}
    .table-wrap{overflow:auto}table{width:100%;border-collapse:collapse}th,td{text-align:left;padding:var(--space-3);border-bottom:1px solid var(--border-default);font-size:var(--font-size-sm)}
    th{color:var(--text-secondary);font-weight:600;white-space:nowrap}.chip{background:var(--surface-hover);border-radius:var(--radius-md);padding:var(--space-1) var(--space-2);font-size:var(--font-size-xs)}
    .aged{color:var(--warning);font-weight:700}.compact{padding:var(--space-2) var(--space-3);font-size:var(--font-size-xs)}.empty{padding:var(--space-4);color:var(--text-secondary)}
    footer{display:flex;justify-content:space-between;padding-top:14px}
    .drawer{position:fixed;right:0;top:0;bottom:0;width:min(650px,95vw);overflow:auto;background:var(--surface-hover);padding:var(--space-6);z-index:11}
    .drawer header{display:flex;justify-content:space-between;align-items:center;border-bottom:1px solid var(--border-default);padding-bottom:16px}
    .drawer h2{margin:var(--space-1) 0}.icon{border:0;background:none;font-size:var(--font-size-3xl);cursor:pointer}.facts{display:grid;gap:var(--space-3);margin:var(--space-4) 0}
    .history{display:flex;justify-content:space-between;gap:var(--space-3);padding:var(--space-3);background:var(--surface-raised);border:1px solid var(--border-default);margin:var(--space-2) 0}
    @media(max-width:740px){.workspace{}.filters{flex-direction:column}.page-head{align-items:center}table{min-width:950px}}
  `],
})
export class M09Page implements OnInit, OnDestroy {
  private readonly api = inject(ApiClient);
  readonly items = signal<any[]>([]);
  readonly total = signal(0);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly detail = signal<any | null>(null);
  readonly ageingDays = 7;
  statuses = ['Unbilled', 'Unverified', 'Billed', 'Cancelled', 'All'];
  filter = 'Unbilled';
  customerId = '';
  from = '';
  to = '';
  page = 1;
  pageSize = 50;

  private readonly evidenceUpdated = () => this.load();

  private readonly route = inject(ActivatedRoute, { optional: true });

  ngOnInit(): void {
    this.load();
    const record = linkedRecordId(this.route);
    if (record) this.open(record);
    window.addEventListener('m08:evidence-updated', this.evidenceUpdated);
  }

  ngOnDestroy(): void {
    window.removeEventListener('m08:evidence-updated', this.evidenceUpdated);
  }

  setFilter(status: string): void { this.filter = status; this.page = 1; this.load(); }
  changePage(page: number): void { this.page = page; this.load(); }

  load(): void {
    this.loading.set(true);
    const params = new URLSearchParams({ page: String(this.page), pageSize: String(this.pageSize) });
    if (this.filter !== 'All') {
      params.set('status', this.filter === 'Unbilled' ? 'Delivered' : this.filter === 'Billed' ? 'Invoiced' : this.filter);
    }
    if (this.customerId) params.set('customerId', this.customerId);
    if (this.from) params.set('from', this.from);
    if (this.to) params.set('to', this.to);
    this.api.get<any>(`/m09/challans?${params.toString()}`).subscribe({
      next: (data) => { this.items.set(data.items); this.total.set(data.total); this.loading.set(false); },
      error: () => { this.error.set('Challans unavailable. Check M09 activation and your role.'); this.loading.set(false); },
    });
  }

  open(challanId: string): void {
    this.api.get<any>(`/m09/challans/${challanId}`).subscribe({
      next: (data) => this.detail.set(data),
      error: () => this.error.set('Challan detail is unavailable.'),
    });
  }
}
