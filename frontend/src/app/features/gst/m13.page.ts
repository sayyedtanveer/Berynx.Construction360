import { CommonModule } from '@angular/common';
import { HttpContext } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Subject, catchError, finalize, map, of, switchMap } from 'rxjs';
import { ApiClient } from '../../core/api/api-client.service';
import { HANDLE_READ_ERROR_LOCALLY } from '../../core/http/api-error.interceptor';
import { GstDocumentRegisterComponent } from './gst-document-register.component';

@Component({
  selector: 'app-m13-page',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, GstDocumentRegisterComponent],
  template: `
    <main class="workspace workroom">
      <header class="page-head"><div><h1>GST workspace</h1>
        <p class="muted">Review posted invoices and adjustments by voucher date before filing.</p></div>
        <div class="controls"><input aria-label="GST period" type="month" [(ngModel)]="month" (change)="changePeriod()" [disabled]="filing() || exporting()">
          <button class="secondary" type="button" [disabled]="loading() || filing() || exporting()" (click)="load()">Re-check</button></div></header>
      <p class="notice">Use this internal workspace to review posted source documents. Confirm return figures and file in the GST portal.</p>
      <p class="error" role="alert" *ngIf="error()">{{ error() }}</p><p class="success" role="status" *ngIf="notice()">{{ notice() }}</p>
      <p *ngIf="loading()">Checking posted source documents…</p>
      <section class="hero" *ngIf="workspace() as data">
        <div><small>Readiness</small><strong>{{ data.readinessPercent }}%</strong></div>
        <div><small>Blocking errors</small><strong>{{ data.blockingErrors }}</strong></div>
        <div><small>Posted invoices</small><strong>{{ data.invoices.length }}</strong></div>
        <div><small>Period</small><strong>{{ data.status }}</strong></div>
      </section>
      <div class="actions">
        <button class="secondary" type="button" [disabled]="!workspace()?.canExportOutward || workspace()?.blockingErrors > 0 || exporting()" (click)="exportJson()">Export internal JSON</button>
        <button class="primary" type="button" [disabled]="!workspace() || workspace().blockingErrors > 0 || workspace().status === 'Filed' || filing()" (click)="markFiled()">{{ filing() ? 'Recording…' : 'Record manually filed' }}</button>
        <button class="crystal-secondary" type="button" [disabled]="!workspace()" aria-controls="gst-register"
          [attr.aria-expanded]="showDocumentRegister()" (click)="showDocumentRegister.set(!showDocumentRegister())">
          {{ showDocumentRegister() ? 'Hide document register' : 'E-invoice and e-way bill register' }}
        </button>
      </div>
      <div id="gst-register">
        @if (showDocumentRegister() && workspace()) {
          <app-gst-document-register [periodStart]="periodStart()" />
        }
      </div>
      <section class="grid">
        <article class="panel"><p class="eyebrow">GSTR-1 OUTWARD</p><h2>Posted outward movements</h2>
          <p class="empty" *ngIf="!workspace()?.outwardMovements?.length">No matched outward postings in this period.</p>
          <div class="row" *ngFor="let source of workspace()?.outwardMovements">
            <div><strong>{{ movementName(source.kind, source.reversalOfVoucherId) }} · {{ source.documentNumber || 'Unnumbered' }}</strong>
              <small>{{ source.voucherDate | date:'mediumDate' }} ·
                <a [routerLink]="['/m12/accounting/vouchers', source.voucherId]">Voucher {{ source.voucherNumber }}</a>
              </small>
              <small *ngIf="source.customerName">{{ source.customerName }} · GSTIN {{ source.customerGstin || 'missing' }} · Place {{ source.placeOfSupply || 'missing' }}</small>
              <small *ngIf="source.kind === 'Invoice'">
                <a routerLink="/m10/invoices" [queryParams]="{ record: source.documentId }">Open invoice</a>
              </small>
              <small *ngIf="source.kind !== 'Invoice'">
                <a [routerLink]="['/m11/notes', source.documentId]">Open note</a>
                <ng-container *ngIf="source.invoiceId"> · <a routerLink="/m10/invoices" [queryParams]="{ record: source.invoiceId }">{{ source.invoiceNumber }}</a></ng-container>
              </small>
            </div>
            <div><div>Taxable {{ source.taxable | currency:'INR':'symbol':'1.2-2' }}</div>
              <div>GST {{ source.outputTax | currency:'INR':'symbol':'1.2-2' }}</div>
              <small *ngIf="source.cgst">CGST {{ source.cgst | currency:'INR':'symbol':'1.2-2' }}</small>
              <small *ngIf="source.sgst">SGST {{ source.sgst | currency:'INR':'symbol':'1.2-2' }}</small>
              <small *ngIf="source.igst">IGST {{ source.igst | currency:'INR':'symbol':'1.2-2' }}</small>
            </div>
          </div>
          <footer><strong>Taxable {{ workspace()?.outwardTax?.taxable | currency:'INR':'symbol':'1.2-2' }}</strong>
            <span>Output GST {{ workspace()?.outwardTax?.total | currency:'INR':'symbol':'1.2-2' }}</span></footer>
        </article>
        <article class="panel"><p class="eyebrow">GSTR-3B WORKING</p><h2>Source totals</h2>
          <div class="row"><span>Output tax</span><strong>{{ workspace()?.gstr3b?.outputTax | currency:'INR':'symbol':'1.2-2' }}</strong></div>
          <div class="row"><span>Booked eligible purchase tax</span><strong>{{ workspace()?.itc?.eligible | currency:'INR':'symbol':'1.2-2' }}</strong></div>
          <div class="row"><span>Booked ineligible purchase tax</span><strong>{{ workspace()?.itc?.ineligible | currency:'INR':'symbol':'1.2-2' }}</strong></div>
          <div class="row"><span>Return net payable</span><strong>Pending reconciliation</strong></div>
          <p class="notice">{{ workspace()?.itc?.status }}</p>
        </article>
      </section>
      <section class="panel"><p class="eyebrow">EXCEPTIONS</p><h2>Pre-export checks</h2>
        <p class="empty" *ngIf="!workspace()?.exceptions?.length">No outward posting exceptions for the current period.</p>
        <div class="row" *ngFor="let exception of workspace()?.exceptions">
          <div><strong>{{ exception.code }}</strong>
            <small *ngIf="exception.invoiceId"><a routerLink="/m10/invoices" [queryParams]="{ record: exception.invoiceId }" target="_blank" rel="noopener">Open invoice<span class="sr-only"> (opens in a new tab)</span></a></small>
            <small *ngIf="exception.noteId"><a [routerLink]="['/m11/notes', exception.noteId]">Open note</a></small>
            <small *ngIf="exception.voucherId"><a [routerLink]="['/m12/accounting/vouchers', exception.voucherId]">Open voucher</a></small>
          </div>
          <span class="chip">{{ exception.severity }}</span>
        </div>
      </section>
      <section class="panel" *ngIf="workspace()?.itc as purchaseTax"><p class="eyebrow">PURCHASE TAX</p>
        <div class="register-heading">
          <h2>Supplier bill postings</h2>
          <button *ngIf="purchaseTax.canExport" class="crystal-secondary" type="button" [disabled]="exporting()" (click)="exportPurchaseTax()">Download booked register CSV</button>
        </div>
        <p class="empty" *ngIf="!purchaseTax.sources?.length">No matched supplier bill tax postings in this period.</p>
        <div class="row" *ngFor="let source of purchaseTax.sources">
          <div><strong>{{ source.supplierInvoiceNumber }}<ng-container *ngIf="source.supplierName"> · {{ source.supplierName }}</ng-container></strong>
            <small>{{ source.voucherDate | date:'mediumDate' }} · {{ source.isReversal ? 'Reversal' : 'Purchase posting' }}</small></div>
          <div><div>Eligible {{ source.bookedEligibleTax | currency:'INR':'symbol':'1.2-2' }}</div><div>Ineligible {{ source.bookedIneligibleTax | currency:'INR':'symbol':'1.2-2' }}</div></div>
        </div>
        <div *ngIf="purchaseTax.agedUnpaidReview as review">
          <h3>Unpaid purchase tax review</h3>
          <p>Eligible tax on open supplier bills beyond 180 days as of {{ review.asOf | date:'mediumDate' }}. Review before making a tax adjustment.</p>
          <p class="empty" *ngIf="!review.total">No matched supplier bills need review for this check.</p>
          <p *ngIf="review.total > review.rows.length">Showing {{ review.rows.length }} of {{ review.total }} bills.</p>
          <div class="row" *ngFor="let bill of review.rows"><strong>{{ bill.supplierInvoiceNumber }}</strong><span>{{ bill.invoiceDate | date:'mediumDate' }}</span></div>
        </div>
      </section>
      <section class="panel"><p class="eyebrow">HSN</p><h2>Invoice product movements</h2>
        <p>Credit and debit notes are included in the outward totals. Their source records carry no product breakdown.</p>
        <div class="row" *ngFor="let line of workspace()?.lines">
          <span>{{ line.hsnCodeSnapshot || 'Missing HSN' }} · {{ line.productNameSnapshot }}<small *ngIf="line.reversalOfVoucherId">Invoice reversal</small></span>
          <span>{{ line.taxableAmount | currency:'INR':'symbol':'1.2-2' }} · {{ line.taxPercent }}%</span>
        </div>
      </section>
      <details class="panel" *ngIf="workspace()?.postedInvoiceCharges?.length">
        <summary>Invoice charge movements</summary>
        <div class="row" *ngFor="let charge of workspace().postedInvoiceCharges">
          <div><strong>{{ charge.description }}</strong>
            <small>{{ charge.sacCode ? 'SAC ' + charge.sacCode : 'SAC missing' }} · {{ charge.taxPercent }}%
              <ng-container *ngIf="charge.reversalOfVoucherId"> · Reversal</ng-container></small>
            <a [routerLink]="['/m12/accounting/vouchers', charge.voucherId]">Open voucher</a>
          </div>
          <div><strong>{{ charge.taxableAmount | currency:'INR':'symbol':'1.2-2' }}</strong>
            <small *ngIf="charge.cgstAmount">CGST {{ charge.cgstAmount | currency:'INR':'symbol':'1.2-2' }}</small>
            <small *ngIf="charge.sgstAmount">SGST {{ charge.sgstAmount | currency:'INR':'symbol':'1.2-2' }}</small>
            <small *ngIf="charge.igstAmount">IGST {{ charge.igstAmount | currency:'INR':'symbol':'1.2-2' }}</small>
          </div>
        </div>
      </details>
    </main>
  `,
  styles: [`
    .workspace{color:var(--ink,#292723)}
    .page-head{display:flex;justify-content:space-between;align-items:flex-start;gap:var(--space-5)}.eyebrow{font-size:var(--font-size-xs);letter-spacing:.12em;color:var(--brand);font-weight:700}
    h1{font-size:var(--font-page-title);margin:var(--space-1) 0}.muted,small{color:var(--text-secondary)}small{display:block;margin-top:var(--space-1)}
    .controls,.actions{display:flex;gap:var(--space-3)}button{border:0;border-radius:var(--radius-md);padding:var(--space-3) var(--space-3);cursor:pointer}
    input{font:inherit;padding:var(--space-2);border:1px solid var(--control-border);border-radius:var(--radius-md)}.primary{background:var(--copper-action);color:var(--text-inverse)}.secondary{background:var(--surface-hover);color:var(--text-primary)}
    .notice{background:var(--info-light);padding:var(--space-3);border-radius:var(--radius-md);font-size:var(--font-size-sm);line-height:1.5}.error{color:var(--danger)}.success{color:var(--success)}
    .hero{display:grid;grid-template-columns:repeat(4,1fr);gap:var(--space-3);margin:var(--space-4) 0}.hero div,.panel{background:var(--surface-raised);border:1px solid var(--border-default);border-radius:var(--radius-lg);padding:var(--space-4)}
    .hero small{display:block}.hero strong{display:block;font-size:var(--font-size-3xl);margin-top:5px}.actions{margin:var(--space-3) 0 var(--space-4)}
    .grid{display:grid;grid-template-columns:1.4fr 1fr;gap:var(--space-3)}.panel{margin-bottom:var(--space-3)}.row,footer{display:flex;justify-content:space-between;align-items:center;gap:var(--space-3);padding:var(--space-3) 0;border-bottom:1px solid var(--border-default);font-size:var(--font-size-sm)}
    footer{border:0}.empty{padding:var(--space-3);color:var(--text-secondary)}.chip{background:var(--surface-hover);border-radius:var(--radius-md);padding:var(--space-1) var(--space-2);font-size:var(--font-size-xs)}
    .register-heading{display:flex;align-items:center;justify-content:space-between;gap:var(--space-3);flex-wrap:wrap}
    @media(max-width:760px){.workspace{}.page-head{display:block}.controls{margin-top:var(--space-3)}.hero{grid-template-columns:repeat(2,1fr)}.grid{grid-template-columns:1fr}.actions{flex-direction:column}}
  `],
})
export class M13Page implements OnInit {
  private readonly api = inject(ApiClient);
  private readonly loadPeriod = new Subject<string | null>();
  readonly workspace = signal<any | null>(null);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly notice = signal('');
  readonly exporting = signal(false);
  readonly filing = signal(false);
  protected readonly showDocumentRegister = signal(false);
  month = new Date().toISOString().slice(0, 7);

  constructor() {
    this.loadPeriod.pipe(
      switchMap(period => period === null
        ? of({ data: null, error: 'Choose a valid GST month.' })
        : this.api.get<any>(`/m13/workspace?periodStart=${period}`, new HttpContext().set(HANDLE_READ_ERROR_LOCALLY, true))
        .pipe(map(data => ({ data, error: '' })), catchError(() =>
          of({ data: null, error: 'GST workspace unavailable. Check M13 activation and your role.' })))),
      takeUntilDestroyed(),
    ).subscribe(({ data, error }) => {
      this.workspace.set(data);
      this.error.set(error);
      this.loading.set(false);
    });
  }

  ngOnInit(): void { this.load(); }
  protected periodStart(): string { return `${this.month}-01`; }

  protected movementName(kind: string, reversal: string | null): string {
    const label = kind === 'CreditNote' ? 'Credit note' : kind === 'DebitNote' ? 'Debit note' : 'Invoice';
    return reversal ? label + ' reversal' : label;
  }

  changePeriod(): void {
    this.notice.set('');
    this.load();
  }

  load(): void {
    this.workspace.set(null);
    this.error.set('');
    const valid = /^\d{4}-(0[1-9]|1[0-2])$/.test(this.month) && !this.month.startsWith('0000-') && this.month !== '9999-12';
    this.loading.set(valid);
    this.loadPeriod.next(valid ? this.periodStart() : null);
  }

  exportJson(): void {
    if (!this.workspace()?.canExportOutward || this.workspace()?.blockingErrors > 0 || this.exporting()) return;
    const month = this.month;
    this.exporting.set(true);
    this.error.set('');
    this.notice.set('');
    this.api.get<any>(`/m13/gstr1/export?periodStart=${this.periodStart()}`, new HttpContext().set(HANDLE_READ_ERROR_LOCALLY, true))
      .pipe(finalize(() => this.exporting.set(false))).subscribe({
      next: (data) => {
        this.download(new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' }), `gstr1-internal-${month}.json`);
        this.notice.set('Internal JSON extract downloaded; it is not validated for portal upload.');
      },
      error: (error) => this.error.set(error?.error?.detail ?? 'GST export could not be generated.'),
    });
  }

  exportPurchaseTax(): void {
    if (!this.workspace()?.itc?.canExport || this.exporting()) return;
    const month = this.month;
    this.exporting.set(true);
    this.error.set('');
    this.notice.set('');
    this.api.getBlob(`/m13/purchase-tax/export.csv?periodStart=${this.periodStart()}`,
      new HttpContext().set(HANDLE_READ_ERROR_LOCALLY, true)).pipe(finalize(() => this.exporting.set(false))).subscribe({
      next: data => {
        this.download(data, `booked-purchase-tax-${month}.csv`);
        this.notice.set('Booked purchase-tax register downloaded.');
      },
      error: ({ status }) => this.error.set(status === 409
        ? 'The register exceeds 10,000 rows. A branch-scoped exporter can generate a smaller extract.'
        : 'The register could not be downloaded. Check your GST export access.'),
    });
  }

  private download(data: Blob, filename: string): void {
    const url = URL.createObjectURL(data);
    const link = document.createElement('a');
    link.href = url;
    link.download = filename;
    link.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }

  markFiled(): void {
    if (!this.workspace() || this.workspace().blockingErrors > 0 || this.workspace().status === 'Filed' || this.filing()) return;
    this.filing.set(true);
    this.error.set('');
    this.api.post<any, any>('/m13/periods/filed', {
      periodStart: this.periodStart(), externalAcknowledgement: '',
    }).pipe(finalize(() => this.filing.set(false))).subscribe({
      next: () => { this.notice.set('Period marked filed in the application. External portal filing was not performed.'); this.load(); },
      error: (error) => this.error.set(error?.error?.detail ?? 'GST period could not be marked filed.'),
    });
  }
}
