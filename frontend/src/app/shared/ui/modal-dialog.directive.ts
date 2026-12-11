import { afterNextRender, ApplicationRef, createComponent, DestroyRef, Directive, ElementRef, EnvironmentInjector, inject, output } from '@angular/core';
import { OperationFeedbackService } from '../../core/http/operation-feedback.service';
import { OperationFeedbackComponent } from './operation-feedback.component';

@Directive({
  selector: 'dialog[appModal]',
  host: { '(click)': 'onClick($event)' },
})
export class ModalDialogDirective {
  private readonly dialog = inject<ElementRef<HTMLDialogElement>>(ElementRef).nativeElement;
  readonly dismiss = output();

  constructor() {
    const dialog = this.dialog;
    const app = inject(ApplicationRef);
    const environmentInjector = inject(EnvironmentInjector);
    const feedback = inject(OperationFeedbackService);
    const dispose = inject(DestroyRef);
    afterNextRender(() => {
      if (!dialog.isConnected || dialog.open) return;
      if (typeof dialog.showModal === 'function') dialog.showModal();
      else dialog.setAttribute('open', '');
      const hostElement = dialog.ownerDocument.createElement('app-operation-feedback');
      dialog.append(hostElement);
      const notice = createComponent(OperationFeedbackComponent, { environmentInjector, hostElement });
      const id = feedback.dialogOpened();
      notice.setInput('dialogId', id);
      app.attachView(notice.hostView);
      dispose.onDestroy(() => {
        app.detachView(notice.hostView);
        notice.destroy();
        feedback.dialogClosed(id);
      });
    });
    dispose.onDestroy(() => {
      if (dialog.open && typeof dialog.close === 'function') dialog.close();
    });
  }

  protected onClick(event: MouseEvent): void {
    if (event.target !== this.dialog) return;
    const { left, top, right, bottom } = this.dialog.getBoundingClientRect();
    if (event.clientX < left || event.clientX > right || event.clientY < top || event.clientY > bottom) {
      this.dismiss.emit();
    }
  }
}
