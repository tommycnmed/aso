import { Component, EventEmitter, Input, OnChanges, Output, SimpleChanges, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Observable } from 'rxjs';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { EmptyStateComponent } from '@fe/shared-ui';
import { OrgApiService } from '../org-api.service';
import { OrgProfile, OrgProfilePayload, OrgTreeNode, SubTenantDetail } from '../models';

interface ProfileForm {
  name: string;
  shortName: string;
  taxCode: string;
  contactEmail: string;
  contactPhone: string;
  website: string;
  address: string;
  logoUrl: string;
  description: string;
  timezone: string;
  defaultCurrency: string;
}

@Component({
  selector: 'fe-org-profile-panel',
  standalone: true,
  imports: [FormsModule, DatePipe, NzButtonModule, NzIconModule, NzInputModule, NzTagModule, EmptyStateComponent],
  templateUrl: './org-profile-panel.component.html',
  styleUrl: './org-profile-panel.component.scss',
})
export class OrgProfilePanelComponent implements OnChanges {
  @Input({ required: true }) unitType: OrgTreeNode['type'] = 'tenant';
  @Input() unitId?: string | null;
  @Input() canEdit = true;
  @Output() saved = new EventEmitter<void>();

  private readonly api = inject(OrgApiService);
  private readonly message = inject(NzMessageService);

  protected loading = false;
  protected saving = false;
  protected profile: (OrgProfile & Partial<SubTenantDetail>) | null = null;
  protected form: ProfileForm = this.emptyForm();

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['unitId'] || changes['unitType']) this.load();
  }

  load(): void {
    const request$ = this.buildGetRequest();
    if (!request$) {
      this.profile = null;
      this.form = this.emptyForm();
      return;
    }

    this.loading = true;
    request$.subscribe({
      next: (profile) => {
        this.profile = profile;
        this.form = this.toForm(profile);
        this.loading = false;
      },
      error: (err: unknown) => {
        this.loading = false;
        this.profile = null;
        this.message.error(this.describe(err, 'Không tải được thông tin đơn vị'));
      },
    });
  }

  save(): void {
    if (!this.form.name.trim()) {
      this.message.warning('Nhập tên đơn vị');
      return;
    }

    const payload: OrgProfilePayload = { ...this.form };
    const request$: Observable<boolean> | null =
      this.unitType === 'sub_tenant' && this.unitId
        ? this.api.updateSubTenant(this.unitId, {
            ...payload,
            code: this.profile?.code ?? '',
            status: this.profile?.status ?? 'Active',
            inheritsFromTenant: this.profile?.inheritsFromTenant ?? true,
          })
        : this.unitType === 'tenant'
          ? this.api.updateTenantProfile(payload)
          : null;

    if (!request$) return;

    this.saving = true;
    request$.subscribe({
      next: () => {
        this.saving = false;
        this.message.success('Đã lưu thông tin đơn vị');
        this.load();
        this.saved.emit();
      },
      error: (err: unknown) => {
        this.saving = false;
        this.message.error(this.describe(err, 'Không lưu được thông tin đơn vị'));
      },
    });
  }

  reset(): void {
    if (this.profile) this.form = this.toForm(this.profile);
  }

  private buildGetRequest(): Observable<OrgProfile> | null {
    if (this.unitType === 'sub_tenant') {
      return this.unitId ? this.api.getSubTenant(this.unitId) : null;
    }
    return this.unitType === 'tenant' ? this.api.getTenantProfile() : null;
  }

  private emptyForm(): ProfileForm {
    return {
      name: '',
      shortName: '',
      taxCode: '',
      contactEmail: '',
      contactPhone: '',
      website: '',
      address: '',
      logoUrl: '',
      description: '',
      timezone: '',
      defaultCurrency: '',
    };
  }

  private toForm(profile: OrgProfile): ProfileForm {
    return {
      name: profile.name ?? '',
      shortName: profile.shortName ?? '',
      taxCode: profile.taxCode ?? '',
      contactEmail: profile.contactEmail ?? '',
      contactPhone: profile.contactPhone ?? '',
      website: profile.website ?? '',
      address: profile.address ?? '',
      logoUrl: profile.logoUrl ?? '',
      description: profile.description ?? '',
      timezone: profile.timezone ?? '',
      defaultCurrency: profile.defaultCurrency ?? '',
    };
  }

  private describe(err: unknown, fallback: string): string {
    return err instanceof Error ? err.message : fallback;
  }

  protected expiryLabel(planExpiresAt?: string | null): string {
    if (!planExpiresAt) return 'Không thời hạn';

    const date = new Date(planExpiresAt);
    if (Number.isNaN(date.getTime())) return 'Không thời hạn';

    const day = String(date.getDate()).padStart(2, '0');
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const label = `${day}/${month}/${date.getFullYear()}`;
    return date.getTime() < Date.now() ? `Đã hết hạn ${label}` : label;
  }
}
