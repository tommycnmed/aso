import { Component, inject, Input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzSelectModule } from 'ng-zorro-antd/select';
import { TranslateModule } from '@ngx-translate/core';
import { SubTenantOption, TenantContextService } from '@fe/core-tenant';

@Component({
  selector: 'fe-scope-selector',
  standalone: true,
  imports: [FormsModule, NzSelectModule, NzIconModule, TranslateModule],
  templateUrl: './scope-selector.component.html',
  styleUrl: './scope-selector.component.scss',
})
export class ScopeSelectorComponent {
  protected readonly context = inject(TenantContextService);

  @Input() subTenants: SubTenantOption[] = [];
  @Input() showAllOption = true;

  protected readonly value = signal<string | null>(null);

  constructor() {
    this.value.set(this.context.activeSubTenantId());
  }

  onChange(id: string): void {
    if (!id) return;
    this.value.set(id);
    this.context.switchSubTenant(id);
  }

  refreshFromContext(): void {
    this.value.set(this.context.activeSubTenantId());
  }
}
