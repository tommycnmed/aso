import { Component, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { NzCheckboxModule } from 'ng-zorro-antd/checkbox';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzModalModule } from 'ng-zorro-antd/modal';
import { DEPARTMENTS } from '@fe/core-models';
import { DataHubApiService } from '../data-hub-api.service';

export interface AssignDepartmentsTarget {
  id: string;
  name: string;
  codes: string[];
}

@Component({
  selector: 'fe-data-hub-assign-departments-modal',
  standalone: true,
  imports: [FormsModule, NzCheckboxModule, NzModalModule],
  templateUrl: './assign-departments-modal.component.html',
  styleUrl: './assign-departments-modal.component.scss',
})
export class AssignDepartmentsModalComponent {
  private readonly hubApi = inject(DataHubApiService);
  private readonly message = inject(NzMessageService);

  readonly target = input<AssignDepartmentsTarget | null>(null);
  readonly closed = output<void>();
  readonly saved = output<void>();

  protected readonly departments = DEPARTMENTS;
  protected readonly codes = signal<string[]>([]);
  protected readonly saving = signal(false);

  constructor() {
    effect(() => {
      const target = this.target();
      if (target) this.codes.set([...target.codes]);
    });
  }

  onCodesChange(codes: string[]): void {
    this.codes.set(codes ?? []);
  }

  save(): void {
    const target = this.target();
    if (!target) return;

    this.saving.set(true);
    this.hubApi.setDatasetDepartments(target.id, this.codes()).subscribe({
      next: () => {
        this.saving.set(false);
        this.message.success('Đã lưu gán phòng ban');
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
