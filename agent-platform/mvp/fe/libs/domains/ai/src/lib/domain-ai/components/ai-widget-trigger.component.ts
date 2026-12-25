import { Component, input } from '@angular/core';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzPopoverModule } from 'ng-zorro-antd/popover';
import { AiChatPanelComponent } from './ai-chat-panel.component';
import { WidgetSnapshot } from '../models';

@Component({
  selector: 'fe-ai-widget-trigger',
  standalone: true,
  imports: [NzButtonModule, NzIconModule, NzPopoverModule, AiChatPanelComponent],
  templateUrl: './ai-widget-trigger.component.html',
  styleUrl: './ai-widget-trigger.component.scss',
})
export class AiWidgetTriggerComponent {
  readonly title = input('');

  readonly contextKey = input.required<string>();

  readonly snapshot = input<WidgetSnapshot | null>(null);

  readonly period = input<string>('30d');
  readonly subTenantId = input<string | null>(null);
  readonly departmentCode = input<string | null>(null);
}
