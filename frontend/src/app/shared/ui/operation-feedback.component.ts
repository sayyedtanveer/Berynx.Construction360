import { Component, computed, inject, input } from '@angular/core';
import { HttpErrorService } from '../../core/http/http-error.service';
import { OperationFeedbackService } from '../../core/http/operation-feedback.service';
import { IconComponent } from './icon.component';

@Component({
  selector: 'app-operation-feedback',
  imports: [IconComponent],
  host: { '[class.inside-dialog]': 'dialogId() !== null' },
  template: `
    @if (visible()) {
      <div class="feedback-stack">
        <div role="status" aria-atomic="true">
          @if (feedback.progress(); as progress) {
            <div class="feedback progress"><app-icon name="refresh" /><span>{{ progress }}</span></div>
          } @else if (!errors.notice()) {
            @if (feedback.notice(); as notice) {
              <div class="feedback" [class.success]="notice.kind === 'success'">
                <app-icon [name]="notice.kind === 'success' ? 'check' : 'clipboard'" />
                <span>{{ notice.message }}</span>
                <button class="crystal-icon-button" type="button" aria-label="Dismiss confirmation" (click)="feedback.dismiss()">
                  <app-icon name="close" />
                </button>
              </div>
            }
          }
        </div>
        @if (errors.notice(); as error) {
          <div class="feedback failure" role="alert">
            <app-icon name="alert" /><span>{{ error.message }}</span>
            <button class="crystal-icon-button" type="button" aria-label="Dismiss error" (click)="errors.clear()">
              <app-icon name="close" />
            </button>
          </div>
        }
      </div>
    }
  `,
  styles: `
    :host {
      position: fixed; inset: auto var(--space-4) var(--space-4) auto;
      z-index: var(--z-modal); inline-size: min(26rem, calc(100% - 2 * var(--space-4)));
      pointer-events: none;
    }
    :host(.inside-dialog) {
      position: sticky; bottom: var(--space-2); inset-inline-end: auto;
      inline-size: min(26rem, 100%); display: block; margin-inline-start: auto;
    }
    .feedback-stack { display: grid; gap: var(--space-2); }
    .feedback {
      display: grid; grid-template-columns: auto minmax(0, 1fr) auto; align-items: center;
      gap: var(--space-2); padding: var(--space-2) var(--space-3);
      border: 1px solid var(--border-default); border-inline-start: 3px solid var(--brand);
      border-radius: var(--radius-lg); background: var(--surface-raised);
      background-image: var(--glass-opaque);
      color: var(--text-primary); box-shadow: var(--surface-reflection), var(--shadow-lg); pointer-events: auto;
      overflow-wrap: anywhere;
    }
    .progress { padding-block: var(--space-3); }
    .success { border-inline-start-color: var(--success); }
    .success > app-icon { color: var(--success); }
    .failure { background: var(--danger-light); border-inline-start-color: var(--danger); }
    .failure > app-icon { color: var(--danger); }
  `,
})
export class OperationFeedbackComponent {
  protected readonly feedback = inject(OperationFeedbackService);
  protected readonly errors = inject(HttpErrorService);
  readonly dialogId = input<number | null>(null);
  protected readonly visible = computed(() => this.dialogId() === this.feedback.activeDialog());
}
