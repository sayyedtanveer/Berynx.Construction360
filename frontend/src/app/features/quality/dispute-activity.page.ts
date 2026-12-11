import { DatePipe } from '@angular/common';
import { HttpContext, HttpErrorResponse } from '@angular/common/http';
import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { Subject, catchError, distinctUntilChanged, map, of, startWith, switchMap } from 'rxjs';
import { ApiClient } from '../../core/api/api-client.service';
import { HANDLE_READ_ERROR_LOCALLY } from '../../core/http/api-error.interceptor';

interface DisputeEvent {
  eventId: string;
  eventType: string;
  occurredAt: string;
}

type ActivityState =
  | { kind: 'loading' | 'unavailable' | 'error' }
  | { kind: 'loaded'; disputeId: string; events: DisputeEvent[] };

@Component({
  selector: 'app-dispute-activity',
  imports: [DatePipe],
  template: `
    <section class="workspace workroom" aria-labelledby="dispute-activity-heading">
      <h1 id="dispute-activity-heading">Dispute activity</h1>
      @let activity = state();
      <section class="activity-panel" aria-label="Dispute activity timeline"
        [attr.aria-busy]="activity.kind === 'loading'">
        @switch (activity.kind) {
          @case ('loading') { <p role="status">Loading dispute activity…</p> }
          @case ('unavailable') { <p role="alert">This dispute is unavailable.</p> }
          @case ('error') {
            <p role="alert">Dispute activity could not be loaded.</p>
            <button class="crystal-secondary" type="button" (click)="retry.next()">Retry</button>
          }
          @case ('loaded') {
            <p class="reference">Dispute ID {{ activity.disputeId }}</p>
            @if (activity.events.length) {
              <ol>
                @for (event of activity.events; track event.eventId) {
                  <li>
                    <strong>{{ eventNames[event.eventType] ?? 'Dispute activity recorded' }}</strong>
                    <time [attr.datetime]="event.occurredAt">{{ event.occurredAt | date:'medium' }}</time>
                  </li>
                }
              </ol>
            } @else { <p role="status">No activity has been recorded for this dispute.</p> }
          }
        }
      </section>
    </section>
  `,
  styles: `
    .activity-panel {
      padding: var(--space-5);
      background: var(--surface-raised);
      border: 1px solid var(--border-default);
      border-radius: var(--radius-lg);
    }
    .reference { color: var(--text-secondary); overflow-wrap: anywhere; }
    ol { list-style: none; margin: 0; padding: 0; }
    li { display: grid; gap: var(--space-1); padding: var(--space-3) 0; }
    li + li { border-top: 1px solid var(--border-default); }
    time { color: var(--text-secondary); font-size: var(--font-size-sm); }
  `,
})
export class DisputeActivityPage {
  private readonly api = inject(ApiClient);
  private readonly route = inject(ActivatedRoute);
  protected readonly retry = new Subject<void>();
  protected readonly eventNames: Record<string, string> = {
    DisputeOpened: 'Dispute opened',
    DisputeStatusChanged: 'Dispute status changed',
    EvidenceLinked: 'Evidence linked',
    FailedQualityTestDisputeOpened: 'Dispute opened after a failed quality test',
    DisputeResolvedWithCredit: 'Dispute resolved with a credit note',
    DisputeResolvedWithReplacement: 'Dispute resolved with a replacement delivery',
  };

  protected readonly state = toSignal(this.route.paramMap.pipe(
    map(params => params.get('disputeId')),
    distinctUntilChanged(),
    switchMap(disputeId => disputeId ? this.retry.pipe(
      startWith(undefined),
      switchMap(() => this.api.get<DisputeEvent[]>(`m19/disputes/${encodeURIComponent(disputeId)}/history`,
        new HttpContext().set(HANDLE_READ_ERROR_LOCALLY, true)).pipe(
        map((events): ActivityState => ({ kind: 'loaded', disputeId, events })),
        startWith({ kind: 'loading' } as const),
        catchError((error: HttpErrorResponse) => of({
          kind: [401, 403, 404].includes(error.status) ? 'unavailable' : 'error',
        } as const)),
      )),
    ) : of({ kind: 'unavailable' } as const)),
  ), { initialValue: { kind: 'loading' } });
}
