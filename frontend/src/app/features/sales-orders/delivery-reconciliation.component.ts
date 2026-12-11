import { CommonModule, DOCUMENT } from '@angular/common';
import { Component, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiClient } from '../../core/api/api-client.service';

export interface DeliveryReconciliationResult {
  lines: ({
    lineId: string;
    product: string;
    unit: string;
  } & Record<QuantityField, number | null>)[];
  trips: {
    tripId: string;
    pourId: string;
    number: string;
    status: string;
    unit: string;
    loaded: number | null;
    dispatchedAt: string | null;
    arrivedAt: string | null;
    completedAt: string | null;
    reportedDelivered: number | null;
    returned: number | null;
    verifiedAccepted: number | null;
    evidenceState: string | null;
    verifiedAt: string | null;
    exceptionType: string | null;
    exceptionRecordedBy: string | null;
    exceptionRecordedAt: string | null;
    exceptionReason: string | null;
    evidence: { documentId: string; purpose: string }[];
  }[];
  hasMoreTrips: boolean;
}

const quantityColumns = [
  ['ordered', 'Ordered'], ['planned', 'Planned'], ['loaded', 'Loaded'], ['dispatched', 'Dispatched'],
  ['arrived', 'Arrived'], ['reportedDelivered', 'Reported delivered'], ['verifiedAccepted', 'Verified accepted'],
  ['returned', 'Returned'], ['challaned', 'Challaned'], ['invoiced', 'Invoiced'],
  ['notDispatched', 'Not dispatched'], ['dispatchedNotAccepted', 'Dispatched without verified acceptance'],
  ['aboveOrdered', 'Dispatched above order'],
] as const;
type QuantityField = typeof quantityColumns[number][0];

@Component({
  selector: 'app-delivery-reconciliation',
  imports: [CommonModule, RouterLink],
  template: `
    <section aria-labelledby="delivery-reconciliation-heading">
      <h3 id="delivery-reconciliation-heading">Delivery reconciliation</h3>
      <p>Dispatched and arrived quantities use the recorded load. Reported delivery and verified acceptance are shown separately.</p>
      <div class="crystal-table-region" role="region" aria-label="Delivery reconciliation quantities" tabindex="0">
        <table>
          <thead><tr><th scope="col">Product</th><th scope="col">Unit</th>
            @for (column of columns; track column[0]) { <th scope="col" class="numeric">{{ column[1] }}</th> }
          </tr></thead>
          <tbody>
            @for (line of result().lines; track line.lineId) {
              <tr><th scope="row">{{ line.product }}</th><td>{{ line.unit }}</td>
                @for (column of columns; track column[0]) {
                  <td class="numeric">{{ (line[column[0]] | number:'1.0-3') ?? 'Unavailable' }}</td>
                }
              </tr>
            }
          </tbody>
        </table>
      </div>

      <h4>Trip evidence and exceptions</h4>
      @if (downloadError()) { <p class="notice notice-error" role="alert">{{ downloadError() }}</p> }
      @for (trip of result().trips; track trip.tripId) {
        <details>
          <summary>{{ trip.number }} · {{ trip.status }}
            @if (trip.evidenceState) { <span class="chip" [attr.data-status]="trip.evidenceState">{{ trip.evidenceState }}</span> }
          </summary>
          <dl>
            <div><dt>Loaded</dt><dd>{{ amount(trip.loaded, trip.unit) }}</dd></div>
            <div><dt>Dispatched at</dt><dd>{{ (trip.dispatchedAt | date:'medium') ?? 'Pending' }}</dd></div>
            <div><dt>Arrived at</dt><dd>{{ (trip.arrivedAt | date:'medium') ?? 'Pending' }}</dd></div>
            <div><dt>Reported delivery</dt><dd>{{ amount(trip.reportedDelivered, trip.unit) }}</dd></div>
            <div><dt>Returned</dt><dd>{{ amount(trip.returned, trip.unit) }}</dd></div>
            <div><dt>Verified acceptance</dt><dd>{{ amount(trip.verifiedAccepted, trip.unit) }}</dd></div>
            @if (trip.verifiedAt) { <div><dt>Verified at</dt><dd>{{ trip.verifiedAt | date:'medium' }}</dd></div> }
            @if (trip.completedAt) { <div><dt>Completed at</dt><dd>{{ trip.completedAt | date:'medium' }}</dd></div> }
          </dl>
          @if (trip.exceptionType) {
            <p class="notice notice-warning">{{ trip.exceptionType }} · {{ trip.exceptionReason || 'No reason recorded' }}
              @if (trip.exceptionRecordedAt) {
                <span>Recorded {{ trip.exceptionRecordedAt | date:'medium' }}</span>
              }
            </p>
          }
          <div class="actions">
            <a class="crystal-secondary" routerLink="/m08/dispatch" [queryParams]="{ record: trip.pourId }"
              target="_blank" rel="noopener">Open dispatch timeline<span class="sr-only"> (opens in a new tab)</span></a>
            @for (asset of trip.evidence; track asset.documentId) {
              <button type="button" class="crystal-secondary" [disabled]="downloading()" (click)="download(trip.tripId, asset)">
                Download {{ asset.purpose }}
              </button>
            }
          </div>
        </details>
      } @empty {
        <p>No trips in your dispatch scope.</p>
      }
      @if (result().hasMoreTrips) { <p>Showing the latest 50 visible trips. Open dispatch for earlier trips.</p> }
    </section>
  `,
  styles: `
    section { display: grid; grid-template-columns: minmax(0, 1fr); gap: var(--space-3); }
    section > p, dt { color: var(--text-secondary); }
    table { min-inline-size: 88rem; }
    th { white-space: nowrap; }
    details { border: 1px solid var(--border-default); border-radius: var(--radius-md); background: var(--surface-raised); }
    summary { cursor: pointer; font-weight: var(--font-weight-semibold); padding: var(--space-3); }
    summary .chip { margin-inline-start: var(--space-2); }
    dl { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 11rem), 1fr)); gap: var(--space-3); padding: var(--space-3); }
    dd { font-variant-numeric: tabular-nums; }
    details .notice { margin-inline: var(--space-3); }
    .actions { display: flex; flex-wrap: wrap; gap: var(--space-2); padding: var(--space-3); }
  `,
})
export class DeliveryReconciliationComponent {
  readonly result = input.required<DeliveryReconciliationResult>();
  protected readonly columns = quantityColumns;
  protected readonly downloading = signal(false);
  protected readonly downloadError = signal('');
  private readonly api = inject(ApiClient);
  private readonly document = inject(DOCUMENT);
  private readonly quantity = new Intl.NumberFormat('en-IN', { maximumFractionDigits: 3 });

  protected amount(value: number | null, unit: string): string {
    return value === null ? 'Unavailable' : this.quantity.format(value) + ' ' + unit;
  }

  protected download(tripId: string, asset: { documentId: string; purpose: string }): void {
    this.downloading.set(true);
    this.downloadError.set('');
    this.api.getBlob(`/m08/trips/${tripId}/evidence/${asset.documentId}/download`).subscribe({
      next: file => {
        const url = URL.createObjectURL(file);
        const link = this.document.createElement('a');
        link.href = url;
        link.download = asset.purpose;
        link.click();
        this.document.defaultView?.setTimeout(() => URL.revokeObjectURL(url), 1000);
        this.downloading.set(false);
      },
      error: () => {
        this.downloadError.set('The evidence file is unavailable or access has changed.');
        this.downloading.set(false);
      },
    });
  }
}
