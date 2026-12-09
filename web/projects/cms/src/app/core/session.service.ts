import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, finalize, forkJoin, map, shareReplay, switchMap, tap, throwError, catchError, of } from 'rxjs';
import { Capabilities, TokenResponse } from '../models';
import { ApiClient } from './api-client';

export const STORAGE_KEY = 'cms.session';
export const NO_ACCESS: Capabilities = { write: false, review: false, publish: false, admin: false };

interface Stored {
  email: string;
  accessToken: string;
  refreshToken: string;
  caps: Capabilities;
}

/** Sign-in state: tokens live in memory and sessionStorage (cleared when the tab closes). */
@Injectable({ providedIn: 'root' })
export class SessionService {
  private readonly api = inject(ApiClient);
  private readonly router = inject(Router);
  private readonly state = signal<Stored | null>(this.restore());
  private refreshing$: Observable<string> | null = null;

  readonly signedIn = computed(() => this.state() !== null);
  readonly email = computed(() => this.state()?.email ?? '');
  readonly caps = computed<Capabilities>(() => this.state()?.caps ?? NO_ACCESS);

  accessToken(): string | null { return this.state()?.accessToken ?? null; }
  hasRefreshToken(): boolean { return !!this.state()?.refreshToken; }

  login(email: string, password: string): Observable<void> {
    return this.api.login(email, password).pipe(
      tap((t) => this.set({ email, accessToken: t.accessToken, refreshToken: t.refreshToken, caps: NO_ACCESS })),
      switchMap(() => this.discoverCapabilities()),
      tap((caps) => this.patch({ caps })),
      map(() => undefined),
    );
  }

  /** Shared by concurrent 401s: only one refresh request is in flight. */
  refresh(): Observable<string> {
    const refreshToken = this.state()?.refreshToken;
    if (!refreshToken) return throwError(() => new Error('No refresh token'));
    this.refreshing$ ??= this.api.refresh(refreshToken).pipe(
      tap((t: TokenResponse) => this.patch({ accessToken: t.accessToken, refreshToken: t.refreshToken })),
      map((t) => t.accessToken),
      finalize(() => (this.refreshing$ = null)),
      shareReplay(1),
    );
    return this.refreshing$;
  }

  /** Best-effort server-side revoke, then forget everything locally. */
  signOut(): void {
    const had = this.signedIn();
    const revoke = had ? this.api.logout().pipe(catchError(() => of(undefined))) : of(undefined);
    revoke.subscribe(() => this.expire(false));
  }

  /** Session is no longer valid (refresh failed or no token): clear and go to sign-in. */
  expire(remember = true): void {
    this.state.set(null);
    sessionStorage.removeItem(STORAGE_KEY);
    const returnUrl = remember ? this.router.url : '';
    void this.router.navigate(['/sign-in'], returnUrl && !returnUrl.startsWith('/sign-in') ? { queryParams: { returnUrl } } : {});
  }

  private discoverCapabilities(): Observable<Capabilities> {
    return forkJoin({
      write: this.api.probe('POST', '/cms/questions'),
      review: this.api.probe('POST', '/cms/categories'),
      publish: this.api.probe('POST', '/cms/releases/zz'),
      admin: this.api.probe('POST', '/admin/staff'),
    });
  }

  private set(s: Stored): void {
    this.state.set(s);
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify(s));
  }
  private patch(p: Partial<Stored>): void {
    const cur = this.state();
    if (cur) this.set({ ...cur, ...p });
  }
  private restore(): Stored | null {
    try {
      const raw = sessionStorage.getItem(STORAGE_KEY);
      return raw ? (JSON.parse(raw) as Stored) : null;
    } catch {
      return null;
    }
  }
}
