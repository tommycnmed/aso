import { Component, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzSelectModule } from 'ng-zorro-antd/select';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { DEPARTMENTS } from '@fe/core-models';
import { MySkillContent, SkillDetail } from '../models';
import { SkillHubApiService } from '../skill-hub-api.service';

@Component({
  selector: 'fe-skill-preview-tab',
  standalone: true,
  imports: [FormsModule, NzButtonModule, NzInputModule, NzSelectModule, NzTagModule],
  template: `
    <p class="hint">
      Xem người dùng thuộc phạm vi này sẽ nhận nội dung gì. Xem trước dùng phiên bản mới nhất kể cả bản nháp;
      người dùng thật chỉ nhận bản đã xuất bản.
    </p>
    <div class="bar">
      <nz-select class="depts" nzMode="multiple" nzPlaceHolder="Phòng ban (có thể chọn nhiều)" [(ngModel)]="departments">
        @for (d of options; track d.code) {
          <nz-option [nzValue]="d.code" [nzLabel]="d.label"></nz-option>
        }
      </nz-select>
      <input nz-input class="sub" placeholder="ID công ty con (tuỳ chọn)" [(ngModel)]="subTenantId" />
      <button nz-button nzType="primary" [nzLoading]="loading()" (click)="run()">Xem trước</button>
    </div>

    @if (result(); as r) {
      <div class="meta">
        <nz-tag [nzColor]="r.customized ? 'blue' : 'default'">{{ r.customized ? 'Đã tuỳ biến' : 'Bản gốc' }}</nz-tag>
        <span>v{{ r.version }}</span>
        @for (m of r.missingParameters; track m) {
          <nz-tag nzColor="red">Thiếu tham số bắt buộc: {{ m }}</nz-tag>
        }
      </div>
      <pre class="code">{{ r.skillMd }}</pre>
    }
  `,
  styles: [
    `
      .hint { color: #8c8c8c; }
      .bar { display: flex; gap: 12px; margin-bottom: 12px; }
      .depts { flex: 1; } .sub { width: 280px; }
      .meta { display: flex; align-items: center; gap: 8px; margin-bottom: 8px; }
      .code { background: #f5f5f5; padding: 12px; max-height: 480px; overflow: auto; white-space: pre-wrap; border-radius: 4px; }
    `,
  ],
})
export class PreviewTabComponent {
  private readonly api = inject(SkillHubApiService);
  private readonly message = inject(NzMessageService);

  readonly skill = input.required<SkillDetail>();

  protected readonly options = DEPARTMENTS;
  protected departments: string[] = [];
  protected subTenantId = '';
  protected readonly loading = signal(false);
  protected readonly result = signal<MySkillContent | null>(null);

  protected run(): void {
    this.loading.set(true);
    this.api.preview(this.skill().id, this.departments, this.subTenantId.trim() || undefined).subscribe({
      next: (r) => {
        this.loading.set(false);
        this.result.set(r);
      },
      error: (err: Error) => {
        this.loading.set(false);
        this.message.error(err.message);
      },
    });
  }
}
