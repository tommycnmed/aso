import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Subject, debounceTime, distinctUntilChanged } from 'rxjs';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzDrawerModule } from 'ng-zorro-antd/drawer';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzPopconfirmModule } from 'ng-zorro-antd/popconfirm';
import { NzTableModule } from 'ng-zorro-antd/table';
import { AuthService } from '@fe/core-auth';
import { formatDateTime } from '@fe/shared-utils';
import { DataHubApiService } from '../data-hub-api.service';
import { DatasetRecord } from '../models';

export interface RecordsDrawerTarget {
  id: string;
  name: string;
  batch?: { id: string; version: number };
}

@Component({
  selector: 'fe-data-hub-records-drawer',
  standalone: true,
  imports: [
    FormsModule,
    NzButtonModule,
    NzDrawerModule,
    NzIconModule,
    NzInputModule,
    NzPopconfirmModule,
    NzTableModule,
  ],
  templateUrl: './records-drawer.component.html',
  styleUrl: './records-drawer.component.scss',
})
export class RecordsDrawerComponent {
  private readonly hubApi = inject(DataHubApiService);
  private readonly auth = inject(AuthService);
  private readonly message = inject(NzMessageService);

  readonly target = input<RecordsDrawerTarget | null>(null);
  readonly closed = output<void>();
  readonly changed = output<void>();

  protected readonly records = signal<DatasetRecord[]>([]);
  protected readonly loading = signal(false);
  protected readonly total = signal(0);
  protected readonly page = signal(1);
  protected readonly pageSize = signal(10);
  protected readonly search = signal('');
  protected readonly deletingId = signal<string | null>(null);

  protected readonly canDelete = computed(
    () => !!this.target()?.batch && this.auth.hasRole('tenant_admin'),
  );

  protected readonly showBatchColumn = computed(
    () => !this.target()?.batch && this.records().some((record) => record.batchVersion != null),
  );

  protected readonly title = computed(() => {
    const target = this.target();
    if (!target) return 'Dữ liệu thô';
    return target.batch
      ? `Dữ liệu thô — ${target.name} · Lô v${target.batch.version}`
      : `Dữ liệu thô — ${target.name}`;
  });

  protected readonly fmtDateTime = formatDateTime;

  private readonly searchInput$ = new Subject<string>();
  private currentTargetKey = '';

  constructor() {
    this.searchInput$.pipe(debounceTime(300), distinctUntilChanged()).subscribe((term) => {
      this.search.set(term);
      this.page.set(1);
      this.load();
    });

    effect(() => {
      const target = this.target();
      if (!target) return;

      const key = `${target.id}:${target.batch?.id ?? ''}`;
      if (key !== this.currentTargetKey) {
        this.currentTargetKey = key;
        this.search.set('');
        this.page.set(1);
      }
      untracked(() => this.load());
    });
  }

  onSearch(value: string): void {
    this.searchInput$.next(value?.trim() ?? '');
  }

  onPage(page: number): void {
    this.page.set(page);
    this.load();
  }

  recordJson(record: DatasetRecord): string {
    return JSON.stringify(record.payload, null, 2);
  }

  deleteRecord(record: DatasetRecord): void {
    const target = this.target();
    if (!target?.batch || !this.canDelete()) return;

    this.deletingId.set(record.id);
    this.hubApi.deleteBatchRecord(target.id, target.batch.id, record.id).subscribe({
      next: () => {
        this.deletingId.set(null);
        this.message.success(`Đã xóa bản ghi ${record.externalId}`);
        if (this.records().length === 1 && this.page() > 1) this.page.update((p) => p - 1);
        this.load();
        this.changed.emit();
      },
      error: (err) => {
        this.deletingId.set(null);
        this.message.error(
          err instanceof Error && err.message ? err.message : 'Xóa bản ghi thất bại.',
        );
      },
    });
  }

  private load(): void {
    const target = this.target();
    if (!target) return;

    this.loading.set(true);
    this.hubApi
      .listRecords(target.id, {
        pageNumber: this.page(),
        pageSize: this.pageSize(),
        search: this.search(),
        batchId: target.batch?.id,
      })
      .subscribe({
        next: (res) => {
          const current = this.target();
          if (current?.id !== target.id || current?.batch?.id !== target.batch?.id) return;
          this.records.set(res.items);
          this.total.set(res.total);
          this.loading.set(false);
        },
        error: () => this.loading.set(false),
      });
  }
}
