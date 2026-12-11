import { DatePipe } from '@angular/common';
import { HttpContext } from '@angular/common/http';
import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ApiClient } from '../../core/api/api-client.service';
import { HANDLE_READ_ERROR_LOCALLY } from '../../core/http/api-error.interceptor';

interface GoodsReceiptRecord {
  number: string;
  receiptDate: string;
  postedAt: string | null;
  status: string;
  purchaseOrderId: string;
  directSiteTripId: string | null;
  supplierDeliveryReference: string | null;
  vehicleNumber: string | null;
  weighbridgeSlipNumber: string | null;
  remarks: string | null;
}

@Component({
  imports: [DatePipe, RouterLink],
  template: `
    <section class="crystal-surface receipt-record" aria-labelledby="goods-receipt-title">
      <h1 id="goods-receipt-title" tabindex="-1">Goods receipt</h1>
      @if (receipt(); as record) {
        <h2>{{ record.number }} <span class="chip" [attr.data-status]="record.status">{{ record.status }}</span></h2>
        <dl>
          <div><dt>Receipt date</dt><dd>{{ record.receiptDate | date:'mediumDate' }}</dd></div>
          @if (record.postedAt) { <div><dt>Posted</dt><dd>{{ record.postedAt | date:'medium' }}</dd></div> }
          @if (record.directSiteTripId) { <div><dt>Delivery type</dt><dd>Direct to site</dd></div> }
          @if (record.supplierDeliveryReference) {
            <div><dt>Supplier delivery reference</dt><dd>{{ record.supplierDeliveryReference }}</dd></div>
          }
          @if (record.vehicleNumber) { <div><dt>Vehicle</dt><dd>{{ record.vehicleNumber }}</dd></div> }
          @if (record.weighbridgeSlipNumber) { <div><dt>Weighbridge slip</dt><dd>{{ record.weighbridgeSlipNumber }}</dd></div> }
          @if (record.remarks) { <div><dt>Remarks</dt><dd>{{ record.remarks }}</dd></div> }
        </dl>
        @if (canOpenPurchaseOrder()) {
          <a class="crystal-secondary" routerLink="/m07/procurement" [queryParams]="{ record: record.purchaseOrderId }">
            Open purchase order
          </a>
        }
      } @else if (error()) {
        <p role="alert">{{ error() }}</p>
      } @else {
        <p role="status">Loading goods receipt…</p>
      }
    </section>
  `,
  styles: `
    .receipt-record{padding:var(--space-5);max-inline-size:50rem}
    h1{margin-block-start:0} h2{display:flex;align-items:center;gap:var(--space-3);flex-wrap:wrap}
    dl{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,12rem),1fr));gap:var(--space-4)}
    dt{color:var(--text-secondary);font-size:var(--font-size-sm)} dd{margin:0;overflow-wrap:anywhere}
  `,
})
export class GoodsReceiptRecordPage implements OnInit {
  private readonly api = inject(ApiClient);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly receipt = signal<GoodsReceiptRecord | null>(null);
  protected readonly error = signal('');
  protected readonly canOpenPurchaseOrder = signal(false);

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('goodsReceiptId');
    const context = new HttpContext().set(HANDLE_READ_ERROR_LOCALLY, true);
    this.api.get<{ receipt: GoodsReceiptRecord }>(`/m07/goods-receipts/${encodeURIComponent(id ?? '')}`, context).pipe(
      takeUntilDestroyed(this.destroyRef),
    ).subscribe({
      next: result => {
        this.receipt.set(result.receipt);
        this.api.get<{ permissions: string[] }>('/m02/context', context).pipe(
          takeUntilDestroyed(this.destroyRef),
        ).subscribe({ next: ({ permissions }) => this.canOpenPurchaseOrder.set(permissions.includes('m07.purchase_orders.view')),
          error: () => this.canOpenPurchaseOrder.set(false) });
      },
      error: () => this.error.set('This goods receipt is unavailable. Check your access or reopen it from Order 360.'),
    });
  }
}
