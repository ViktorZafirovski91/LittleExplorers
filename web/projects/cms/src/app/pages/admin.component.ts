import { Component, inject, signal } from '@angular/core';
import { FormArray, FormBuilder, FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiClient } from '../core/api-client';
import { errorMessage } from '../core/errors';
import { STAFF_ROLES, StaffRole } from '../models';

@Component({
  selector: 'app-admin',
  standalone: true,
  imports: [ReactiveFormsModule],
  template: `
    <h1>Create staff account</h1>
    <form [formGroup]="form" (ngSubmit)="submit()" class="stack narrow">
      <label>Email <input type="email" formControlName="email" autocomplete="off" required></label>
      <label>Initial password <input type="password" formControlName="password" autocomplete="new-password" required minlength="8"></label>
      <fieldset><legend>Roles</legend>
        @for (r of roles; track r; let i = $index) {
          <label class="inline"><input type="checkbox" [formControl]="roleControls[i]"> {{ r }}</label>
        }
      </fieldset>
      @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
      @if (done()) { <p class="ok" role="status">{{ done() }}</p> }
      <button type="submit" [disabled]="busy()">Create account</button>
    </form>`,
})
export class AdminComponent {
  private readonly api = inject(ApiClient);
  readonly roles = STAFF_ROLES;
  readonly roleControls = STAFF_ROLES.map(() => new FormControl(false, { nonNullable: true }));
  readonly form = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(8)]],
    roleList: new FormArray(this.roleControls),
  });
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly done = signal('');

  submit(): void {
    this.done.set('');
    const roles: StaffRole[] = STAFF_ROLES.filter((_, i) => this.roleControls[i].value);
    if (this.form.controls.email.invalid || this.form.controls.password.invalid || roles.length === 0) {
      this.form.markAllAsTouched();
      this.error.set('Enter a valid email, a password of at least 8 characters and choose at least one role.');
      return;
    }
    this.error.set(null);
    this.busy.set(true);
    const { email, password } = this.form.getRawValue();
    this.api.createStaff({ email, password, roles }).subscribe({
      next: (s) => {
        this.busy.set(false);
        this.done.set(`Created ${s.email} with roles ${s.roles.join(', ')}.`);
        this.form.reset();
      },
      error: (e: unknown) => { this.busy.set(false); this.error.set(errorMessage(e)); },
    });
  }
}
