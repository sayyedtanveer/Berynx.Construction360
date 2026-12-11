import { computed, Injectable, signal } from '@angular/core';
import type { HttpEvent } from '@angular/common/http';
import type { Observable } from 'rxjs';

interface FeedbackNotice {
  message: string;
  kind: 'success' | 'info';
}

@Injectable({ providedIn: 'root' })
export class OperationFeedbackService {
  private nextId = 0;
  private readonly running = signal<{ id: number; message: string }[]>([]);
  private readonly currentNotice = signal<FeedbackNotice | null>(null);
  private readonly dialogs = signal<number[]>([]);
  readonly requests = new Map<string, Observable<HttpEvent<unknown>>>();
  readonly notice = this.currentNotice.asReadonly();
  readonly activeDialog = computed(() => this.dialogs().at(-1) ?? null);
  readonly progress = computed(() => {
    const operations = this.running();
    return operations.length > 1 ? `${operations.length} changes in progress…` : operations[0]?.message;
  });

  start(message: string): number {
    const id = ++this.nextId;
    this.currentNotice.set(null);
    this.running.update(operations => [...operations, { id, message }]);
    return id;
  }

  finish(id: number): void {
    this.running.update(operations => operations.filter(operation => operation.id !== id));
  }

  report(message: string, kind: FeedbackNotice['kind'] = 'success'): void {
    this.currentNotice.set({ message, kind });
  }

  dismiss(): void {
    this.currentNotice.set(null);
  }

  dialogOpened(): number {
    const id = ++this.nextId;
    this.dialogs.update(dialogs => [...dialogs, id]);
    return id;
  }

  dialogClosed(id: number): void {
    this.dialogs.update(dialogs => dialogs.filter(dialog => dialog !== id));
  }
}
