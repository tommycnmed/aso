import { Component, input, signal } from '@angular/core';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzDrawerModule } from 'ng-zorro-antd/drawer';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { AiChatPanelComponent } from './ai-chat-panel.component';
import { WidgetSnapshot } from '../models';

@Component({
  selector: 'fe-ai-dashboard-chat',
  standalone: true,
  imports: [NzButtonModule, NzDrawerModule, NzIconModule, AiChatPanelComponent],
  templateUrl: './ai-dashboard-chat.component.html',
  styleUrl: './ai-dashboard-chat.component.scss',
})
export class AiDashboardChatComponent {
  readonly title = input('Toàn bộ dashboard');

  readonly snapshot = input<WidgetSnapshot | null>(null);

  readonly period = input<string>('30d');
  readonly subTenantId = input<string | null>(null);
  readonly departmentCode = input<string | null>(null);

  protected readonly open = signal(false);

  protected readonly bodyStyle: Record<string, string> = {
    padding: '10px 14px 14px',
    display: 'flex',
    flexDirection: 'column',
    overflow: 'hidden',
  };
}
