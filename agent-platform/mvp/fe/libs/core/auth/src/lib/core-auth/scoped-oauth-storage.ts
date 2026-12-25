import { Provider } from '@angular/core';
import { OAuthStorage } from 'angular-oauth2-oidc';
import { scopedStorageKey } from '@fe/core-models';

export class ScopedOAuthStorage implements OAuthStorage {
  getItem(key: string): string | null {
    return sessionStorage.getItem(scopedStorageKey(key));
  }

  setItem(key: string, data: string): void {
    sessionStorage.setItem(scopedStorageKey(key), data);
  }

  removeItem(key: string): void {
    sessionStorage.removeItem(scopedStorageKey(key));
  }
}

export function provideScopedOAuthStorage(): Provider {
  return { provide: OAuthStorage, useFactory: () => new ScopedOAuthStorage() };
}
