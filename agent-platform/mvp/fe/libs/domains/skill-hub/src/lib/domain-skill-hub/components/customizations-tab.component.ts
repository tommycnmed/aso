import { Component, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzModalModule } from 'ng-zorro-antd/modal';
import { NzPopconfirmModule } from 'ng-zorro-antd/popconfirm';
import { NzSelectModule } from 'ng-zorro-antd/select';
import { NzTableModule } from 'ng-zorro-antd/table';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { DEPARTMENTS, departmentLabel } from '@fe/core-models';
import {
  CUSTOMIZATION_STATUS_LABEL,
  customizationStatusColor,
  SkillCustomization,
  SkillDetail,
  SkillScopeType,
  targetNeedsValue,
} from '../models';
import { SkillHubApiService } from '../skill-hub-api.service';

@Component({
  selector: 'fe-skill-customizations-tab',
  standalone: true,
  imports: [
    FormsModule, NzButtonModule, NzIconModule, NzInputModule, NzModalModule, NzPopconfirmModule, NzSelectModule, NzTableModule, NzTagModule,
  ],
  template: `
    <div class="bar">
      <button nz-button nzType="primary" (click)="openNew()"><span nz-icon nzType="plus"></span> Thêm tuỳ biến</button>
      <span class="hint">Lớp chồng theo thứ tự: bản gốc → toàn công ty → công ty con → phòng ban (lớp sau ghi đè lớp trước).</span>
    </div>

    <nz-table #table [nzData]="skill().customizations" [nzShowPagination]="false" nzSize="small">
      <thead>
        <tr><th>Phạm vi</th><th>Tham số</th><th>Hướng dẫn bổ sung</th><th>Trạng thái</th><th></th></tr>
      </thead>
      <tbody>
        @for (c of table.data; track c.id) {
          <tr>
            <td>{{ scopeLabel(c) }}</td>
            <td>{{ paramSummary(c) }}</td>
            <td class="extra">{{ c.extraInstructions ?? '' }}</td>
            <td>
              <nz-tag [nzColor]="statusColor(c.status)">{{ statusLabel(c.status) }}</nz-tag>
              @if (c.reviewNote) { <div class="note">{{ c.reviewNote }}</div> }
            </td>
            <td class="actions">
              <a (click)="openEdit(c)">Sửa</a>
              @if (c.status === 'pending') {
                <a (click)="approve(c)">Duyệt</a>
                <a (click)="openReject(c)">Từ chối</a>
              }
              <a nz-popconfirm nzPopconfirmTitle="Xoá tuỳ biến này? Phạm vi sẽ dùng lại bản gốc." (nzOnConfirm)="remove(c)">Xoá</a>
            </td>
          </tr>
        }
      </tbody>
    </nz-table>

    <nz-modal
      [nzVisible]="formOpen()"
      nzTitle="Tuỳ biến skill"
      nzOkText="Lưu"
      [nzOkLoading]="saving()"
      nzWidth="640px"
      (nzOnOk)="save()"
      (nzOnCancel)="formOpen.set(false)"
    >
      <ng-container *nzModalContent>
        <div class="field">
          <label>Phạm vi</label>
          <nz-select [(ngModel)]="form.scopeType" [nzDisabled]="editing" (ngModelChange)="form.scopeValue = ''">
            <nz-option nzValue="tenant" nzLabel="Toàn công ty"></nz-option>
            <nz-option nzValue="sub_tenant" nzLabel="Công ty con"></nz-option>
            <nz-option nzValue="department" nzLabel="Phòng ban"></nz-option>
          </nz-select>
        </div>
        @if (needsValue(form.scopeType)) {
          <div class="field">
            <label>{{ form.scopeType === 'department' ? 'Phòng ban' : 'ID công ty con (GUID)' }}</label>
            @if (form.scopeType === 'department') {
              <nz-select [(ngModel)]="form.scopeValue" [nzDisabled]="editing" nzPlaceHolder="Chọn phòng ban">
                @for (d of departments; track d.code) {
                  <nz-option [nzValue]="d.code" [nzLabel]="d.label"></nz-option>
                }
              </nz-select>
            } @else {
              <input nz-input [(ngModel)]="form.scopeValue" [disabled]="editing" />
            }
          </div>
        }

        @for (p of skill().parameters; track p.key) {
          <div class="field">
            <label>{{ p.label }} <small>({{ p.key }}{{ p.default ? ', mặc định: ' + p.default : '' }}{{ p.required ? ', bắt buộc' : '' }})</small></label>
            <input nz-input [(ngModel)]="form.values[p.key]" [placeholder]="p.default ?? ''" />
          </div>
        }
        @if (!skill().parameters.length) {
          <p class="hint">Skill này chưa khai báo tham số (parameters.json); chỉ có thể thêm hướng dẫn bổ sung.</p>
        }

        <div class="field">
          <label>Hướng dẫn bổ sung (nối vào cuối SKILL.md)</label>
          <textarea nz-input rows="5" maxlength="4000" [(ngModel)]="form.extra"></textarea>
        </div>
      </ng-container>
    </nz-modal>

    <nz-modal
      [nzVisible]="rejecting() !== null"
      nzTitle="Từ chối tuỳ biến"
      nzOkText="Từ chối"
      nzOkDanger
      (nzOnOk)="reject()"
      (nzOnCancel)="rejecting.set(null)"
    >
      <ng-container *nzModalContent>
        <label>Lý do (bắt buộc)</label>
        <textarea nz-input rows="3" [(ngModel)]="rejectNote"></textarea>
      </ng-container>
    </nz-modal>
  `,
  styles: [
    `
      .bar { display: flex; align-items: center; gap: 16px; margin-bottom: 12px; }
      .hint { color: #8c8c8c; font-size: 12px; }
      .field { margin-bottom: 12px; display: flex; flex-direction: column; gap: 4px; }
      .field nz-select { width: 100%; }
      .actions { white-space: nowrap; }
      .actions > * + * { margin-left: 12px; }
      .extra { max-width: 280px; white-space: pre-wrap; }
      .note { color: #8c8c8c; font-size: 12px; margin-top: 4px; }
    `,
  ],
})
export class CustomizationsTabComponent {
  private readonly api = inject(SkillHubApiService);
  private readonly message = inject(NzMessageService);

  readonly skill = input.required<SkillDetail>();
  readonly changed = output<void>();

  protected readonly departments = DEPARTMENTS;
  protected readonly formOpen = signal(false);
  protected readonly saving = signal(false);
  protected readonly rejecting = signal<SkillCustomization | null>(null);
  protected rejectNote = '';
  protected editing = false;
  protected form: { scopeType: SkillScopeType; scopeValue: string; values: Record<string, string>; extra: string } = this.emptyForm();

  protected statusLabel(status: SkillCustomization['status']): string {
    return CUSTOMIZATION_STATUS_LABEL[status];
  }

  protected statusColor(status: SkillCustomization['status']): string {
    return customizationStatusColor(status);
  }

  protected needsValue(type: SkillScopeType): boolean {
    return targetNeedsValue(type);
  }

  protected scopeLabel(c: SkillCustomization): string {
    if (c.scopeType === 'tenant') return 'Toàn công ty';
    if (c.scopeType === 'department') return `Phòng ban: ${departmentLabel(c.scopeValue)}`;
    return `Công ty con: ${c.scopeValue}`;
  }

  protected paramSummary(c: SkillCustomization): string {
    return Object.entries(c.parameterValues)
      .map(([k, v]) => `${k} = ${v}`)
      .join('; ');
  }

  protected openNew(): void {
    this.editing = false;
    this.form = this.emptyForm();
    this.formOpen.set(true);
  }

  protected openEdit(c: SkillCustomization): void {
    this.editing = true;
    this.form = { scopeType: c.scopeType, scopeValue: c.scopeValue, values: { ...c.parameterValues }, extra: c.extraInstructions ?? '' };
    this.formOpen.set(true);
  }

  protected save(): void {
    if (targetNeedsValue(this.form.scopeType) && !this.form.scopeValue.trim()) {
      this.message.warning('Chọn hoặc nhập phạm vi.');
      return;
    }
    const parameterValues = Object.fromEntries(Object.entries(this.form.values).filter(([, v]) => v !== undefined && v.trim() !== ''));

    this.saving.set(true);
    this.api
      .saveCustomization(this.skill().id, {
        scopeType: this.form.scopeType,
        scopeValue: targetNeedsValue(this.form.scopeType) ? this.form.scopeValue.trim() : '',
        parameterValues,
        extraInstructions: this.form.extra.trim() || null,
      })
      .subscribe({
        next: (saved) => {
          this.saving.set(false);
          this.formOpen.set(false);
          this.message.success(saved.status === 'approved' ? 'Đã lưu và có hiệu lực.' : 'Đã lưu, đang chờ duyệt.');
          this.changed.emit();
        },
        error: (err: Error) => {
          this.saving.set(false);
          this.message.error(err.message);
        },
      });
  }

  protected approve(c: SkillCustomization): void {
    this.api.reviewCustomization(c.id, true).subscribe({
      next: () => {
        this.message.success('Đã duyệt.');
        this.changed.emit();
      },
      error: (err: Error) => this.message.error(err.message),
    });
  }

  protected openReject(c: SkillCustomization): void {
    this.rejectNote = '';
    this.rejecting.set(c);
  }

  protected reject(): void {
    const target = this.rejecting();
    if (!target) return;
    if (!this.rejectNote.trim()) {
      this.message.warning('Cần ghi lý do từ chối.');
      return;
    }
    this.api.reviewCustomization(target.id, false, this.rejectNote.trim()).subscribe({
      next: () => {
        this.rejecting.set(null);
        this.message.success('Đã từ chối.');
        this.changed.emit();
      },
      error: (err: Error) => this.message.error(err.message),
    });
  }

  protected remove(c: SkillCustomization): void {
    this.api.deleteCustomization(c.id).subscribe({
      next: () => {
        this.message.success('Đã xoá tuỳ biến.');
        this.changed.emit();
      },
      error: (err: Error) => this.message.error(err.message),
    });
  }

  private emptyForm() {
    return { scopeType: 'department' as SkillScopeType, scopeValue: '', values: {} as Record<string, string>, extra: '' };
  }
}
