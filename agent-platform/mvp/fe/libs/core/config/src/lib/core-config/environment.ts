import { InjectionToken } from '@angular/core';

export interface OidcEnvironment {
  issuer: string;
  clientId: string;
  redirectUri: string;
  scope?: string;
}

export interface AppEnvironment {
  production: boolean;
  appName: string;
  apiBaseUrl: string;
  defaultLanguage: 'vi' | 'en';
  useMock: boolean;
  oidc?: OidcEnvironment;
}

export const APP_ENVIRONMENT = new InjectionToken<AppEnvironment>('APP_ENVIRONMENT');

export const defaultEnvironment: AppEnvironment = {
  production: false,
  appName: 'CN MED',
  apiBaseUrl: '/api',
  defaultLanguage: 'vi',
  useMock: false,
  oidc: undefined,
};
