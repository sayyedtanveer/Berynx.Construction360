import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, inject, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { ApiClient } from '../../core/api/api-client.service';
import { IconComponent } from '../../shared/ui/icon.component';
import { ModalDialogDirective } from '../../shared/ui/modal-dialog.directive';

interface PayableRow {
  supplierInvoiceId: string;
  supplierInvoiceNumber: string;
  purchaseOrderId: string;
  purchaseOrderNumber: string;
  supplierName: string;
  invoiceDate: string;
  dueDate: string;
  outstanding: number;
  isOverdue: boolean;
  isMsme: boolean;
  msmeAlert: 'Amber' | 'Red' | 'Breach' | null;
}

interface PayablesPage {
  rows: PayableRow[];
  total: number;
  page: number;
  pageSize: number;
  asOf: string;
}

@Component({
  selector: 'app-supplier-payables',
  imports: [CurrencyPipe, DatePipe, FormsModule, IconComponent, ModalDialogDirective, RouterLink],
  template: `
    <dialog appModal class="payables-drawer" aria-labelledby="payables-heading" (cancel)="close.emit()" (dismiss)="close.emit()">
      <header class="payables-header">
        <div><h2 id="payables-heading">Supplier payables</h2><p>Open purchase bills and their recorded outstanding balances.</p></div>
        <button class="crystal-icon-button" type="button" aria-label="Close supplier payables" (click)="close.emit()">
          <app-icon name="close" />
        </button>
      </header>
      <form class="payables-filters" (ngSubmit)="applyFilters()">
        <label>Search bills <input name="search" [(ngModel)]="search" maxlength="120" placeholder="Supplier, bill or purchase order"></label>
        <label>Due date <select name="due" [(ngModel)]="due">
          <option value="">All open bills</option><option value="overdue">Overdue</option><option value="upcoming">Due today or later</option>
        </select></label>
        <label class="payables-check"><input name="msme" type="checkbox" [(ngModel)]="msmeOnly"> MSME suppliers</label>
        <button type="submit" class="crystal-button" [disabled]="loading()">Apply filters</button>
      </form>
      @if (loading()) { <p role="status">Loading supplier payables…</p> }
      @if (error()) {
        <p role="alert" class="error">{{ error() }}</p>
        <button type="button" class="crystal-secondary" (click)="load(lastRequestedPage)">Retry</button>
      }
      @if (!loading() && !error()) {
        @if (result(); as data) {
          <p role="status">{{ data.total }} open {{ data.total === 1 ? 'bill' : 'bills' }} as of {{ data.asOf | date:'mediumDate' }}</p>
          @if (data.rows.length) {
            <div class="crystal-table-region" role="region" tabindex="0" aria-label="Open supplier bills">
              <table role="table">
                <thead role="rowgroup"><tr role="row"><th scope="col">Supplier bill</th><th scope="col">Due date</th><th scope="col">Ageing</th><th scope="col" class="amount">Outstanding</th></tr></thead>
                <tbody role="rowgroup">
                  @for (row of data.rows; track row.supplierInvoiceId) {
                    <tr role="row">
                      <th scope="row">{{ row.supplierName }} <small>{{ row.supplierInvoiceNumber }} · {{ row.invoiceDate | date:'mediumDate' }}</small>
                        <a routerLink="/m07/procurement" [queryParams]="{ record: row.purchaseOrderId }" target="_blank" rel="noopener">
                          {{ row.purchaseOrderNumber }}<span class="sr-only"> (opens in a new tab)</span>
                        </a>
                      </th>
                      <td role="cell" class="due"><span class="mobile-label">Due </span>{{ row.dueDate | date:'mediumDate' }} @if (row.isOverdue) { <small class="error">Overdue</small> }</td>
                      <td role="cell" class="ageing">
                        @if (row.isMsme) {
                          <span [class.error]="row.msmeAlert === 'Red' || row.msmeAlert === 'Breach'">
                            MSME{{ row.msmeAlert ? ' · ' + row.msmeAlert : '' }}
                          </span>
                        } @else { <span>—</span> }
                      </td>
                      <td role="cell" class="amount"><span class="mobile-label">Outstanding</span>{{ row.outstanding | currency:'INR':'symbol':'1.2-2' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
            <nav class="payables-pages" aria-label="Supplier payables pages">
              <button class="crystal-secondary" type="button" [disabled]="data.page <= 1" (click)="load(data.page - 1)">Previous</button>
              <span>Page {{ data.page }}</span>
              <button class="crystal-secondary" type="button" [disabled]="data.page * data.pageSize >= data.total" (click)="load(data.page + 1)">Next</button>
            </nav>
          } @else { <p>No open supplier bills match these filters.</p> }
        }
      }
    </dialog>
  `,
  styles: `
    .payables-drawer{position:fixed;inset:0 0 0 auto;margin:0;width:min(52rem,100%);max-width:100%;height:100%;max-height:100%;padding:var(--space-6);border:1px solid var(--border-default);background:var(--surface-raised);color:var(--text-primary);box-shadow:var(--shadow-md)}
    .payables-header,.payables-pages{display:flex;align-items:flex-start;gap:var(--space-4);justify-content:space-between}.payables-header h2{margin:0}.payables-header p,small{color:var(--text-secondary)}
    .payables-filters{display:flex;flex-wrap:wrap;align-items:end;gap:var(--space-4);padding:var(--space-4) 0}.payables-filters label{display:grid;gap:var(--space-1);font-size:var(--font-size-sm)}.payables-filters label:first-child{flex:1 1 13rem}.payables-filters .payables-check{display:flex;align-items:center;min-height:44px}
    table{width:100%;border-collapse:collapse}th,td{padding:var(--space-3);text-align:left;border-bottom:1px solid var(--border-default);vertical-align:top}thead{background:var(--surface-hover)}small{display:block;margin-top:var(--space-1)}.amount{text-align:right;white-space:nowrap;font-variant-numeric:tabular-nums}.error{color:var(--danger)}.payables-pages{justify-content:center;align-items:center;padding:var(--space-4) 0}.mobile-label{display:none}
    @media(max-width:600px){
      thead{position:absolute;width:1px;height:1px;overflow:hidden;clip-path:inset(50%)}
      tbody{display:block}
      tbody tr{display:grid;height:auto;grid-template-columns:minmax(0,1fr) auto;gap:var(--space-2);padding:var(--space-3);border-bottom:1px solid var(--border-default)}
      tbody tr:last-child{border-bottom:0}
      tbody :is(th,td){padding:0;border:0;overflow-wrap:anywhere}
      .amount{grid-row:1;grid-column:2;font-weight:var(--font-weight-semibold)}
      .due{grid-row:2;grid-column:1}.ageing{grid-row:2;grid-column:2;text-align:right}
      .mobile-label{display:inline;color:var(--text-secondary)}.amount .mobile-label{display:block;font-size:var(--font-size-xs);font-weight:400}
    }
  `,
})
export class SupplierPayablesComponent implements OnInit {
  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);
  readonly close = output();
  protected readonly result = signal<PayablesPage | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal('');
  protected lastRequestedPage = 1;
  protected search = '';
  protected due = '';
  protected msmeOnly = false;
  private filters = new URLSearchParams();

  ngOnInit(): void {
    this.applyFilters();
  }

  protected applyFilters(): void {
    if (this.loading()) return;
    this.filters = new URLSearchParams();
    if (this.search.trim()) this.filters.set('search', this.search.trim());
    if (this.due) this.filters.set('due', this.due);
    if (this.msmeOnly) this.filters.set('msmeOnly', 'true');
    this.load(1);
  }

  protected load(page: number): void {
    if (this.loading()) return;
    const query = new URLSearchParams(this.filters);
    query.set('page', String(page));
    this.lastRequestedPage = page;
    this.error.set('');
    this.loading.set(true);
    this.api.get<PayablesPage>(`/m07/payables?${query}`).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.loading.set(false)),
    ).subscribe({
      next: (response) => this.result.set(response),
      error: () => this.error.set('Supplier payables could not be loaded. Check your purchasing and cost access.'),
    });
  }
}
