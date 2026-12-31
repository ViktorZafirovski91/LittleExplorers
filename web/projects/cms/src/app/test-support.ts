import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { STORAGE_KEY } from './core/session.service';
import { Capabilities } from './models';

/** Stores a signed-in session for specs; `overrides` replaces any stored field (e.g. tokens). */
export function seedSession(caps: Capabilities, overrides: Record<string, unknown> = {}): void {
  sessionStorage.setItem(STORAGE_KEY, JSON.stringify({ email: 'a@x.test', accessToken: 't', refreshToken: 'r', caps, ...overrides }));
}

export const httpTestProviders = () => [provideHttpClient(), provideHttpClientTesting()];
export const routerHttpTestProviders = () => [provideRouter([]), ...httpTestProviders()];
