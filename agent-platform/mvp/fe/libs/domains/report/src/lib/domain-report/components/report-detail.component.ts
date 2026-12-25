import { DatePipe } from '@angular/common';
import { Component, EventEmitter, Input, Output, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzDrawerModule } from 'ng-zorro-antd/drawer';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzModalModule } from 'ng-zorro-antd/modal';
import { NzSpinModule } from 'ng-zorro-antd/spin';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { departmentLabel } from '@fe/core-models';
import { StatusBadgeComponent } from '@fe/shared-ui';
import { ReportApiService } from '../report-api.service';
import {
  REPORT_SOURCE_LABELS,
  Report,
  ReportShare,
  REPORT_STATUS_LABELS,
  reportPeriodLabel,
} from '../models';
import { formatReportValue, kpiItemChange, kpiItemValue } from '../report-blocks';

@Component({
  selector: 'fe-report-detail',
  standalone: true,
  imports: [
    DatePipe,
    FormsModule,
    NzButtonModule,
    NzDrawerModule,
    NzIconModule,
    NzInputModule,
    NzModalModule,
    NzSpinModule,
    NzTagModule,
    StatusBadgeComponent,
  ],
  templateUrl: './report-detail.component.html',
  styleUrl: './report-detail.component.scss',
})
export class ReportDetailComponent {
  private readonly api = inject(ReportApiService);
  private readonly message = inject(NzMessageService);

  private currentId: string | null = null;

  @Input() visible = false;
  @Input() set reportId(value: string | null) {
    if (value === this.currentId) return;
    this.currentId = value;
    if (value) this.load(value);
    else this.report.set(null);
  }
  get reportId(): string | null {
    return this.currentId;
  }

  @Output() readonly visibleChange = new EventEmitter<boolean>();
  @Output() readonly edit = new EventEmitter<Report>();
  @Output() readonly send = new EventEmitter<Report>();
  @Output() readonly reviewed = new EventEmitter<void>();

  protected readonly report = signal<Report | null>(null);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);

  protected approveVisible = false;
  protected approveNote = '';

  protected rejectVisible = false;
  protected rejectReason = '';

  protected readonly departmentLabel = departmentLabel;
  protected readonly periodLabel = reportPeriodLabel;
  protected readonly sourceLabels = REPORT_SOURCE_LABELS;
  protected readonly statusLabels = REPORT_STATUS_LABELS;
  protected readonly formatReportValue = formatReportValue;
  protected readonly kpiItemValue = kpiItemValue;
  protected readonly kpiItemChange = kpiItemChange;

  protected readonly reviewShare = computed<ReportShare | null>(() => {
    const report = this.report();
    if (!report?.reviewableShareId) return null;
    return report.shares.find((s) => s.id === report.reviewableShareId) ?? null;
  });

  reload(): void {
    if (this.currentId) this.load(this.currentId);
  }

  private load(id: string): void {
    this.loading.set(true);
    this.api.getById(id).subscribe({
      next: (report) => {
        this.report.set(report);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.message.error(err instanceof Error ? err.message : 'Không tải được báo cáo.');
      },
    });
  }

  protected close(): void {
    this.visibleChange.emit(false);
  }

  protected onEdit(): void {
    const report = this.report();
    if (report) this.edit.emit(report);
  }

  protected onSend(): void {
    const report = this.report();
    if (report) this.send.emit(report);
  }

  protected openApprove(): void {
    this.approveNote = '';
    this.approveVisible = true;
  }

  protected submitApprove(): void {
    const report = this.report();
    if (!report?.reviewableShareId) return;
    this.saving.set(true);
    this.api.approveShare(report.id, report.reviewableShareId, this.approveNote || null).subscribe({
      next: (updated) => {
        this.saving.set(false);
        this.approveVisible = false;
        this.report.set(updated);
        this.message.success('Đã duyệt báo cáo.');
        this.reviewed.emit();
      },
      error: (err: unknown) => {
        this.saving.set(false);
        this.message.error(err instanceof Error ? err.message : 'Không duyệt được báo cáo.');
      },
    });
  }

  protected openReject(): void {
    this.rejectReason = '';
    this.rejectVisible = true;
  }

  protected submitReject(): void {
    const report = this.report();
    if (!report?.reviewableShareId) return;
    if (!this.rejectReason.trim()) {
      this.message.warning('Nhập lý do từ chối.');
      return;
    }
    this.saving.set(true);
    this.api.rejectShare(report.id, report.reviewableShareId, this.rejectReason.trim()).subscribe({
      next: (updated) => {
        this.saving.set(false);
        this.rejectVisible = false;
        this.report.set(updated);
        this.message.success('Đã từ chối báo cáo — phòng sở hữu cần chỉnh sửa trước khi gửi lại.');
        this.reviewed.emit();
      },
      error: (err: unknown) => {
        this.saving.set(false);
        this.message.error(err instanceof Error ? err.message : 'Không từ chối được báo cáo.');
      },
    });
  }
}
