import { CommonModule } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { ApiClient } from '../../core/api/api-client.service';

@Component({
  selector: 'app-m16-page',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  template: `
    <main class="workspace workroom">
      <header class="page-head"><div><h1>Reports</h1>
        <p class="muted">Select a report and apply its filters.</p></div>
        <button class="secondary" (click)="loadCatalog()">Refresh catalogue</button></header>
      <p class="error" role="alert" *ngIf="error()">{{ error() }}</p><p class="success" role="status" *ngIf="notice()">{{ notice() }}</p>
      <section class="panel" aria-label="Report criteria">
        <div class="form">
          <label>Report<select [(ngModel)]="code" [disabled]="running()"><option *ngFor="let item of catalog()?.available" [value]="item">{{ reportName(item) }}</option></select></label>
          @if (code === ageingCode) {
            <label>As on<input type="date" [(ngModel)]="ageingAsOf" [max]="indiaBusinessDate"></label>
            <label>Ageing
              <select [(ngModel)]="ageingBucket">
                <option value="">All balances</option>
                @for (bucket of ageingBuckets; track bucket) { <option [value]="bucket">{{ bucket }}</option> }
              </select>
            </label>
            <p class="muted">Uses verified invoice and settlement postings through the selected date. Unlinked legacy balances need separate reconciliation.</p>
          } @else if (code === goodsReceivedCode) {
            <label>As on<input type="date" [(ngModel)]="goodsReceivedAsOf" [max]="indiaBusinessDate"></label>
            <label>Supplier<input type="search" [(ngModel)]="supplier" maxlength="240" placeholder="Supplier name"></label>
            <label>Product<input type="search" [(ngModel)]="purchaseProduct" maxlength="240" placeholder="Product name or code"></label>
            <label>Minimum age in days<input type="number" min="0" step="1" [(ngModel)]="minimumAgeDays"></label>
            <p class="muted">Open quantities exclude damage, shortages and matched bills posted through the selected date. Values use PO rates before GST.</p>
          } @else {
            <label>From<input type="date" [(ngModel)]="from"></label><label>To<input type="date" [(ngModel)]="to"></label>
          }
        </div>
        <details class="advanced-filters"><summary>Advanced filters</summary><div class="form">
          <label>Branch ID (optional)<input [(ngModel)]="branchId"></label>
          @if (code !== goodsReceivedCode) {
            <label>Customer ID (optional)<input [(ngModel)]="customerId"></label>
          }
          @if (code !== ageingCode && code !== goodsReceivedCode) {
            <label>Site ID (optional)<input [(ngModel)]="siteId"></label>
            <label>Product ID (optional)<input [(ngModel)]="productId"></label>
          }
        </div>
        </details>
        <div class="actions"><button class="primary" type="button" [disabled]="!code || running() || exporting()" (click)="run()">{{ running() ? 'Running…' : 'Run report' }}</button>
          <button class="secondary" type="button" [disabled]="!report() || running() || exporting()" (click)="exportCsv()">{{ exporting() ? 'Downloading…' : 'Export CSV (audited)' }}</button></div>
      </section>
      <section class="panel" *ngIf="report() as result">
        <div class="report-head"><div><h2>{{ reportName(result.reportCode) }}</h2>
          <small>{{ result.reportCode === ageingCode || result.reportCode === goodsReceivedCode ? 'As on ' + result.to : result.from + ' to ' + result.to }} · Refreshed {{ result.lastRefreshedAt | date:'medium' }}</small></div></div>
        <div class="table-wrap crystal-table-region" tabindex="0" role="region" aria-label="Results table"><table><thead><tr><th *ngFor="let column of result.columns">{{ column }}</th></tr></thead>
          <tbody><tr *ngFor="let row of result.rows; index as rowIndex">
            <td *ngFor="let column of result.columns" [class.numeric]="numeric(row[column])">
              @if (result.reportCode === ageingCode && column === 'Invoice' && result.sourceRecordIds?.[rowIndex]) {
                <a routerLink="/m10/invoices" [queryParams]="{ record: result.sourceRecordIds[rowIndex] }" target="_blank" rel="noopener">
                  {{ format(row[column]) }}<span class="sr-only"> (opens in a new tab)</span>
                </a>
              } @else if (result.reportCode === goodsReceivedCode && column === 'Goods receipt' && result.sourceRecordIds?.[rowIndex]) {
                <a [routerLink]="['/m07/procurement/goods-receipts', result.sourceRecordIds[rowIndex]]">
                  {{ format(row[column]) }}
                </a>
              } @else { {{ format(row[column]) }} }
            </td>
          </tr></tbody>
          <tfoot><tr><th *ngFor="let column of result.columns">{{ result.totals[column] ?? (column === result.columns[0] ? 'Total' : '') }}</th></tr></tfoot>
        </table></div>
        <p class="empty" *ngIf="!result.rows.length">{{ result.reportCode === goodsReceivedCode ? 'No unbilled receipts match these filters.' : 'No matching source transactions in this period.' }}</p>
      </section>
      <details class="panel"><summary>Unavailable reports</summary>
        <p class="notice" *ngFor="let item of catalog()?.pending">{{ item }}</p>
      </details>
    </main>
  `,
  styles: [`
    .workspace{color:var(--ink,#292723)}.page-head{display:flex;justify-content:space-between;gap:var(--space-4)}
    .eyebrow{font-size:var(--font-size-xs);letter-spacing:.12em;color:var(--brand);font-weight:700}h1{font-size:var(--font-page-title);margin:var(--space-1) 0}.muted,small{color:var(--text-secondary)}
    .panel{background:var(--surface-raised);border:1px solid var(--border-default);border-radius:var(--radius-lg);padding:var(--space-4);margin:var(--space-3) 0}.form{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:var(--space-3)}
    label{font-size:var(--font-size-xs);display:grid;gap:5px;color:var(--text-primary)}input,select{font:inherit;padding:var(--space-2);border:1px solid var(--control-border);border-radius:var(--radius-md);min-width:0}
    .actions{display:flex;gap:var(--space-3);margin-top:var(--space-3)}.primary,.secondary{border:0;border-radius:var(--radius-md);padding:var(--space-2) var(--space-3);cursor:pointer}
    .primary{background:var(--copper-action);color:var(--text-inverse)}.secondary{background:var(--surface-hover);color:var(--text-primary)}.error{color:var(--danger)}.success{color:var(--success)}
    .notice{background:var(--info-light);border-radius:var(--radius-md);padding:var(--space-3);font-size:var(--font-size-sm)}.table-wrap{overflow:auto}table{border-collapse:collapse;width:100%;font-size:var(--font-size-sm)}th,td{text-align:left;padding:var(--space-3);border-bottom:1px solid var(--border-default);white-space:nowrap}tfoot{background:var(--surface-hover)}
    .empty{color:var(--text-secondary)}.report-head{margin-bottom:var(--space-3)}summary{cursor:pointer;padding-block:var(--space-2);font-weight:var(--font-weight-semibold)}.advanced-filters{margin-block-start:var(--space-2)}
    @media(max-width:760px){.workspace{}.form{grid-template-columns:repeat(2,minmax(0,1fr))}.page-head{display:block}}
  `],
})
export class M16Page implements OnInit {
  private readonly api = inject(ApiClient);
  readonly catalog = signal<any | null>(null);
  readonly report = signal<any | null>(null);
  readonly error = signal('');
  readonly notice = signal('');
  readonly running = signal(false);
  readonly exporting = signal(false);
  readonly ageingCode = 'R-A01';
  readonly goodsReceivedCode = 'R-P03';
  readonly ageingBuckets = ['Current', '1–30 days overdue', '31–60 days overdue',
    '61–90 days overdue', 'Over 90 days overdue', 'Due date missing'];
  ageingBucket = '';
  readonly indiaBusinessDate = new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Kolkata',
    year: 'numeric', month: '2-digit', day: '2-digit' }).format(new Date());
  ageingAsOf = '';
  goodsReceivedAsOf = '';
  supplier = '';
  purchaseProduct = '';
  minimumAgeDays: number | null = null;
  private completedRequest: { code: string; query: string; from: string } | null = null;
  code = 'R-S03';
  from = new Date(Date.UTC(new Date().getUTCFullYear(), new Date().getUTCMonth(), 1)).toISOString().slice(0, 10);
  to = new Date().toISOString().slice(0, 10);
  branchId = ''; customerId = ''; siteId = ''; productId = '';

  ngOnInit(): void { this.loadCatalog(); }
  loadCatalog(): void {
    this.api.get<any>('/m16/catalog').subscribe({
      next: (value) => { this.catalog.set(value); if (!value.available.includes(this.code)) this.code = value.available[0] ?? ''; },
      error: () => this.error.set('Report catalogue unavailable. Check M16 module activation and permissions.'),
    });
  }
  protected numeric(value: unknown): boolean { return typeof value === 'number'; }
  reportName(code: string): string {
    return ({ 'R-S03': 'Pending orders', 'R-D01': 'RMC delivery summary', 'R-D04': 'Unbilled challans ageing',
      'R-X01': 'Expense analytics', 'R-A01': 'Receivable ageing', 'R-P03': 'Goods received not billed' } as Record<string, string>)[code] ?? code;
  }
  private query(): string {
    const params = new URLSearchParams();
    if (this.branchId.trim()) params.set('branchId', this.branchId.trim());
    if (this.code === this.goodsReceivedCode) {
      if (this.goodsReceivedAsOf) params.set('to', this.goodsReceivedAsOf);
      if (this.supplier.trim()) params.set('supplier', this.supplier.trim());
      if (this.purchaseProduct.trim()) params.set('product', this.purchaseProduct.trim());
      if (this.minimumAgeDays !== null) params.set('minimumAgeDays', String(this.minimumAgeDays));
      return params.toString();
    }
    if (this.customerId.trim()) params.set('customerId', this.customerId.trim());
    if (this.code === this.ageingCode) {
      if (this.ageingAsOf) params.set('to', this.ageingAsOf);
      if (this.ageingBucket) params.set('ageingBucket', this.ageingBucket);
    } else {
      params.set('from', this.from);
      params.set('to', this.to);
      if (this.siteId.trim()) params.set('siteId', this.siteId.trim());
      if (this.productId.trim()) params.set('productId', this.productId.trim());
    }
    return params.toString();
  }
  run(): void {
    if (!this.code || this.running() || this.exporting()) return;
    if (this.code === this.goodsReceivedCode && this.minimumAgeDays !== null &&
        (!Number.isInteger(this.minimumAgeDays) || this.minimumAgeDays < 0)) {
      this.error.set('Enter a non-negative whole number for minimum age.');
      return;
    }
    const code = this.code;
    const query = this.query();
    this.error.set('');
    this.notice.set('');
    this.report.set(null);
    this.completedRequest = null;
    this.running.set(true);
    this.api.get<any>(`/m16/reports/${code}?${query}`).pipe(finalize(() => this.running.set(false))).subscribe({
      next: value => {
        const exportQuery = new URLSearchParams(query);
        exportQuery.set('from', value.from);
        exportQuery.set('to', value.to);
        if (value.snapshotToken) exportQuery.set('snapshot', value.snapshotToken);
        this.completedRequest = { code, query: exportQuery.toString(), from: value.from };
        this.report.set(value);
      },
      error: () => this.error.set('Report unavailable or filters exceed your permitted data scope.'),
    });
  }
  exportCsv(): void {
    const request = this.completedRequest;
    if (!request || this.running() || this.exporting()) return;
    this.error.set('');
    this.notice.set('');
    this.exporting.set(true);
    this.api.getBlob(`/m16/reports/${request.code}/export.csv?${request.query}`).pipe(finalize(() => this.exporting.set(false))).subscribe({
      next: (blob) => {
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = `${request.code.toLowerCase()}-${request.from}.csv`;
        link.click();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
        this.notice.set('CSV downloaded and export audit recorded.');
      },
      error: ({ status }) => this.error.set(status === 409
        ? 'The report changed. Run it again before exporting.'
        : 'CSV export failed. Check export permission and cost access.'),
    });
  }
  format(value: unknown): string { return value == null ? '' : String(value); }
}
