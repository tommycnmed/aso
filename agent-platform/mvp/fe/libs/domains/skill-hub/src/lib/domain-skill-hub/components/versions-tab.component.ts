import { Component, computed, inject, input, output, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzModalModule } from 'ng-zorro-antd/modal';
import { NzPopconfirmModule } from 'ng-zorro-antd/popconfirm';
import { NzTableModule } from 'ng-zorro-antd/table';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { NzUploadFile, NzUploadModule } from 'ng-zorro-antd/upload';
import { ASSIGN_BEFORE_PUBLISH_HINT, SkillDetail, SkillDiff, SkillVersionContent, hasEnabledAssignment } from '../models';
import { SkillHubApiService } from '../skill-hub-api.service';

@Component({
  selector: 'fe-skill-versions-tab',
  standalone: true,
  imports: [DatePipe, NzButtonModule, NzIconModule, NzModalModule, NzPopconfirmModule, NzTableModule, NzTagModule, NzUploadModule],
  template: `
    <div class="bar">
      <nz-upload [nzBeforeUpload]="beforeUpload" [nzShowUploadList]="false" nzAccept=".zip">
        <button nz-button nzType="primary" [nzLoading]="uploading()">
          <span nz-icon nzType="upload"></span> Tải lên phiên bản mới (.zip)
        </button>
      </nz-upload>
      <span class="hint">
        Gói gồm SKILL.md (frontmatter name + description) và tài liệu tham chiếu; tối đa 4 MB, chỉ file văn bản.
        Bản mới ở trạng thái nháp cho tới khi xuất bản; bản đã xuất bản không sửa được.
      </span>
    </div>

    @for (warning of warnings(); track warning) {
      <div class="warn">{{ warning }}</div>
    }

    @if (!canPublish() && hasDraft()) {
      <div class="warn">{{ assignHint }}</div>
    }

    <nz-table #table [nzData]="skill().versions" [nzShowPagination]="false" nzSize="small">
      <thead>
        <tr>
          <th>Phiên bản</th>
          <th>Trạng thái</th>
          <th>File</th>
          <th>Ghi chú</th>
          <th>Tạo lúc</th>
          <th></th>
        </tr>
      </thead>
      <tbody>
        @for (v of table.data; track v.version) {
          <tr>
            <td>v{{ v.version }}</td>
            <td>
              <nz-tag [nzColor]="v.status === 'published' ? 'green' : 'orange'">
                {{ v.status === 'published' ? 'Đã xuất bản' : 'Nháp' }}
              </nz-tag>
            </td>
            <td>{{ v.fileCount }}</td>
            <td>{{ v.changelog ?? '' }}</td>
            <td>{{ v.created | date: 'dd/MM/yyyy HH:mm' }}</td>
            <td class="actions">
              <a (click)="view(v.version)">Xem</a>
              @if (v.version > 1) {
                <a (click)="compare(v.version - 1, v.version)">So với v{{ v.version - 1 }}</a>
              }
              @if (v.status === 'draft') {
                @if (canPublish()) {
                  <a nz-popconfirm nzPopconfirmTitle="Xuất bản phiên bản này? Sau đó không sửa được nữa." (nzOnConfirm)="publish(v.version)">
                    Xuất bản
                  </a>
                } @else {
                  <span class="disabled" [title]="assignHint">Xuất bản</span>
                }
              }
            </td>
          </tr>
        }
      </tbody>
    </nz-table>

    <nz-modal
      [nzVisible]="content() !== null"
      [nzTitle]="'Nội dung phiên bản v' + (content()?.version ?? '')"
      [nzFooter]="null"
      nzWidth="760px"
      (nzOnCancel)="content.set(null)"
    >
      <ng-container *nzModalContent>
        @if (content(); as c) {
          <h4>SKILL.md</h4>
          <pre class="code">{{ c.skillMd }}</pre>
          @for (file of fileNames(c); track file) {
            <h4>{{ file }}</h4>
            <pre class="code">{{ c.files[file] }}</pre>
          }
        }
      </ng-container>
    </nz-modal>

    <nz-modal
      [nzVisible]="diff() !== null"
      [nzTitle]="'So sánh v' + (diff()?.from ?? '') + ' → v' + (diff()?.to ?? '')"
      [nzFooter]="null"
      (nzOnCancel)="diff.set(null)"
    >
      <ng-container *nzModalContent>
        @if (diff(); as d) {
          @if (!d.added.length && !d.removed.length && !d.modified.length) {
            <p>Hai phiên bản giống hệt nhau.</p>
          }
          @for (f of d.added; track f) { <div class="added">+ {{ f }}</div> }
          @for (f of d.removed; track f) { <div class="removed">− {{ f }}</div> }
          @for (f of d.modified; track f) { <div class="modified">~ {{ f }}</div> }
        }
      </ng-container>
    </nz-modal>
  `,
  styles: [
    `
      .bar { display: flex; align-items: center; gap: 16px; margin-bottom: 12px; }
      .hint { color: #8c8c8c; font-size: 12px; }
      .warn { background: #fffbe6; border: 1px solid #ffe58f; padding: 8px 12px; margin-bottom: 8px; border-radius: 4px; }
      .actions { white-space: nowrap; }
      .actions > * + * { margin-left: 12px; }
      .disabled { color: #bfbfbf; cursor: not-allowed; }
      .code { background: #f5f5f5; padding: 12px; max-height: 320px; overflow: auto; white-space: pre-wrap; border-radius: 4px; }
      .added { color: #389e0d; } .removed { color: #cf1322; } .modified { color: #d48806; }
    `,
  ],
})
export class VersionsTabComponent {
  private readonly api = inject(SkillHubApiService);
  private readonly message = inject(NzMessageService);

  readonly skill = input.required<SkillDetail>();
  readonly changed = output<void>();

  protected readonly uploading = signal(false);
  protected readonly warnings = signal<string[]>([]);
  protected readonly content = signal<SkillVersionContent | null>(null);
  protected readonly diff = signal<SkillDiff | null>(null);
  protected readonly assignHint = ASSIGN_BEFORE_PUBLISH_HINT;
  protected readonly canPublish = computed(() => hasEnabledAssignment(this.skill().assignments));
  protected readonly hasDraft = computed(() => this.skill().versions.some((v) => v.status === 'draft'));

  protected readonly beforeUpload = (file: NzUploadFile): boolean => {
    this.upload(file as unknown as File);
    return false;
  };

  private upload(file: File): void {
    this.uploading.set(true);
    this.api.importZip(file, this.skill().id).subscribe({
      next: (result) => {
        this.uploading.set(false);
        this.warnings.set(result.warnings);
        this.message.success(result.replacedDraft ? `Đã ghi đè bản nháp v${result.version}.` : `Đã tạo v${result.version} (nháp).`);
        this.changed.emit();
      },
      error: (err: Error) => {
        this.uploading.set(false);
        this.message.error(err.message);
      },
    });
  }

  protected view(version: number): void {
    this.api.version(this.skill().id, version).subscribe({
      next: (c) => this.content.set(c),
      error: (err: Error) => this.message.error(err.message),
    });
  }

  protected compare(from: number, to: number): void {
    this.api.diff(this.skill().id, from, to).subscribe({
      next: (d) => this.diff.set(d),
      error: (err: Error) => this.message.error(err.message),
    });
  }

  protected publish(version: number): void {
    this.api.publish(this.skill().id, version).subscribe({
      next: () => {
        this.message.success(`Đã xuất bản v${version}.`);
        this.changed.emit();
      },
      error: (err: Error) => this.message.error(err.message),
    });
  }

  protected fileNames(c: SkillVersionContent): string[] {
    return Object.keys(c.files).sort();
  }
}
