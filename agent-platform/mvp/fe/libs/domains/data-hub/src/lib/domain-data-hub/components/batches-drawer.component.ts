import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzDrawerModule } from 'ng-zorro-antd/drawer';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzPopconfirmModule } from 'ng-zorro-antd/popconfirm';
import { NzTableModule } from 'ng-zorro-antd/table';
import { AuthService } from '@fe/core-auth';
import { formatDateTime, formatNumber } from '@fe/shared-utils';
import { DataHubApiService } from '../data-hub-api.service';
import { RawIngestBatch } from '../models';
import { RecordsDrawerComponent, RecordsDrawerTarget } from './records-drawer.component';

export interface BatchesDrawerTarget {
  id: string;
  name: string;
}

@Component({
  selector: 'fe-data-hub-batches-drawer',
  standalone: true,
  imports: [
    NzButtonModule,
    NzDrawerModule,
    NzIconModule,
    NzPopconfirmModule,
    NzTableModule,
    RecordsDrawerComponent,
  ],
  templateUrl: './batches-drawer.component.html',
  styleUrl: './batches-drawer.component.scss',
})
export class BatchesDrawerComponent {
  private readonly hubApi = inject(DataHubApiService);
  private readonly auth = inject(AuthService);
  private readonly message = inject(NzMessageService);

  readonly target = input<BatchesDrawerTarget | null>(null);
  readonly closed = output<void>();
  readonly changed = output<void>();

  protected readonly canDelete = this.auth.hasRole('tenant_admin');

  protected readonly batches = signal<RawIngestBatch[]>([]);
  protected readonly loading = signal(false);
  protected readonly total = signal(0);
  protected readonly page = signal(1);
  protected readonly pageSize = signal(10);
  protected readonly deletingId = signal<string | null>(null);

  protected readonly recordsTarget = signal<RecordsDrawerTarget | null>(null);

  protected readonly title = computed(() => {
    const target = this.target();
    return target ? `Quản lý lô — ${target.name}` : 'Quản lý lô';
  });

  protected readonly fmtDateTime = formatDateTime;
  protected readonly fmtNumber = formatNumber;

  private currentTargetId = '';

  constructor() {
    effect(() => {
      const target = this.target();
      if (!target) return;

      if (target.id !== this.currentTargetId) {
        this.currentTargetId = target.id;
        this.page.set(1);
      }
      untracked(() => this.load());
    });
  }

  onPage(page: number): void {
    this.page.set(page);
    this.load();
  }

  openRecords(batch: RawIngestBatch): void {
    const target = this.target();
    if (!target) return;
    this.recordsTarget.set({
      id: target.id,
      name: target.name,
      batch: { id: batch.id, version: batch.version },
    });
  }

  deleteBatch(batch: RawIngestBatch): void {
    const target = this.target();
    if (!target || !this.canDelete) return;

    this.deletingId.set(batch.id);
    this.hubApi.deleteBatch(target.id, batch.id).subscribe({
      next: (res) => {
        this.deletingId.set(null);
        this.message.success(`Đã xóa lô v${res.version} (${res.deleted} bản ghi)`);
        if (this.batches().length === 1 && this.page() > 1) this.page.update((p) => p - 1);
        this.load();
        this.changed.emit();
      },
      error: (err) => {
        this.deletingId.set(null);
        this.message.error(err instanceof Error && err.message ? err.message : 'Xóa lô thất bại.');
      },
    });
  }

  onRecordsChanged(): void {
    this.load();
    this.changed.emit();
  }

  private load(): void {
    const target = this.target();
    if (!target) return;

    this.loading.set(true);
    this.hubApi
      .listBatches(target.id, { pageNumber: this.page(), pageSize: this.pageSize() })
      .subscribe({
        next: (res) => {
          if (this.target()?.id !== target.id) return;
          this.batches.set(res.items);
          this.total.set(res.total);
          this.loading.set(false);
        },
        error: () => this.loading.set(false),
      });
  }
}
