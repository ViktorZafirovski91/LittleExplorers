import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { ProbeError } from '../core/api-client';
import { SessionService } from '../core/session.service';
import { errorMessage } from '../core/errors';

/** Only same-app absolute paths are followed after sign-in (no '//host', no scheme, not the sign-in page itself). */
export function safeReturnUrl(url: string | null): string {
  if (!url || !url.startsWith('/') || url.startsWith('//') || url.startsWith('/\\') || url.startsWith('/sign-in')) return '/questions';
  return url;
}

@Component({
  selector: 'app-sign-in',
  standalone: true,
  imports: [ReactiveFormsModule],
  template: `
    <h1>Sign in</h1>
    <form [formGroup]="form" (ngSubmit)="submit()" class="stack narrow">
      <label>Email <input type="email" formControlName="email" autocomplete="username" required></label>
      <label>Password <input type="password" formControlName="password" autocomplete="current-password" required></label>
      @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
      <button type="submit" [disabled]="busy()">{{ busy() ? 'Signing in…' : 'Sign in' }}</button>
    </form>`,
})
export class SignInComponent {
  private readonly session = inject(SessionService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  readonly form = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required],
  });
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);

  submit(): void {
    if (this.form.invalid) { this.form.markAllAsTouched(); this.error.set('Enter your email and password.'); return; }
    this.busy.set(true);
    this.error.set(null);
    const { email, password } = this.form.getRawValue();
    this.session.login(email, password).subscribe({
      next: () => {
        this.busy.set(false);
        void this.router.navigateByUrl(safeReturnUrl(this.route.snapshot.queryParamMap.get('returnUrl')));
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(e instanceof ProbeError ? e.message : e instanceof HttpErrorResponse && e.status === 401
          ? 'Sign-in failed. Check your email and password.' : errorMessage(e));
      },
    });
  }
}
