import { Component, OnInit, inject, input, signal } from '@angular/core';
import { ApiClient } from '../../core/api/api-client.service';

@Component({
  selector: 'app-guided-workflow',
  template: `
    <div class="guidance">
      <button type="button" class="crystal-secondary" [attr.aria-pressed]="guided()" (click)="toggle()">Simple mode</button>
      @if (guided()) {
        <p aria-live="polite"><strong>{{ nextStep() }}</strong> {{ help() }}</p>
      }
    </div>
  `,
  styles: [`.guidance { display:grid; gap:var(--space-2); margin-block:var(--space-3); justify-items:start; }
    .guidance p { margin:0; color:var(--text-secondary); }`],
})
export class GuidedWorkflowComponent implements OnInit {
  private readonly api = inject(ApiClient);
  private preferenceKey: string | null = null;
  private changed = false;
  readonly guided = signal(false);
  readonly nextStep = input.required<string>();
  readonly help = input('');

  ngOnInit(): void {
    this.api.get<{ workflowPreferenceKey?: string; guidedByDefault?: boolean }>('/m02/context').subscribe({
      next: context => {
        if (!context?.workflowPreferenceKey) return;
        this.preferenceKey = `berynx.workflow-mode.${context.workflowPreferenceKey}`;
        if (this.changed) {
          this.store();
          return;
        }
        let stored: string | null = null;
        try { stored = localStorage.getItem(this.preferenceKey); } catch { /* Browser storage is optional. */ }
        this.guided.set(stored ? stored === 'guided' : context.guidedByDefault === true);
      },
      error: () => {},
    });
  }

  toggle(): void {
    this.changed = true;
    this.guided.update(value => !value);
    this.store();
  }

  private store(): void {
    if (!this.preferenceKey) return;
    try { localStorage.setItem(this.preferenceKey, this.guided() ? 'guided' : 'advanced'); }
    catch { /* Keep the current mode when storage is unavailable. */ }
  }
}
