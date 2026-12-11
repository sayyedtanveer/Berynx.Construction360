import { DatePipe } from '@angular/common';
import { HttpContext } from '@angular/common/http';
import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { catchError, map, of, startWith, switchMap } from 'rxjs';
import { ApiClient } from '../../core/api/api-client.service';
import { HANDLE_READ_ERROR_LOCALLY } from '../../core/http/api-error.interceptor';

interface ApprovalRequest {
  sourceType: string;
  status: string;
  currentLevel: number;
  createdAt: string;
  dueAt: string;
}
type ApprovalState = { kind: 'loading' | 'unavailable' } | { kind: 'loaded'; request: ApprovalRequest };

@Component({
  imports: [DatePipe],
  template: `
    <section class="crystal-surface request-card" aria-labelledby="approval-record-heading">
      <h1 id="approval-record-heading">Approval request</h1>
      @let result = state();
      @if (result.kind === 'loaded') {
        <h2>{{ sourceNames[result.request.sourceType] ?? 'Source document' }}
          <span class="status-chip">{{ result.request.status }}</span></h2>
        <dl>
          <div><dt>Requested</dt><dd>{{ result.request.createdAt | date:'medium' }}</dd></div>
          @if (result.request.status === 'Pending') {
            <div><dt>Approval level</dt><dd>{{ result.request.currentLevel }}</dd></div>
            <div><dt>Due</dt><dd>{{ result.request.dueAt | date:'medium' }}</dd></div>
          }
        </dl>
      } @else if (result.kind === 'loading') {
        <p role="status">Loading approval request…</p>
      } @else {
        <p role="alert">This approval request is unavailable. Check your access or reopen it from Order 360.</p>
      }
    </section>
  `,
  styles: `
    .request-card{padding:var(--space-5);max-inline-size:50rem}
    h1{margin-block-start:0}h2{display:flex;align-items:center;gap:var(--space-3);flex-wrap:wrap}
    dl{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,12rem),1fr));gap:var(--space-4)}
    dt{color:var(--text-secondary)}dd{margin:0}
  `,
})
export class ApprovalRecordPage {
  private readonly api = inject(ApiClient);
  protected readonly sourceNames: Record<string, string> = {
    Quotation: 'Quotation',
    SalesOrder: 'Sales order',
    SalesOrderAmendment: 'Sales order amendment',
    DeliverySchedule: 'Delivery schedule',
  };
  protected readonly state = toSignal(inject(ActivatedRoute).paramMap.pipe(
    switchMap(params => this.api.get<ApprovalRequest>(`/m02/approvals/${encodeURIComponent(params.get('approvalId') ?? '')}/request`,
      new HttpContext().set(HANDLE_READ_ERROR_LOCALLY, true)).pipe(
      map((request): ApprovalState => ({ kind: 'loaded', request })),
      startWith({ kind: 'loading' } as const),
      catchError(() => of({ kind: 'unavailable' } as const)),
    )),
  ), { initialValue: { kind: 'loading' } });
}
