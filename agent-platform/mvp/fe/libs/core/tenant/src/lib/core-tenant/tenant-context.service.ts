import { computed, Injectable, signal } from '@angular/core';

export interface SubTenantOption {
  id: string;
  name: string;
  tenantId: string;
}

@Injectable({ providedIn: 'root' })
export class TenantContextService {
  private readonly tenantCodeSignal = signal<string>('CNMED');
  private readonly subTenantIdSignal = signal<string | null>(null);

  readonly activeTenantCode = this.tenantCodeSignal.asReadonly();
  readonly activeTenantId = this.tenantCodeSignal.asReadonly();
  readonly activeSubTenantId = this.subTenantIdSignal.asReadonly();

  readonly scopeLabel = computed(
    () => `${this.tenantCodeSignal()}${this.subTenantIdSignal() ? ` / ${this.subTenantIdSignal()}` : ''}`,
  );

  switchTenant(tenantId: string): void {
    this.tenantCodeSignal.set(tenantId);
  }

  switchTenantCode(code: string): void {
    this.tenantCodeSignal.set(code);
  }

  switchSubTenant(subTenantId: string | null): void {
    this.subTenantIdSignal.set(subTenantId);
  }
}
