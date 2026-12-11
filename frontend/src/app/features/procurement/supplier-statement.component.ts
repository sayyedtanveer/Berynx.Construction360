import { CurrencyPipe, DatePipe, DOCUMENT } from '@angular/common';
import { HttpContext } from '@angular/common/http';
import { Component, DestroyRef, OnInit, inject, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs';
import { ApiClient } from '../../core/api/api-client.service';
import { HANDLE_READ_ERROR_LOCALLY } from '../../core/http/api-error.interceptor';
import { IconComponent } from '../../shared/ui/icon.component';
import { ModalDialogDirective } from '../../shared/ui/modal-dialog.directive';

interface StatementOption { id: string; name: string }
interface StatementOptions { branches: StatementOption[]; suppliers: StatementOption[] }
interface StatementEntry {
  lineId: string;
  date: string;
  number: string;
  kind: string;
  reference: string;
  debit: number;
  credit: number;
}
interface SupplierStatement {
  branch: string;
  supplier: string;
  from: string;
  to: string;
  opening: number;
  credit: number;
  debit: number;
  closing: number;
  ageing: { asOf: string; current: number; pastDue30: number; pastDue60: number; pastDue90: number; pastDueOver90: number; total: number };
  total: number;
  page: number;
  pageSize: number;
  entries: StatementEntry[];
}

@Component({
  selector: 'app-supplier-statement',
  imports: [CurrencyPipe, DatePipe, FormsModule, IconComponent, ModalDialogDirective],
  templateUrl: './supplier-statement.component.html',
  styles: `
    .statement-drawer{position:fixed;inset:0 0 0 auto;margin:0;width:min(58rem,100%);max-width:100%;height:100%;max-height:100%;padding:var(--space-5);border:1px solid var(--border-default);background:var(--surface-raised);color:var(--text-primary);box-shadow:var(--shadow-md)}
    header,nav,.statement-export{display:flex;align-items:center;justify-content:space-between;gap:var(--space-3);flex-wrap:wrap}
    header{align-items:flex-start;flex-wrap:nowrap} header > div{min-width:0} header button{flex:0 0 auto}
    h2,h3{margin:0} header p,.statement-hint{color:var(--text-secondary)}
    .statement-form,.statement-summary{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,10rem),1fr));gap:var(--space-3)}
    .statement-form{margin:var(--space-4) 0;align-items:end}
    .statement-form label{display:grid;gap:var(--space-1);min-width:0;font-size:var(--font-size-sm)}
    .statement-form :is(input,select){min-width:0;width:100%}
    .statement-summary div{padding:var(--space-3);border:1px solid var(--border-default);border-radius:var(--radius-md);background:var(--surface-hover)}
    .statement-summary dt{font-size:var(--font-size-sm);color:var(--text-secondary)}
    .statement-summary dd{margin:var(--space-1) 0 0;font-variant-numeric:tabular-nums;overflow-wrap:anywhere}
    .statement-section{margin-top:var(--space-5)}
    .amount{text-align:right;white-space:nowrap;font-variant-numeric:tabular-nums}
    table{width:100%;border-collapse:collapse}
    th,td{padding:var(--space-2) var(--space-3);border-bottom:1px solid var(--border-default);text-align:left;vertical-align:top}
    th small{display:block;color:var(--text-secondary);font-weight:normal;margin-top:var(--space-1)}
    nav{margin-top:var(--space-3);justify-content:center}
    .error{color:var(--danger)}
    .mobile-label{display:none}
    @media(max-width:600px){
      thead{position:absolute;width:1px;height:1px;overflow:hidden;clip-path:inset(50%)}
      tbody{display:block}
      tbody tr{display:grid;height:auto;grid-template-columns:repeat(2,minmax(0,1fr));gap:var(--space-2) var(--space-3);padding:var(--space-3);border-bottom:1px solid var(--border-default)}
      tbody tr:last-child{border-bottom:0}
      tbody :is(th,td){padding:0;border:0;overflow-wrap:anywhere}
      tbody th{grid-column:1/-1}
      .amount{text-align:left;white-space:normal}
      .mobile-label{display:block;color:var(--text-secondary);font-size:var(--font-size-xs)}
    }
  `,
})
export class SupplierStatementComponent implements OnInit {
  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly document = inject(DOCUMENT);
  readonly close = output();
  protected readonly options = signal<StatementOptions>({ branches: [], suppliers: [] });
  protected readonly result = signal<SupplierStatement | null>(null);
  protected readonly loadingOptions = signal(false);
  protected readonly loading = signal(false);
  protected readonly exporting = signal(false);
  protected readonly optionError = signal('');
  protected readonly error = signal('');
  protected readonly notice = signal('');
  protected branchId = '';
  protected supplierId = '';
  protected readonly today = new Intl.DateTimeFormat('en-CA', {
    timeZone: 'Asia/Kolkata', year: 'numeric', month: '2-digit', day: '2-digit',
  }).format(new Date());
  protected from = this.today.slice(0, 8) + '01';
  protected to = this.today;
  private query = '';

  ngOnInit(): void {
    this.loadOptions();
  }

  protected loadOptions(): void {
    this.invalidate();
    this.supplierId = '';
    this.loadingOptions.set(true);
    this.optionError.set('');
    this.options.update(options => ({ ...options, suppliers: [] }));
    const filter = this.branchId ? '?' + new URLSearchParams({ branchId: this.branchId }) : '';
    this.api.get<StatementOptions>('/m07/supplier-statements/options' + filter,
      new HttpContext().set(HANDLE_READ_ERROR_LOCALLY, true)).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.loadingOptions.set(false)),
    ).subscribe({
      next: options => this.options.set(options),
      error: () => this.optionError.set('The statement choices could not be loaded. Try again.'),
    });
  }

  protected invalidate(): void {
    this.result.set(null);
    this.error.set('');
    this.notice.set('');
    this.query = '';
  }

  protected generate(): void {
    if (!this.branchId || !this.supplierId || !this.from || !this.to || this.from > this.to || this.to > this.today) {
      this.error.set('Choose a branch, supplier and valid date range through today.');
      return;
    }
    this.query = new URLSearchParams({
      branchId: this.branchId, supplierId: this.supplierId, from: this.from, to: this.to,
    }).toString();
    this.load(1);
  }

  protected load(page: number): void {
    if (!this.query || this.loading()) return;
    this.loading.set(true);
    this.error.set('');
    this.notice.set('');
    this.api.get<SupplierStatement>(`/m07/supplier-statements?${this.query}&page=${page}`,
      new HttpContext().set(HANDLE_READ_ERROR_LOCALLY, true)).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.loading.set(false)),
    ).subscribe({
      next: statement => this.result.set(statement),
      error: ({ status }) => this.reportError(status, 'The supplier statement could not be loaded. Try again.'),
    });
  }

  protected export(): void {
    if (!this.result() || this.loading() || this.exporting()) return;
    this.exporting.set(true);
    this.error.set('');
    this.notice.set('');
    this.api.getBlob(`/m07/supplier-statements/export.csv?${this.query}`,
      new HttpContext().set(HANDLE_READ_ERROR_LOCALLY, true)).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.exporting.set(false)),
    ).subscribe({
      next: blob => {
        const url = URL.createObjectURL(blob);
        const link = this.document.createElement('a');
        link.href = url;
        link.download = `supplier-statement-${this.from}-${this.to}.csv`;
        link.click();
        this.document.defaultView?.setTimeout(() => URL.revokeObjectURL(url), 1000);
        this.notice.set('Supplier statement downloaded.');
      },
      error: ({ status }) => this.reportError(status, status === 409
        ? 'The statement exceeds 10,000 movements. Choose a shorter period to export.'
        : 'The statement could not be downloaded. Try again.'),
    });
  }

  private reportError(status: number, fallback: string): void {
    if (status === 401 || status === 403 || status === 404) {
      this.invalidate();
      this.error.set('This statement is unavailable for the selected supplier and branch. Check your access.');
      return;
    }
    this.error.set(fallback);
  }
}
