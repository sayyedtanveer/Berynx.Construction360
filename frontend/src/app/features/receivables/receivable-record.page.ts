import { CurrencyPipe, DatePipe } from '@angular/common';
import { HttpContext, HttpErrorResponse } from '@angular/common/http';
import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Observable, Subject, catchError, distinctUntilChanged, map, of, startWith, switchMap } from 'rxjs';
import { ApiClient } from '../../core/api/api-client.service';
import { HANDLE_READ_ERROR_LOCALLY } from '../../core/http/api-error.interceptor';

interface DocumentRecord {
  number: string;
  status: string;
  cancellationReason: string | null;
}

interface ReceiptRecord extends DocumentRecord {
  receiptDate: string;
  paymentMethod: string;
  chequeStatus: string | null;
  amount: number;
  allocatedAmount: number;
  advanceAmount: number;
  advanceRefundedAmount: number;
}

interface NoteRecord extends DocumentRecord {
  noteType: string;
  noteDate: string;
  reason: string;
  taxableAmount: number;
  cgstAmount: number;
  sgstAmount: number;
  igstAmount: number;
  roundOffAmount: number;
  totalAmount: number;
}

type RecordState =
  | { kind: 'loading' | 'unavailable' | 'error'; title: string }
  | { kind: 'receipt'; title: string; record: ReceiptRecord }
  | { kind: 'note'; title: string; record: NoteRecord };

@Component({
  imports: [CurrencyPipe, DatePipe, RouterLink],
  template: `
    @let view = state();
    <section class="crystal-surface record" aria-labelledby="receivable-record-title" [attr.aria-busy]="view.kind === 'loading'">
      <div class="record-heading">
        <h1 id="receivable-record-title" tabindex="-1">{{ view.title }}</h1>
        <a class="crystal-secondary" routerLink="/m11/receipts">Receivables register</a>
      </div>
      @if (view.kind === 'receipt' || view.kind === 'note') {
        <h2>{{ view.record.number || 'Unnumbered draft' }}
          <span class="chip" [attr.data-status]="view.record.status">{{ view.record.status }}</span>
        </h2>
        <dl>
          @if (view.kind === 'receipt') {
            <div><dt>Receipt date</dt><dd>{{ view.record.receiptDate | date:'mediumDate' }}</dd></div>
            <div><dt>Payment method</dt><dd>{{ view.record.paymentMethod }}</dd></div>
            @if (view.record.chequeStatus) {
              <div><dt>Cheque status</dt><dd>{{ view.record.chequeStatus }}</dd></div>
            }
            <div><dt>Receipt amount</dt><dd>{{ view.record.amount | currency:'INR' }}</dd></div>
            <div><dt>Allocated</dt><dd>{{ view.record.allocatedAmount | currency:'INR' }}</dd></div>
            <div><dt>Recorded advance</dt><dd>{{ view.record.advanceAmount | currency:'INR' }}</dd></div>
            @if (view.record.advanceRefundedAmount > 0) {
              <div><dt>Advance refunded</dt><dd>{{ view.record.advanceRefundedAmount | currency:'INR' }}</dd></div>
            }
          } @else {
            <div><dt>Note date</dt><dd>{{ view.record.noteDate | date:'mediumDate' }}</dd></div>
            <div><dt>Taxable amount</dt><dd>{{ view.record.taxableAmount | currency:'INR' }}</dd></div>
            @if (view.record.cgstAmount !== 0 || view.record.sgstAmount !== 0) {
              <div><dt>CGST</dt><dd>{{ view.record.cgstAmount | currency:'INR' }}</dd></div>
              <div><dt>SGST</dt><dd>{{ view.record.sgstAmount | currency:'INR' }}</dd></div>
            }
            @if (view.record.igstAmount !== 0) {
              <div><dt>IGST</dt><dd>{{ view.record.igstAmount | currency:'INR' }}</dd></div>
            }
            @if (view.record.roundOffAmount !== 0) {
              <div><dt>Rounding adjustment</dt><dd>{{ view.record.roundOffAmount | currency:'INR' }}</dd></div>
            }
            <div><dt>Note total</dt><dd>{{ view.record.totalAmount | currency:'INR' }}</dd></div>
            <div><dt>Reason</dt><dd>{{ view.record.reason }}</dd></div>
          }
          @if (view.record.cancellationReason) {
            <div><dt>Cancellation reason</dt><dd>{{ view.record.cancellationReason }}</dd></div>
          }
        </dl>
      } @else if (view.kind === 'unavailable') {
        <p role="alert">This record is unavailable.</p>
      } @else if (view.kind === 'error') {
        <p role="alert">The record could not be loaded.</p>
        <button class="crystal-secondary" type="button" (click)="retry.next()">Retry</button>
      } @else {
        <p role="status">Loading record…</p>
      }
    </section>
  `,
  styles: `
    .record{padding:var(--space-5);max-inline-size:50rem}
    .record-heading,h2{display:flex;align-items:center;gap:var(--space-3);flex-wrap:wrap}
    .record-heading{justify-content:space-between}
    h1{margin:0}
    dl{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,12rem),1fr));gap:var(--space-4)}
    dt{color:var(--text-secondary);font-size:var(--font-size-sm)}
    dd{margin:0;overflow-wrap:anywhere}
  `,
})
export class ReceivableRecordPage {
  private readonly api = inject(ApiClient);
  private readonly route = inject(ActivatedRoute);
  protected readonly retry = new Subject<void>();
  protected readonly state = toSignal(this.route.paramMap.pipe(
    map(params => ({ receiptId: params.get('receiptId'), noteId: params.get('noteId') })),
    distinctUntilChanged((previous, current) => previous.receiptId === current.receiptId && previous.noteId === current.noteId),
    switchMap(({ receiptId, noteId }): Observable<RecordState> => {
      const title = receiptId ? 'Customer receipt' : 'Credit or debit note';
      if (!receiptId && !noteId) return of({ kind: 'unavailable', title } as const);

      return this.retry.pipe(
        startWith(undefined),
        switchMap(() => {
          const context = new HttpContext().set(HANDLE_READ_ERROR_LOCALLY, true);
          const request: Observable<RecordState> = receiptId
            ? this.api.get<ReceiptRecord>(`/m11/receipts/${encodeURIComponent(receiptId)}`, context)
                .pipe(map(record => ({ kind: 'receipt', title, record } as const)))
            : this.api.get<NoteRecord>(`/m11/notes/${encodeURIComponent(noteId!)}`, context)
                .pipe(map(record => ({ kind: 'note', title: record.noteType === 'CreditNote' ? 'Credit note'
                  : record.noteType === 'DebitNote' ? 'Debit note' : title, record } as const)));
          return request.pipe(
            startWith({ kind: 'loading', title } as const),
            catchError((error: HttpErrorResponse) => of({
              kind: [401, 403, 404].includes(error.status) ? 'unavailable' : 'error', title,
            } as const)),
          );
        }),
      );
    }),
  ), { initialValue: { kind: 'loading', title: 'Receivables record' } as RecordState });
}
