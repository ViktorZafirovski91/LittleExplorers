import { signal } from '@angular/core';
import { Observable, Subscription } from 'rxjs';
import { errorMessage } from './errors';

/** Loading / error / data triple for a page that fetches once (and again on demand). */
export class AsyncState<T> {
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  readonly data = signal<T | null>(null);

  private current: Subscription | null = null;

  /** Starting a new run cancels the previous one, so a slow earlier response cannot overwrite a newer result. */
  run(source: Observable<T>): void {
    this.current?.unsubscribe();
    this.loading.set(true);
    this.error.set(null);
    this.current = source.subscribe({
      next: (v) => { this.data.set(v); this.loading.set(false); },
      error: (e: unknown) => { this.error.set(errorMessage(e)); this.loading.set(false); },
    });
  }
}
