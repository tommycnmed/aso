import { Component, Input } from '@angular/core';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { TranslateModule } from '@ngx-translate/core';
import { getStatusMeta } from '@fe/shared-utils';

@Component({
  selector: 'fe-status-badge',
  standalone: true,
  imports: [NzTagModule, TranslateModule],
  templateUrl: './status-badge.component.html',
  styleUrl: './status-badge.component.scss',
})
export class StatusBadgeComponent {
  @Input() value: string | null | undefined;

  protected readonly meta = () => getStatusMeta(this.value);
}
