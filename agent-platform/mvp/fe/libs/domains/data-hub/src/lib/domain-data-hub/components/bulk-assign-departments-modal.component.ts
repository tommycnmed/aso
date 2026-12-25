import { Component, computed, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { NzCheckboxModule } from 'ng-zorro-antd/checkbox';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzModalModule } from 'ng-zorro-antd/modal';
import { NzRadioModule } from 'ng-zorro-antd/radio';
import { DEPARTMENTS } from '@fe/core-models';
import { DataHubApiService } from '../data-hub-api.service';
import { BulkAssignMode } from '../models';

export interface BulkAssignTarget {
  datasets: { id: string; name: string }[];
}

const MODE_HINTS: Record<BulkAssignMode, string> = {
  add: 'Thêm các phòng ban đã chọn, giữ nguyên phòng ban đang gán của từng dataset.',
  remove: 'Gỡ các phòng ban đã chọn khỏi từng dataset, giữ các phòng ban khác.',
  replace: 'Thay toàn bộ phòng ban của từng dataset bằng danh sách đã chọn (bỏ chọn hết = bỏ gán hết).',
};

@Component({
  selector: 'fe-data-hub-bulk-assign-departments-modal',
  standalone: true,
  imports: [FormsModule, NzCheckboxModule, NzModalModule, NzRadioModule],
  templateUrl: './bulk-assign-departments-modal.component.html',
  styleUrl: './bulk-assign-departments-modal.component.scss',
})
export class BulkAssignDepartmentsModalComponent {
  private readonly hubApi = inject(DataHubApiService);
  private readonly message = inject(NzMessageService);

  readonly target = input<BulkAssignTarget | null>(null);
  readonly closed = output<void>();
  readonly saved = output<void>();

  protected readonly departments = DEPARTMENTS;
  protected readonly codes = signal<string[]>([]);
  protected readonly mode = signal<BulkAssignMode>('add');
  protected readonly saving = signal(false);

  protected readonly modeHint = computed(() => MODE_HINTS[this.mode()]);

  protected readonly preview = computed(() => {
    const datasets = this.target()?.datasets ?? [];
    const names = datasets.slice(0, 5).map((d) => d.name).join(', ');
    return datasets.length > 5 ? `${names} và ${datasets.length - 5} dataset khác` : names;
  });

  protected readonly canSave = computed(
    () => this.mode() === 'replace' || this.codes().length > 0,
  );

  constructor() {
    effect(() => {
      if (this.target()) {
        this.codes.set([]);
        this.mode.set('add');
      }
    });
  }

  onCodesChange(codes: string[]): void {
    this.codes.set(codes ?? []);
  }

  onModeChange(mode: BulkAssignMode): void {
    this.mode.set(mode);
  }

  save(): void {
    const target = this.target();
    if (!target || !this.canSave()) return;

    this.saving.set(true);
    this.hubApi
      .bulkSetDatasetDepartments(
        target.datasets.map((d) => d.id),
        this.codes(),
        this.mode(),
      )
      .subscribe({
        next: (res) => {
          this.saving.set(false);
          this.message.success(
            `Đã cập nhật ${res.datasets} dataset (thêm ${res.added}, gỡ ${res.removed} lượt gán)`,
          );
          this.saved.emit();
          this.closed.emit();
        },
        error: (err) => {
          this.saving.set(false);
          this.message.error(
            err instanceof Error && err.message ? err.message : 'Thao tác thất bại.',
          );
        },
      });
  }
}
