import { DatePipe } from '@angular/common';
import { HttpContext } from '@angular/common/http';
import { Component, DestroyRef, inject, input, OnChanges, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { catchError, finalize, map, of, Subject, switchMap, takeUntil } from 'rxjs';
import { ApiClient } from '../../core/api/api-client.service';
import { HANDLE_READ_ERROR_LOCALLY } from '../../core/http/api-error.interceptor';

interface DocumentRegisterRow {
  invoiceId: string;
  number: string;
  invoiceDate: string;
  customerName: string;
  invoiceStatus: string;
  recordedEInvoiceStatus: string;
  irnStatus: string;
  irn: string | null;
  ackNumber: string | null;
  ackAt: string | null;
  irnCancelledAt: string | null;
  ewayStatus: string;
  ewayBillNumber: string | null;
  ewayBillValidUntil: string | null;
}

interface DocumentRegisterPage {
  rows: DocumentRegisterRow[];
  total: number;
  page: number;
  pageSize: number;
  asOf: string;
  canExport: boolean;
}

@Component({
  selector: 'app-gst-document-register',
  imports: [DatePipe, FormsModule, RouterLink],
  templateUrl: './gst-document-register.component.html',
  styles: [`
    :host { display: block; }
    .register { padding: var(--space-4); }
    .register :is(header, form, nav) {
      display: flex;
      align-items: end;
      justify-content: space-between;
      gap: var(--space-3);
      flex-wrap: wrap;
    }
    form, p { margin-block: var(--space-3); }
    label { display: grid; gap: var(--space-1); }
    .register table { min-inline-size: 42rem; }
    :is(th, td) { vertical-align: top; overflow-wrap: anywhere; }
    small { display: block; margin-top: var(--space-1); }
    .error { color: var(--danger); }
    nav { justify-content: center; margin-block-start: var(--space-3); }
    @media (max-width: 600px) {
      .register table { min-inline-size: 0; }
      thead { position: absolute; width: 1px; height: 1px; clip-path: inset(50%); overflow: hidden; }
      tbody, tbody tr { display: block; }
      tbody tr { height: auto; border-bottom: 1px solid var(--border-default); padding: var(--space-3); }
      tbody :is(th, td) { display: block; padding: var(--space-1) 0; border: 0; }
      tbody tr:last-child { border-bottom: 0; }
    }
  `],
})
export class GstDocumentRegisterComponent implements OnChanges {
  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly requests = new Subject<{ params: string; page: number }>();
  private readonly periodChanged = new Subject<void>();
  private readonly localErrors = new HttpContext().set(HANDLE_READ_ERROR_LOCALLY, true);
  private appliedParams = '';
  private requestedPage = 1;
  readonly periodStart = input.required<string>();
  protected readonly data = signal<DocumentRegisterPage | null>(null);
  protected readonly error = signal('');
  protected readonly notice = signal('');
  protected readonly loading = signal(false);
  protected readonly exporting = signal(false);
  protected irnStatus = '';
  protected ewayStatus = '';
  protected readonly irnStates: Record<string, string> = {
    recorded: 'IRN recorded',
    'required-missing': 'Required IRN missing',
    cancelled: 'IRN cancellation recorded',
    'not-recorded': 'IRN not recorded',
  };
  protected readonly ewayStates: Record<string, string> = {
    'not-recorded': 'E-way bill not recorded',
    'validity-not-recorded': 'Validity date not recorded',
    'validity-current': 'Recorded validity current',
    'validity-ended': 'Recorded validity ended',
  };

  constructor() {
    this.requests.pipe(
      switchMap(({ params, page }) => this.api.get<DocumentRegisterPage>(
        '/m13/document-register?' + params + '&page=' + page, this.localErrors,
      ).pipe(map(data => ({ data, error: '' })), catchError(() => of({
        data: null, error: 'The document register could not load. Check your GST access and retry.',
      })))),
      takeUntilDestroyed(),
    ).subscribe(({ data, error }) => {
      this.data.set(data);
      this.error.set(error);
      this.loading.set(false);
    });
  }

  ngOnChanges(): void {
    this.periodChanged.next();
    this.applyFilters();
  }

  protected applyFilters(): void {
    const filters = new URLSearchParams({ periodStart: this.periodStart() });
    if (this.irnStatus) filters.set('irnStatus', this.irnStatus);
    if (this.ewayStatus) filters.set('ewayStatus', this.ewayStatus);
    this.appliedParams = filters.toString();
    this.load(1);
  }

  protected retry(): void {
    this.load(this.requestedPage);
  }

  protected load(page: number): void {
    this.requestedPage = page;
    this.loading.set(true);
    this.data.set(null);
    this.error.set('');
    this.notice.set('');
    this.requests.next({ params: this.appliedParams, page });
  }

  protected export(): void {
    if (!this.data()?.canExport || this.exporting()) return;
    this.exporting.set(true);
    this.error.set('');
    this.notice.set('');
    const month = this.periodStart().slice(0, 7);
    this.api.getBlob('/m13/document-register/export.csv?' + this.appliedParams, this.localErrors).pipe(
      takeUntil(this.periodChanged), takeUntilDestroyed(this.destroyRef), finalize(() => this.exporting.set(false)),
    ).subscribe({
      next: blob => {
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = 'gst-document-register-' + month + '.csv';
        link.click();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
        this.notice.set('GST document register CSV downloaded.');
      },
      error: ({ status }) => {
        if (status === 401 || status === 403) this.data.set(null);
        this.error.set(status === 409
          ? 'The register exceeds 10,000 rows. Choose a status filter before exporting.'
          : 'The register could not be downloaded. Check your GST export access.');
      },
    });
  }
}
