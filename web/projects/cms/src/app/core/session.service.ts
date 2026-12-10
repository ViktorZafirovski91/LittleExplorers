import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, finalize, map, shareReplay, switchMap, tap, throwError, catchError, of } from 'rxjs';
import { Capabilities, TokenResponse } from '../models';
import { ApiClient } from './api-client';

export const STORAGE_KEY = 'cms.session';
export function capabilitiesOf(roles: readonly string[]): Capabilities {
  const has = (...names: string[]) => names.some((n) => roles.includes(n));
  return {
    write: has('Author', 'Reviewer', 'Admin'),
    review: has('Reviewer', 'Admin'),
    publish: has('Publisher', 'Admin'),
    admin: has('Admin'),
  };
}

export const NO_ACCESS: Capabilities = { write: false, review: false, publish: false, admin: false };

interface Stored {
  email: string;
  accessToken: string;
  refreshToken: string;
  caps: Capabilities;
}

const CAP_KEYS = ['write', 'review', 'publish', 'admin'] as const;
const isNonEmptyString = (v: unknown): v is string => typeof v === 'string' && v.length > 0;

/** Guards against a tampered or stale sessionStorage entry. */
export function isStored(v: unknown): v is Stored {
  if (!v || typeof v !== 'object') return false;
  const o = v as Record<string, unknown>;
  const caps = o['caps'];
  return typeof o['email'] === 'string' && isNonEmptyString(o['accessToken']) && isNonEmptyString(o['refreshToken'])
    && !!caps && typeof caps === 'object' && CAP_KEYS.every((k) => typeof (caps as Record<string, unknown>)[k] === 'boolean');
}

/**
 * Sign-in state: tokens live in memory and sessionStorage (cleared when the tab closes).
 * Trade-off: sessionStorage is readable by any script on the page (XSS); there is no httpOnly cookie option with this API. */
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
      // Held in memory only while capabilities are discovered: nothing is persisted unless the check completes.
      tap((t) => this.state.set({ email, accessToken: t.accessToken, refreshToken: t.refreshToken, caps: NO_ACCESS })),
      switchMap(() => this.discoverCapabilities().pipe(
        catchError((e: unknown) => {
          this.state.set(null);
          sessionStorage.removeItem(STORAGE_KEY);
          return throwError(() => e);
        }),
      )),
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

  /** Mirrors the API policies: write = Author/Reviewer/Admin, review = Reviewer/Admin, publish = Publisher/Admin, admin = Admin. */
  private discoverCapabilities(): Observable<Capabilities> {
    return this.api.me().pipe(map(({ roles }) => capabilitiesOf(roles)));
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
      if (!raw) return null;
      const v: unknown = JSON.parse(raw);
      if (isStored(v)) return v;
    } catch {
      // fall through: unreadable stored session
    }
    sessionStorage.removeItem(STORAGE_KEY);
    return null;
  }
}
