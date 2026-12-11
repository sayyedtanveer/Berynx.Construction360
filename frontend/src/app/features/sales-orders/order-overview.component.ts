import { CommonModule } from '@angular/common';
import { Component, input } from '@angular/core';
import { DeliveryReconciliationComponent, DeliveryReconciliationResult } from './delivery-reconciliation.component';
import { RouterLink } from '@angular/router';

export interface OrderSource {
  id: string;
  label: string;
  status: string;
  at: string;
  parentId: string | null;
}

export interface OrderOverviewResult {
  sections: {
    kind: string;
    state: 'available' | 'notStarted' | 'restricted' | 'emptyInScope';
    hasMore: boolean;
    records: OrderSource[];
  }[];
  quantities: {
    lineId: string;
    product: string;
    unit: string;
    ordered: number;
    accepted: number | null;
    eligibleToInvoice: number | null;
    postedInvoiceQuantity: number | null;
  }[];
  estimatedMarginPercent: number | null;
  delivery: DeliveryReconciliationResult | null;
  costs?: {
    confirmedSalesNetOfGst: number | null;
    estimatedMaterialCost: number | null;
    committedMaterialCost: number | null;
    committedPurchaseChargesExcludingGst?: number | null;
    postedMaterialCost: number | null;
    postedSalesLineRevenue: number | null;
    postedAttributedTripExpense: number | null;
    excludedExpenseMatches: number | null;
    purchaseVarianceAlertPercent: number | null;
    contributionState: string;
    hasMoreSources: boolean;
    sources: {
      id: string; kind: string; parentId: string | null; number: string; at: string;
      quantity: number; unit: string; amount: number; expectedPriceVariance: number | null; purchaseVarianceAlert: boolean;
      committedPriceVariance?: number | null;
    }[];
  } | null;
}

@Component({
  selector: 'app-order-overview',
  imports: [CommonModule, RouterLink, DeliveryReconciliationComponent],
  template: `
    @if (result(); as view) {
      <section aria-labelledby="overview-quantities">
        <h3 id="overview-quantities">Fulfilment by order line</h3>
        <div class="crystal-table-region" role="region" aria-label="Fulfilment quantities" tabindex="0">
          <table>
            <thead><tr><th scope="col">Product</th><th scope="col">Unit</th><th scope="col" class="numeric">Ordered</th>
              <th scope="col" class="numeric">Verified accepted</th><th scope="col" class="numeric">Eligible to invoice</th>
              <th scope="col" class="numeric">Posted invoice quantity</th></tr></thead>
            <tbody>
              @for (line of view.quantities; track line.lineId) {
                <tr><th scope="row">{{ line.product }}</th><td>{{ line.unit }}</td>
                  <td class="numeric">{{ line.ordered | number:'1.0-3' }}</td>
                  <td class="numeric">{{ (line.accepted | number:'1.0-3') ?? 'Unavailable' }}</td>
                  <td class="numeric">{{ (line.eligibleToInvoice | number:'1.0-3') ?? 'Unavailable' }}</td>
                  <td class="numeric">{{ (line.postedInvoiceQuantity | number:'1.0-3') ?? 'Unavailable' }}</td></tr>
              } @empty { <tr><td colspan="6">No order lines.</td></tr> }
            </tbody>
          </table>
        </div>
        @if (view.estimatedMarginPercent !== null) {
          <p class="estimate">Stored margin estimate {{ view.estimatedMarginPercent | number:'1.0-2' }}%</p>
        }
      </section>
      @if (view.costs; as costs) {
        <section aria-label="Profit leakage control">
          <h3>Profit leakage control</h3>
          <dl>
            <dt>Confirmed sales excluding GST</dt><dd>{{ (costs.confirmedSalesNetOfGst | currency:'INR') ?? 'Unknown' }}</dd>
            <dt>Estimated material cost at confirmation</dt><dd>{{ (costs.estimatedMaterialCost | currency:'INR') ?? 'Unknown' }}</dd>
            <dt>Committed material cost</dt><dd>{{ (costs.committedMaterialCost | currency:'INR') ?? 'Unknown' }}</dd>
            <dt>Committed PO charges (excl. GST)</dt><dd>{{ (costs.committedPurchaseChargesExcludingGst | currency:'INR') ?? 'Unknown' }}</dd>
            <dt>Posted supplier material cost</dt><dd>{{ (costs.postedMaterialCost | currency:'INR') ?? 'Unknown' }}</dd>
            <dt>Posted sales line revenue excluding GST</dt><dd>{{ (costs.postedSalesLineRevenue | currency:'INR') ?? 'Unknown' }}</dd>
            <dt>Posted attributable trip expenses excluding GST</dt><dd>{{ (costs.postedAttributedTripExpense | currency:'INR') ?? 'Unknown' }}</dd>
            <dt>Realized contribution</dt><dd>{{ costs.contributionState }}</dd>
          </dl>
          @if (costs.excludedExpenseMatches) {
            <p>{{ costs.excludedExpenseMatches }} trip expense records need a supplier-document match before inclusion.</p>
          }
          @if (costs.purchaseVarianceAlertPercent !== null) {
            <p>Purchase price alert threshold {{ costs.purchaseVarianceAlertPercent | number }}%.</p>
          }
          @if (costs.sources.length) {
            <div class="crystal-table-region" role="region" aria-label="Material cost sources" tabindex="0">
              <table>
                <thead><tr><th>Source</th><th>Recorded</th><th>Quantity</th><th>Amount excluding GST</th><th>Price variance from estimate</th></tr></thead>
                <tbody>
                  @for (source of costs.sources; track source.kind + source.id) {
                    <tr><td>
                      @if (source.parentId) {
                        <a routerLink="/m07/procurement" [queryParams]="{ record: source.parentId }" target="_blank"
                          rel="noopener">{{ source.number }}</a>
                      } @else { {{ source.number }} }
                    </td><td>{{ source.at | date:'medium' }}</td>
                      <td>{{ source.quantity | number }} {{ source.unit }}</td><td>{{ source.amount | currency:'INR' }}</td>
                      <td>{{ (source.expectedPriceVariance | currency:'INR') ?? 'Unknown' }}
                        @if (source.committedPriceVariance != null) {
                          <small>Versus PO {{ source.committedPriceVariance | currency:'INR' }}</small>
                        }
                        @if (source.purchaseVarianceAlert) { <strong> · Above threshold</strong> }</td></tr>
                  }
                </tbody>
              </table>
            </div>
            @if (costs.hasMoreSources) { <p>Showing the latest {{ costs.sources.length }} source lines.</p> }
          }
        </section>
      }
      @if (view.delivery; as reconciliation) {
        <app-delivery-reconciliation [result]="reconciliation" />
      }
      <section class="sources" aria-labelledby="overview-documents">
        <h3 id="overview-documents">Source records</h3>
        @for (group of view.sections; track group.kind) {
          <details>
            <summary>
              <span>{{ labels[group.kind] }}</span>
              <small>{{ group.state === 'available' ? group.records.length + (group.hasMore ? '+' : '') : states[group.state] }}</small>
            </summary>
            @for (row of group.records; track row.id) {
              <div class="source">
                @if (recordRoutes[group.kind]; as path) {
                  <a [routerLink]="[path, row.id]" target="_blank" rel="noopener">
                    {{ row.label }}@if (group.kind === 'disputes') { · Dispute activity }<span class="sr-only"> (opens in a new tab)</span>
                  </a>
                } @else if (group.kind === 'schedules' && orderId()) {
                  <a routerLink="/m06/orders" [queryParams]="{ record: orderId(), schedule: row.id }" target="_blank" rel="noopener">
                    {{ row.label }}<span class="sr-only"> (opens in a new tab)</span>
                  </a>
                } @else if (sourceRoute(group.kind); as path) {
                  <a [routerLink]="path" [queryParams]="{ record: row.parentId ?? row.id }" target="_blank"
                    rel="noopener">{{ row.label }}<span class="sr-only"> (opens in a new tab)</span></a>
                } @else {
                  <span>{{ row.label }}</span>
                }
                <small>{{ row.at | date:'mediumDate' }}</small>
                <span class="chip" [attr.data-status]="row.status">{{ row.status }}</span>
              </div>
            } @empty {
              <p>{{ states[group.state] }}.</p>
            }
          </details>
        }
      </section>
    }
  `,
  styles: `
    :host { display: grid; grid-template-columns: minmax(0, 1fr); gap: var(--space-4); }
    h3 { margin-block-end: var(--space-2); }
    table { min-inline-size: 39rem; }
    .estimate { margin-block-start: var(--space-3); color: var(--text-secondary); }
    details { border-bottom: 1px solid var(--border-default); }
    summary { padding: var(--space-3); cursor: pointer; font-weight: var(--font-weight-semibold); }
    summary small { float: inline-end; font-weight: var(--font-weight-normal); }
    details[open] summary { background: var(--surface-hover); }
    details p, .source { padding: var(--space-2) var(--space-3); }
    .source { display: flex; align-items: center; flex-wrap: wrap; gap: var(--space-2); }
    .source > :first-child { overflow-wrap: anywhere; flex: 1; }
    a { text-decoration: underline; text-underline-offset: .2em; }
  `,
})
export class OrderOverviewComponent {
  readonly result = input.required<OrderOverviewResult>();
  readonly orderId = input('');
  protected readonly recordRoutes: Record<string, string> = {
    approvals: '/m02/approvals',
    goodsReceipts: '/m07/procurement/goods-receipts',
    notes: '/m11/notes',
    receipts: '/m11/receipts',
    vouchers: '/m12/accounting/vouchers',
    disputes: '/m19/quality/disputes',
  };
  protected readonly labels: Record<string, string> = {
    enquiries: 'Enquiries', quotations: 'Quotations', approvals: 'Approval requests',
    purchaseOrders: 'Purchase orders', goodsReceipts: 'Goods receipts', schedules: 'Delivery schedules',
    trips: 'Delivery trips', challans: 'Delivery challans', invoices: 'Invoices', notes: 'Credit and debit notes',
    receipts: 'Receipts', vouchers: 'Accounting vouchers', disputes: 'Disputes',
  };
  protected readonly states = {
    available: 'Available', notStarted: 'Not started',
    restricted: 'Access restricted', emptyInScope: 'No records in your scope',
  };
  protected sourceRoute(kind: string): string | null {
    return ({
      enquiries: '/m04/enquiries', quotations: '/m05/quotations', purchaseOrders: '/m07/procurement',
      trips: '/m08/dispatch', challans: '/m09/challans', invoices: '/m10/invoices',
    } as Record<string, string>)[kind] ?? null;
  }
}
