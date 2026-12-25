import { Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzPopconfirmModule } from 'ng-zorro-antd/popconfirm';
import { NzTabsModule } from 'ng-zorro-antd/tabs';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { AssignmentsTabComponent } from '../components/assignments-tab.component';
import { CustomizationsTabComponent } from '../components/customizations-tab.component';
import { PreviewTabComponent } from '../components/preview-tab.component';
import { VersionsTabComponent } from '../components/versions-tab.component';
import { ASSIGN_BEFORE_PUBLISH_HINT, SKILL_STATUS_LABEL, SkillDetail, hasEnabledAssignment, skillStatusColor } from '../models';
import { SkillHubApiService } from '../skill-hub-api.service';

@Component({
  selector: 'fe-skill-detail-page',
  standalone: true,
  imports: [
    NzButtonModule, NzIconModule, NzPopconfirmModule, NzTabsModule, NzTagModule,
    VersionsTabComponent, AssignmentsTabComponent, CustomizationsTabComponent, PreviewTabComponent,
  ],
  template: `
    <div class="page-container">
      @if (skill(); as s) {
        <div class="page-header">
          <div>
            <a (click)="back()"><span nz-icon nzType="arrow-left"></span> Skill AI</a>
            <h2 class="page-title">
              {{ s.name }}
              <nz-tag [nzColor]="color(s)">{{ label(s) }}</nz-tag>
            </h2>
            <div class="desc"><code>{{ s.code }}</code> — {{ s.description }}</div>
          </div>
          <div class="actions">
            @if (s.status === 'published') {
              <button nz-button nz-popconfirm nzPopconfirmTitle="Tắt skill? Người dùng sẽ không nhận skill này nữa (bật lại được)." (nzOnConfirm)="setStatus('archived')">
                <span nz-icon nzType="pause-circle"></span> Tắt
              </button>
            } @else {
              @if (s.publishedVersion) {
                <button nz-button nzType="primary" [disabled]="!canEnable(s)" [title]="canEnable(s) ? '' : assignHint" (click)="setStatus('published')">
                  Bật lại
                </button>
              }
              <button nz-button nzDanger nz-popconfirm
                nzPopconfirmTitle="Xoá skill cùng mọi phiên bản, gán và tuỳ biến? Không hoàn tác được."
                nzOkText="Xoá" [nzOkButtonProps]="dangerOk" (nzOnConfirm)="remove()">
                <span nz-icon nzType="delete"></span> Xoá
              </button>
            }
          </div>
        </div>

        <nz-tabs>
          <nz-tab nzTitle="Phiên bản">
            <fe-skill-versions-tab [skill]="s" (changed)="reload()"></fe-skill-versions-tab>
          </nz-tab>
          <nz-tab nzTitle="Gán skill">
            <fe-skill-assignments-tab [skill]="s" (changed)="reload()"></fe-skill-assignments-tab>
          </nz-tab>
          <nz-tab [nzTitle]="'Tuỳ biến' + (s.pendingCustomizations ? ' (' + s.pendingCustomizations + ' chờ duyệt)' : '')">
            <fe-skill-customizations-tab [skill]="s" (changed)="reload()"></fe-skill-customizations-tab>
          </nz-tab>
          <nz-tab nzTitle="Xem trước">
            <fe-skill-preview-tab [skill]="s"></fe-skill-preview-tab>
          </nz-tab>
        </nz-tabs>
      }
    </div>
  `,
  styles: [
    `
      .page-header { display: flex; justify-content: space-between; align-items: flex-start; }
      .desc { color: #8c8c8c; max-width: 760px; }
      .actions { display: flex; gap: 8px; }
    `,
  ],
})
export class SkillDetailPage {
  private readonly api = inject(SkillHubApiService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly message = inject(NzMessageService);

  protected readonly skill = signal<SkillDetail | null>(null);
  private readonly id = this.route.snapshot.paramMap.get('id') ?? '';

  constructor() {
    this.reload();
  }

  protected reload(): void {
    this.api.detail(this.id).subscribe({
      next: (detail) => this.skill.set(detail),
      error: (err: Error) => this.message.error(err.message),
    });
  }

  protected setStatus(status: 'published' | 'archived'): void {
    this.api.setStatus(this.id, status).subscribe({
      next: (detail) => {
        this.skill.set(detail);
        this.message.success(status === 'published' ? 'Đã bật skill.' : 'Đã tắt skill.');
      },
      error: (err: Error) => this.message.error(err.message),
    });
  }

  protected remove(): void {
    this.api.remove(this.id).subscribe({
      next: () => {
        this.message.success('Đã xoá skill.');
        this.back();
      },
      error: (err: Error) => this.message.error(err.message),
    });
  }

  protected back(): void {
    this.router.navigate(['/skills']);
  }

  protected readonly assignHint = ASSIGN_BEFORE_PUBLISH_HINT;
  protected readonly dangerOk = { nzDanger: true };

  protected canEnable(s: SkillDetail): boolean {
    return hasEnabledAssignment(s.assignments);
  }

  protected label(s: SkillDetail): string {
    return SKILL_STATUS_LABEL[s.status];
  }

  protected color(s: SkillDetail): string {
    return skillStatusColor(s.status);
  }
}
