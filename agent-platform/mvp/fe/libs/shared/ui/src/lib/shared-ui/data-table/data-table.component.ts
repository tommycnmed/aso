import { Component, EventEmitter, Input, Output, TemplateRef } from '@angular/core';
import { CommonModule } from '@angular/common';
import { NzTableModule } from 'ng-zorro-antd/table';
import { TranslateModule } from '@ngx-translate/core';
import {
  formatCurrencyVnd,
  formatDate,
  formatDateTime,
  formatNumber,
  formatPercent,
} from '@fe/shared-utils';
import { StatusBadgeComponent } from '../status-badge/status-badge.component';
import { DataTableColumn } from './data-table.column';

export interface DataTableSort {
  sortBy: string;
  sortOrder: 'asc' | 'desc' | null;
}

export interface DataTableSelectionChange {
  rows: Record<string, unknown>[];
  checked: boolean;
}

@Component({
  selector: 'fe-data-table',
  standalone: true,
  imports: [CommonModule, NzTableModule, TranslateModule, StatusBadgeComponent],
  templateUrl: './data-table.component.html',
  styleUrl: './data-table.component.scss',
})
export class DataTableComponent {
  @Input() columns: DataTableColumn[] = [];
  @Input() data: Record<string, unknown>[] = [];
  @Input() loading = false;
  @Input() total = 0;
  @Input() page = 1;
  @Input() pageSize = 10;
  @Input() showPagination = true;
  @Input() rowActions?: TemplateRef<{ $implicit: Record<string, unknown> }>;
  @Input() emptyText = 'Chưa có dữ liệu';
  @Input() actionsWidth = '140px';
  @Input() selectable = false;
  @Input() rowKey = 'id';
  @Input() selectedKeys: string[] = [];

  @Output() readonly pageChange = new EventEmitter<number>();
  @Output() readonly pageSizeChange = new EventEmitter<number>();
  @Output() readonly sortChange = new EventEmitter<DataTableSort>();
  @Output() readonly selectionChange = new EventEmitter<DataTableSelectionChange>();

  protected sortOrderMap: Record<string, 'asc' | 'desc' | null> = {};
  protected readonly sortFn = () => 0;

  protected readonly fmtMoney = formatCurrencyVnd;
  protected readonly fmtNumber = formatNumber;
  protected readonly fmtPercent = formatPercent;
  protected readonly fmtDate = formatDate;
  protected readonly fmtDateTime = formatDateTime;

  protected cellMoney(v: unknown): string {
    return formatCurrencyVnd(v as number);
  }

  protected cellNumber(v: unknown): string {
    return formatNumber(v as number);
  }

  protected cellPercent(v: unknown): string {
    return formatPercent(v as number);
  }

  protected cellDate(v: unknown): string {
    return formatDate(v as string);
  }

  protected cellDateTime(v: unknown): string {
    return formatDateTime(v as string);
  }

  protected cellStatus(v: unknown): string | null | undefined {
    return v as string;
  }

  protected keyOf(row: Record<string, unknown>): string {
    return String(row[this.rowKey]);
  }

  protected isSelected(row: Record<string, unknown>): boolean {
    return this.selectedKeys.includes(this.keyOf(row));
  }

  protected get pageChecked(): boolean {
    return this.data.length > 0 && this.data.every((row) => this.isSelected(row));
  }

  protected get pageIndeterminate(): boolean {
    return !this.pageChecked && this.data.some((row) => this.isSelected(row));
  }

  onRowChecked(row: Record<string, unknown>, checked: boolean): void {
    this.selectionChange.emit({ rows: [row], checked });
  }

  onPageChecked(checked: boolean): void {
    this.selectionChange.emit({ rows: [...this.data], checked });
  }

  onSort(col: DataTableColumn, order: string | null): void {
    const mapped: 'asc' | 'desc' | null =
      order === 'asc' || order === 'desc' ? order : null;
    this.sortOrderMap = { ...this.sortOrderMap, [col.key]: mapped };
    this.sortChange.emit({ sortBy: col.key, sortOrder: mapped });
  }
}
