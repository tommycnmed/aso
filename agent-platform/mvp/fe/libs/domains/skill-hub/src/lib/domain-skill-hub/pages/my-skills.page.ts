import { Component, inject, signal } from '@angular/core';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzModalModule } from 'ng-zorro-antd/modal';
import { NzTableModule } from 'ng-zorro-antd/table';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { MySkill, MySkillContent } from '../models';
import { SkillHubApiService } from '../skill-hub-api.service';

@Component({
  selector: 'fe-my-skills-page',
  standalone: true,
  imports: [NzButtonModule, NzIconModule, NzModalModule, NzTableModule, NzTagModule],
  template: `
    <div class="page-container">
      <div class="page-header"><h2 class="page-title">Skill của tôi</h2></div>
      <p class="hint">
        Khi bạn dùng Claude với kết nối dữ liệu công ty, Claude tự lấy các skill dưới đây (theo phòng ban của bạn) và làm theo.
        Bạn cũng có thể tải .zip để cài thủ công vào Claude; bản tải về không tự cập nhật khi skill đổi.
      </p>

      <nz-table #table [nzData]="skills()" [nzLoading]="loading()" [nzShowPagination]="false">
        <thead><tr><th>Skill</th><th>Mô tả</th><th>Phiên bản</th><th></th></tr></thead>
        <tbody>
          @for (s of table.data; track s.code) {
            <tr>
              <td>
                <strong>{{ s.name }}</strong>
                <div><code>{{ s.code }}</code> @if (s.customized) { <nz-tag nzColor="blue">đã tuỳ biến cho bạn</nz-tag> }</div>
              </td>
              <td class="desc">{{ s.description }}</td>
              <td>v{{ s.version }}</td>
              <td class="actions">
                <a (click)="view(s)">Xem</a>
                <a (click)="download(s)"><span nz-icon nzType="download"></span> .zip</a>
              </td>
            </tr>
          }
        </tbody>
      </nz-table>
      @if (!loading() && !skills().length) {
        <p class="hint">Chưa có skill nào được giao cho bạn. Liên hệ quản trị viên hoặc trưởng phòng.</p>
      }

      <nz-modal
        [nzVisible]="content() !== null"
        [nzTitle]="content()?.name ?? ''"
        [nzFooter]="null"
        nzWidth="760px"
        (nzOnCancel)="content.set(null)"
      >
        <ng-container *nzModalContent>
          @if (content(); as c) {
            @for (m of c.missingParameters; track m) {
              <nz-tag nzColor="red">Thiếu tham số bắt buộc: {{ m }}</nz-tag>
            }
            <pre class="code">{{ c.skillMd }}</pre>
            @if (c.files.length) { <p class="hint">File tham chiếu: {{ c.files.join(', ') }}</p> }
          }
        </ng-container>
      </nz-modal>
    </div>
  `,
  styles: [
    `
      .hint { color: #8c8c8c; max-width: 820px; }
      .desc { max-width: 460px; }
      .actions { white-space: nowrap; }
      .actions > * + * { margin-left: 16px; }
      .code { background: #f5f5f5; padding: 12px; max-height: 480px; overflow: auto; white-space: pre-wrap; border-radius: 4px; }
    `,
  ],
})
export class MySkillsPage {
  private readonly api = inject(SkillHubApiService);
  private readonly message = inject(NzMessageService);

  protected readonly skills = signal<MySkill[]>([]);
  protected readonly loading = signal(false);
  protected readonly content = signal<MySkillContent | null>(null);

  constructor() {
    this.loading.set(true);
    this.api.mine().subscribe({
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

  protected view(s: MySkill): void {
    this.api.mineByCode(s.code).subscribe({
      next: (c) => this.content.set(c),
      error: (err: Error) => this.message.error(err.message),
    });
  }

  protected download(s: MySkill): void {
    this.api.exportMine(s.code).subscribe({
      next: (blob) => {
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = `${s.code}.zip`;
        link.click();
        URL.revokeObjectURL(url);
      },
      error: () => this.message.error('Không tải được skill.'),
    });
  }
}
