import { HttpClient } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { OAuthService } from 'angular-oauth2-oidc';
import { firstValueFrom, Observable, of, tap } from 'rxjs';
import { filter, map } from 'rxjs/operators';
import { appBasePath, appBaseUrl, Role, scopedStorageKey } from '@fe/core-models';
import { APP_ENVIRONMENT } from '@fe/core-config';
import { AUTH_MOCK_USERS, registerAuthMockApi } from './mock-auth';

const STORAGE_TOKEN = 'access_token';
const STORAGE_USER = 'app_user';
const STORAGE_INTENDED_URL = scopedStorageKey('app_intended_url');

function isAuthRoute(path: string): boolean {
  const base = appBasePath();
  const route = base !== '/' && path.startsWith(base) ? `/${path.slice(base.length)}` : path;
  return route === '/login' || route.startsWith('/login?') || route === '/forbidden';
}

function saveIntendedUrl(url: string): void {
  try {
    sessionStorage.setItem(STORAGE_INTENDED_URL, url);
  } catch {
    return;
  }
}

function takeIntendedUrl(): string | null {
  try {
    const url = sessionStorage.getItem(STORAGE_INTENDED_URL);
    sessionStorage.removeItem(STORAGE_INTENDED_URL);
    return url;
  } catch {
    return null;
  }
}

export interface AuthUser {
  id: string;
  email: string;
  name: string;
  role: Role;
  plane: 'tenant';
  tenantId?: string;
  subTenantId?: string;
  departmentCode?: string;
}

export interface LocalUserProfile {
  tenantUserId: string;
  role: Role;
  departmentCode?: string;
  subTenantId?: string;
  tenantId?: string;
  tenantCode?: string;
}

interface MeProfileDto {
  id: string;
  email: string;
  fullName: string;
  role: string;
  departmentCode?: string | null;
  subTenantId?: string | null;
  tenantId?: string | null;
  tenantCode?: string | null;
}

interface MeEnvelope {
  success: boolean;
  data?: MeProfileDto | null;
  errors?: Array<{ description?: string | null }> | null;
}

export interface LoginResponse {
  token: string;
  user: AuthUser;
}

export const AUTH_MOCK_USERS_REF = AUTH_MOCK_USERS;

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly oauth = inject(OAuthService);
  private readonly env = inject(APP_ENVIRONMENT);

  private readonly userSignal = signal<AuthUser | null>(null);
  private readonly tokenSignal = signal<string | null>(null);
  private readonly localProfileSignal = signal<LocalUserProfile | null>(null);

  readonly user = this.userSignal.asReadonly();
  readonly token = this.tokenSignal.asReadonly();
  readonly localProfile = this.localProfileSignal.asReadonly();
  readonly departmentCode = computed(() => this.localProfileSignal()?.departmentCode);
  readonly isAuthenticated = computed(() => {
    if (this.env.useMock) return this.userSignal() !== null;
    return this.oauth.hasValidAccessToken();
  });

  get isOidc(): boolean {
    return !this.env.useMock;
  }

  constructor() {
    registerAuthMockApi();
    if (this.env.useMock) {
      const storedUser = localStorage.getItem(STORAGE_USER);
      const storedToken = localStorage.getItem(STORAGE_TOKEN);
      if (storedUser && storedToken) {
        try {
          this.userSignal.set(JSON.parse(storedUser));
          this.tokenSignal.set(storedToken);
          this.syncMockProfile();
        } catch {
          localStorage.removeItem(STORAGE_USER);
          localStorage.removeItem(STORAGE_TOKEN);
        }
      }
    }
  }

  async init(): Promise<void> {
    const oidc = this.env.oidc;
    if (this.env.useMock || !oidc) return;

    this.oauth.configure({
      issuer: oidc.issuer,
      clientId: oidc.clientId,
      redirectUri: oidc.redirectUri,
      scope: oidc.scope ?? 'openid profile email',
      responseType: 'code',
      useSilentRefresh: false,
      requireHttps: false,
      clockSkewInSec: 30,
      showDebugInformation: !this.env.production,
    });

    const isCallback = new URLSearchParams(window.location.search).has('code');
    if (!isCallback && !this.oauth.hasValidAccessToken() && !isAuthRoute(window.location.pathname)) {
      saveIntendedUrl(window.location.pathname + window.location.search);
    }

    await this.oauth.loadDiscoveryDocumentAndLogin();
    if (this.oauth.hasValidAccessToken()) {
      this.tokenSignal.set(this.oauth.getAccessToken());
      this.userSignal.set(this.buildUserFromClaims());
      await this.loadLocalProfile();
      this.restoreIntendedUrl();
      this.oauth.setupAutomaticSilentRefresh();
      this.oauth.events
        .pipe(filter((e) => e.type === 'token_refresh_error' || e.type === 'session_error'))
        .subscribe(() => this.oauth.initLoginFlow());
    }
  }

  private restoreIntendedUrl(): void {
    const intended = takeIntendedUrl();
    if (!intended || isAuthRoute(intended)) return;
    const current = window.location.pathname + window.location.search;
    if (intended === current) return;
    window.history.replaceState({}, '', intended);
  }

  login(email: string, password: string, plane: string): Observable<AuthUser> {
    if (!this.env.useMock) {
      this.oauth.initLoginFlow();
      return of(this.userSignal() as AuthUser);
    }

    return this.http
      .post<LoginResponse>('/api/auth/login', { email, password, plane })
      .pipe(
        tap(({ token, user }) => {
          this.tokenSignal.set(token);
          this.userSignal.set(user);
          this.syncMockProfile();
          localStorage.setItem(STORAGE_TOKEN, token);
          localStorage.setItem(STORAGE_USER, JSON.stringify(user));
        }),
        map(({ user }) => user),
      );
  }

  logout(): Observable<void> {
    if (!this.env.useMock) {
      this.userSignal.set(null);
      this.tokenSignal.set(null);
      this.localProfileSignal.set(null);
      this.oauth.logOut();
      return of(undefined);
    }

    this.userSignal.set(null);
    this.tokenSignal.set(null);
    this.localProfileSignal.set(null);
    localStorage.removeItem(STORAGE_TOKEN);
    localStorage.removeItem(STORAGE_USER);
    return of(undefined);
  }

  logoutAndReturn(returnPath = '/login'): void {
    const returnUrl = `${appBaseUrl()}${returnPath.replace(/^\//, '')}`;
    const idToken = this.isOidc ? this.oauth.getIdToken() : null;
    const issuer = this.env.oidc?.issuer;

    if (this.isOidc) {
      try {
        this.oauth.logOut();
      } catch {
        this.tokenSignal.set(null);
      }
    }

    this.userSignal.set(null);
    this.tokenSignal.set(null);
    this.localProfileSignal.set(null);
    localStorage.removeItem(STORAGE_TOKEN);
    localStorage.removeItem(STORAGE_USER);

    window.location.href =
      idToken && issuer
        ? `${issuer}/protocol/openid-connect/logout` +
          `?id_token_hint=${encodeURIComponent(idToken)}` +
          `&post_logout_redirect_uri=${encodeURIComponent(returnUrl)}`
        : returnUrl;
  }

  async loadLocalProfile(): Promise<void> {
    if (this.env.useMock) {
      this.syncMockProfile();
      return;
    }

    try {
      const res = await firstValueFrom(this.http.get<MeEnvelope>('/api/users/me'));
      const profile = res?.success ? res.data : null;
      this.localProfileSignal.set(
        profile
          ? {
              tenantUserId: profile.id,
              role: mapLocalRole(profile.role),
              departmentCode: profile.departmentCode ?? undefined,
              subTenantId: profile.subTenantId ?? undefined,
              tenantId: profile.tenantId ?? undefined,
              tenantCode: profile.tenantCode ?? undefined,
            }
          : null,
      );
    } catch {
      this.localProfileSignal.set(null);
    }
  }

  private syncMockProfile(): void {
    const user = this.userSignal();
    if (!user || !isTenantRole(user.role)) {
      this.localProfileSignal.set(null);
      return;
    }
    this.localProfileSignal.set({
      tenantUserId: user.id,
      role: user.role,
      departmentCode: user.departmentCode,
      subTenantId: user.subTenantId,
    });
  }

  getRoles(): Role[] {
    if (this.env.useMock) {
      const user = this.userSignal();
      return user ? [user.role] : [];
    }
    const realmRoles =
      extractRealmRoles(this.oauth.getIdentityClaims()) ??
      extractRealmRoles(decodeJwtPayload(this.oauth.getAccessToken())) ??
      [];
    const roles = new Set<Role>();
    for (const r of realmRoles) {
      const mapped = mapRealmRole(r);
      if (mapped) roles.add(mapped);
    }
    const local = this.localProfileSignal();
    if (local) {
      roles.add(local.role);
    }
    return [...roles];
  }

  hasRole(role: Role): boolean {
    return this.getRoles().includes(role);
  }

  getIdentityClaims(): unknown {
    return this.env.useMock ? undefined : this.oauth.getIdentityClaims();
  }

  private buildUserFromClaims(): AuthUser {
    const claims = (this.oauth.getIdentityClaims() ?? {}) as Record<string, unknown>;
    const roles = this.getRoles();
    const name =
      (claims['name'] as string) ||
      [claims['given_name'], claims['family_name']].filter(Boolean).join(' ') ||
      (claims['preferred_username'] as string) ||
      '';
    return {
      id: (claims['sub'] as string) ?? '',
      email: (claims['email'] as string) ?? '',
      name,
      role: roles[0] ?? 'member',
      plane: 'tenant',
    };
  }
}

function mapRealmRole(realmRole: string): Role | undefined {
  switch (realmRole) {
    case 'TenantAdmin':
      return 'tenant_admin';
    case 'TenantUser':
      return 'member';
    default:
      return undefined;
  }
}

function extractRealmRoles(claims: unknown): string[] | undefined {
  return (claims as { realm_access?: { roles?: string[] } } | null)?.realm_access?.roles;
}

function mapLocalRole(backendRole: string): Role {
  switch (backendRole) {
    case 'TenantAdmin':
      return 'tenant_admin';
    case 'SubTenantAdmin':
      return 'sub_tenant_admin';
    case 'DepartmentManager':
      return 'department_manager';
    default:
      return 'member';
  }
}

function isTenantRole(role: Role): boolean {
  return role === 'tenant_admin' || role === 'sub_tenant_admin' || role === 'department_manager' || role === 'member';
}



function decodeJwtPayload(token: string | null | undefined): unknown {
  if (!token) return null;
  try {
    const payload = token.split('.')[1];
    if (!payload) return null;
    const base64 = payload.replace(/-/g, '+').replace(/_/g, '/');
    const json = decodeURIComponent(
      atob(base64)
        .split('')
        .map((c) => `%${`00${c.charCodeAt(0).toString(16)}`.slice(-2)}`)
        .join(''),
    );
    return JSON.parse(json);
  } catch {
    return null;
  }
}