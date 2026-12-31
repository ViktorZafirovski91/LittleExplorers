import { signal } from '@angular/core';

/** The message/error-flag signals plus `say()` shared by the page components. */
export function createStatusMessage() {
  const message = signal('');
  const messageIsError = signal(false);
  const say = (text: string, isError: boolean): void => { message.set(text); messageIsError.set(isError); };
  return { message, messageIsError, say };
}
