import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { formatChange } from '@fe/shared-utils';

@Component({
  selector: 'fe-kpi-card',
  standalone: true,
  imports: [CommonModule, NzIconModule],
  templateUrl: './kpi-card.component.html',
  styleUrl: './kpi-card.component.scss',
})
export class KpiCardComponent {
  @Input() title = '';
  @Input() value = '-';
  @Input() change: number | null | undefined;
  @Input() icon = 'bar-chart';
  @Input() iconColor = '#4f46e5';
  @Input() unit = '';

  protected readonly fmtChange = formatChange;

  protected get isUp(): boolean {
    return (this.change ?? 0) >= 0;
  }
}
