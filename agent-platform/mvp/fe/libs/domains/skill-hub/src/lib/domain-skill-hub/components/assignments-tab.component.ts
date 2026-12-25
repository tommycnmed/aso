import { Component, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzSelectModule } from 'ng-zorro-antd/select';
import { NzSwitchModule } from 'ng-zorro-antd/switch';
import { DEPARTMENTS } from '@fe/core-models';
import { SkillAssignment, SkillDetail, SkillTargetType, TARGET_TYPE_LABEL, hasEnabledAssignment, targetNeedsValue } from '../models';
import { SkillHubApiService } from '../skill-hub-api.service';

interface Row extends SkillAssignment {
  key: number;
}

@Component({
  selector: 'fe-skill-assignments-tab',
  standalone: true,
  imports: [FormsModule, NzButtonModule, NzIconModule, NzInputModule, NzSelectModule, NzSwitchModule],
  template: `
    <p class="hint">
      Chỉ skill đang bật và có ít nhất một phiên bản đã xuất bản mới tới được người dùng. Gán cụ thể hơn thắng gán rộng hơn;
      tắt gán của một phòng ban hoặc một người để loại họ khỏi skill.
      Phải có ít nhất một gán đang bật thì mới xuất bản được skill.
    </p>

    @for (row of rows(); track row.key) {
      <div class="row">
        <nz-select class="type" [(ngModel)]="row.targetType" (ngModelChange)="onTypeChange(row)">
          @for (t of types; track t.value) {
            <nz-option [nzValue]="t.value" [nzLabel]="t.label"></nz-option>
          }
        </nz-select>

        @if (needsValue(row.targetType)) {
          @if (row.targetType === 'department') {
            <nz-select class="value" [(ngModel)]="row.targetValue" nzPlaceHolder="Chọn phòng ban">
              @for (d of departments; track d.code) {
                <nz-option [nzValue]="d.code" [nzLabel]="d.label"></nz-option>
              }
            </nz-select>
          } @else {
            <input nz-input class="value" [(ngModel)]="row.targetValue" placeholder="ID (GUID) của {{ label(row.targetType).toLowerCase() }}" />
          }
        } @else {
          <span class="value muted">Mọi người dùng trong công ty</span>
        }

        <nz-select class="pin" [(ngModel)]="row.pinnedVersion" nzPlaceHolder="Luôn bản mới nhất" nzAllowClear>
          @for (v of publishedVersions(); track v) {
            <nz-option [nzValue]="v" [nzLabel]="'Ghim v' + v"></nz-option>
          }
        </nz-select>

        <nz-switch [(ngModel)]="row.enabled" nzCheckedChildren="Bật" nzUnCheckedChildren="Tắt"></nz-switch>
        <button nz-button nzType="text" nzDanger (click)="remove(row)"><span nz-icon nzType="delete"></span></button>
      </div>
    }

    <div class="bar">
      <button nz-button (click)="add()"><span nz-icon nzType="plus"></span> Thêm đối tượng</button>
      <button nz-button nzType="primary" [nzLoading]="saving()" (click)="save()">Lưu</button>
    </div>
  `,
  styles: [
    `
      .hint { color: #8c8c8c; }
      .row { display: flex; gap: 12px; align-items: center; margin-bottom: 8px; }
      .type { width: 160px; } .value { flex: 1; } .pin { width: 180px; }
      .muted { color: #8c8c8c; }
      .bar { display: flex; gap: 12px; margin-top: 16px; }
    `,
  ],
})
export class AssignmentsTabComponent {
  private readonly api = inject(SkillHubApiService);
  private readonly message = inject(NzMessageService);

  readonly skill = input.required<SkillDetail>();
  readonly changed = output<void>();

  protected readonly departments = DEPARTMENTS;
  protected readonly types = (Object.keys(TARGET_TYPE_LABEL) as SkillTargetType[]).map((value) => ({
    value,
    label: TARGET_TYPE_LABEL[value],
  }));
  protected readonly rows = signal<Row[]>([]);
  protected readonly saving = signal(false);
  private nextKey = 1;

  constructor() {
    effect(() => {
      this.rows.set(this.skill().assignments.map((a) => ({ ...a, key: this.nextKey++ })));
    });
  }

  protected publishedVersions(): number[] {
    return this.skill()
      .versions.filter((v) => v.status === 'published')
      .map((v) => v.version);
  }

  protected needsValue(type: SkillTargetType): boolean {
    return targetNeedsValue(type);
  }

  protected label(type: SkillTargetType): string {
    return TARGET_TYPE_LABEL[type];
  }

  protected onTypeChange(row: Row): void {
    row.targetValue = '';
  }

  protected add(): void {
    this.rows.update((rows) => [
      ...rows,
      { key: this.nextKey++, targetType: 'department', targetValue: '', enabled: true, pinnedVersion: null },
    ]);
  }

  protected remove(row: Row): void {
    this.rows.update((rows) => rows.filter((r) => r.key !== row.key));
  }

  protected save(): void {
    const payload: SkillAssignment[] = this.rows().map((r) => ({
      targetType: r.targetType,
      targetValue: targetNeedsValue(r.targetType) ? r.targetValue.trim() : '',
      enabled: r.enabled,
      pinnedVersion: r.pinnedVersion ?? null,
    }));
    if (payload.some((p) => targetNeedsValue(p.targetType) && !p.targetValue)) {
      this.message.warning('Chọn hoặc nhập giá trị cho mọi đối tượng.');
      return;
    }
    if (this.skill().status === 'published' && !hasEnabledAssignment(payload)) {
      this.message.warning('Skill đang bật phải còn ít nhất một đối tượng được gán (đang bật). Muốn gỡ hết, hãy tắt skill trước.');
      return;
    }

    this.saving.set(true);
    this.api.saveAssignments(this.skill().id, payload).subscribe({
      next: () => {
        this.saving.set(false);
        this.message.success('Đã lưu danh sách gán.');
        this.changed.emit();
      },
      error: (err: Error) => {
        this.saving.set(false);
        this.message.error(err.message);
      },
    });
  }
}
