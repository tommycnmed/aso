import { Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzPopconfirmModule } from 'ng-zorro-antd/popconfirm';
import { NzTableModule } from 'ng-zorro-antd/table';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { NzUploadFile, NzUploadModule } from 'ng-zorro-antd/upload';
import { ASSIGN_BEFORE_PUBLISH_HINT, SKILL_STATUS_LABEL, SkillListItem, skillStatusColor } from '../models';
import { SkillHubApiService } from '../skill-hub-api.service';

@Component({
  selector: 'fe-skills-page',
  standalone: true,
  imports: [NzButtonModule, NzIconModule, NzPopconfirmModule, NzTableModule, NzTagModule, NzUploadModule],
  template: `
    <div class="page-container">
      <div class="page-header">
        <h2 class="page-title">Skill AI</h2>
        <nz-upload [nzBeforeUpload]="beforeUpload" [nzShowUploadList]="false" nzAccept=".zip">
          <button nz-button nzType="primary" [nzLoading]="uploading()">
            <span nz-icon nzType="upload"></span> Tải lên skill (.zip)
          </button>
        </nz-upload>
      </div>
      <p class="hint">
        Skill là quy trình làm việc chuẩn (SKILL.md + tài liệu tham chiếu) mà Claude làm theo. Gán cho công ty, công ty con, phòng ban
        hoặc từng người; mỗi nơi có thể tuỳ biến tham số mà không sửa bản gốc. Người dùng nhận skill qua kết nối MCP.
      </p>

      <nz-table #table [nzData]="skills()" [nzLoading]="loading()" [nzShowPagination]="false">
        <thead>
          <tr><th>Skill</th><th>Mã</th><th>Trạng thái</th><th>Phiên bản</th><th>Đối tượng gán</th><th>Chờ duyệt</th><th></th></tr>
        </thead>
        <tbody>
          @for (s of table.data; track s.id) {
            <tr>
              <td>
                <a (click)="open(s)">{{ s.name }}</a>
                <div class="desc">{{ s.description }}</div>
              </td>
              <td><code>{{ s.code }}</code></td>
              <td><nz-tag [nzColor]="color(s)">{{ label(s) }}</nz-tag></td>
              <td>
                {{ s.publishedVersion ? 'v' + s.publishedVersion : '—' }}
                @if (s.latestVersion > (s.publishedVersion ?? 0)) { <nz-tag nzColor="orange">có bản nháp v{{ s.latestVersion }}</nz-tag> }
              </td>
              <td>{{ s.assignmentCount }}</td>
              <td>@if (s.pendingCustomizations) { <nz-tag nzColor="orange">{{ s.pendingCustomizations }}</nz-tag> }</td>
              <td>
                <div class="actions">
                <a (click)="open(s)">Quản lý</a>
                @if (s.status === 'published') {
                  <a nz-popconfirm nzPopconfirmTitle="Tắt skill? Người dùng sẽ không nhận skill này nữa (bật lại được)." (nzOnConfirm)="setStatus(s, 'archived')">Tắt</a>
                } @else {
                  @if (s.publishedVersion) {
                    @if (s.assignmentCount > 0) {
                      <a (click)="setStatus(s, 'published')">Bật</a>
                    } @else {
                      <span class="disabled" [title]="assignHint">Bật</span>
                    }
                  }
                  <a class="danger" nz-popconfirm
                    nzPopconfirmTitle="Xoá skill cùng mọi phiên bản, gán và tuỳ biến? Không hoàn tác được."
                    nzOkText="Xoá" [nzOkButtonProps]="dangerOk" (nzOnConfirm)="remove(s)">Xoá</a>
                }
                </div>
              </td>
            </tr>
          }
        </tbody>
      </nz-table>
    </div>
  `,
  styles: [
    `
      .page-header { display: flex; justify-content: space-between; align-items: center; }
      .hint { color: #8c8c8c; max-width: 820px; }
      .desc { color: #8c8c8c; font-size: 12px; max-width: 460px; }
      .actions { display: flex; gap: 12px; white-space: nowrap; }
      .danger { color: #cf1322; }
      .disabled { color: #bfbfbf; cursor: not-allowed; }
    `,
  ],
})
export class SkillsPage {
  private readonly api = inject(SkillHubApiService);
  private readonly router = inject(Router);
  private readonly message = inject(NzMessageService);

  protected readonly skills = signal<SkillListItem[]>([]);
  protected readonly loading = signal(false);
  protected readonly uploading = signal(false);

  constructor() {
    this.load();
  }

  protected readonly beforeUpload = (file: NzUploadFile): boolean => {
    this.upload(file as unknown as File);
    return false;
  };

  protected label(s: SkillListItem): string {
    return SKILL_STATUS_LABEL[s.status];
  }

  protected color(s: SkillListItem): string {
    return skillStatusColor(s.status);
  }

  protected open(s: SkillListItem): void {
    this.router.navigate(['/skills', s.id]);
  }

  protected readonly assignHint = ASSIGN_BEFORE_PUBLISH_HINT;
  protected readonly dangerOk = { nzDanger: true };

  protected setStatus(s: SkillListItem, status: 'published' | 'archived'): void {
    this.api.setStatus(s.id, status).subscribe({
      next: () => {
        this.message.success(status === 'published' ? `Đã bật "${s.name}".` : `Đã tắt "${s.name}".`);
        this.load();
      },
      error: (err: Error) => this.message.error(err.message),
    });
  }

  protected remove(s: SkillListItem): void {
    this.api.remove(s.id).subscribe({
      next: () => {
        this.message.success(`Đã xoá "${s.name}".`);
        this.load();
      },
      error: (err: Error) => this.message.error(err.message),
    });
  }

  private load(): void {
    this.loading.set(true);
    this.api.list().subscribe({
      next: (items) => {
        this.loading.set(false);
        this.skills.set(items);
      },
      error: (err: Error) => {
        this.loading.set(false);
        this.message.error(err.message);
      },
    });
  }

  private upload(file: File): void {
    this.uploading.set(true);
    this.api.importZip(file).subscribe({
      next: (result) => {
        this.uploading.set(false);
        result.warnings.forEach((w) => this.message.warning(w));
        this.message.success(result.createdSkill ? 'Đã tạo skill mới (nháp).' : `Đã thêm phiên bản v${result.version} (nháp).`);
        this.router.navigate(['/skills', result.skill.id]);
      },
      error: (err: Error) => {
        this.uploading.set(false);
        this.message.error(err.message);
      },
    });
  }
}
