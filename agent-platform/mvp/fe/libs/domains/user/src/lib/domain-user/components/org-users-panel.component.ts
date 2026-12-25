import {
  Component,
  EventEmitter,
  Input,
  OnChanges,
  Output,
  SimpleChanges,
  TemplateRef,
  ViewChild,
  inject,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzModalModule } from 'ng-zorro-antd/modal';
import { NzPopconfirmModule } from 'ng-zorro-antd/popconfirm';
import { NzSelectModule } from 'ng-zorro-antd/select';
import { NzSwitchModule } from 'ng-zorro-antd/switch';
import { AuthService } from '@fe/core-auth';
import { DEPARTMENTS, DepartmentCode, departmentLabel } from '@fe/core-models';
import { DataTableColumn, DataTableComponent } from '@fe/shared-ui';
import { CreatedUser, UserApiService } from '../user-api.service';
import { OrgApiService } from '../org-api.service';
import { OrgScope, User, USER_ROLE_LABELS, UserRole } from '../models';

interface UserRow extends Record<string, unknown> {
  id: string;
  fullName: string;
  username: string;
  email: string;
  roleLabel: string;
  departmentName: string;
  status: string;
}

interface UserForm {
  id: string | null;
  fullName: string;
  username: string;
  email: string;
  role: UserRole;
  departmentCode: DepartmentCode | '';
  subTenantId: string;
  isActive: boolean;
}

@Component({
  selector: 'fe-org-users-panel',
  standalone: true,
  imports: [
    FormsModule,
    NzButtonModule,
    NzIconModule,
    NzInputModule,
    NzModalModule,
    NzPopconfirmModule,
    NzSelectModule,
    NzSwitchModule,
    DataTableComponent,
  ],
  templateUrl: './org-users-panel.component.html',
  styleUrl: './org-users-panel.component.scss',
})
export class OrgUsersPanelComponent implements OnChanges {
  @Input({ required: true }) scope: OrgScope = { type: 'tenant' };
  @Input() scopeName = '';
  @Output() changed = new EventEmitter<void>();

  @ViewChild('actionsTpl') actionsTpl?: TemplateRef<{ $implicit: UserRow }>;

  private readonly api = inject(UserApiService);
  private readonly orgApi = inject(OrgApiService);
  private readonly message = inject(NzMessageService);
  private readonly auth = inject(AuthService);

  protected readonly isTenantAdmin = this.auth.hasRole('tenant_admin');
  protected readonly isSubTenantAdmin = this.auth.hasRole('sub_tenant_admin');
  protected readonly isAdmin = this.isTenantAdmin || this.isSubTenantAdmin;
  protected readonly isDeptManager = !this.isAdmin && this.auth.hasRole('department_manager');

  protected readonly departmentOptions = DEPARTMENTS;
  protected readonly departmentLabel = departmentLabel;

  protected readonly columns: DataTableColumn[] = [
    { key: 'fullName', title: 'Họ tên', width: '180px' },
    { key: 'username', title: 'Tên đăng nhập', width: '160px' },
    { key: 'email', title: 'Email', width: '200px' },
    { key: 'roleLabel', title: 'Vai trò', width: '160px' },
    { key: 'departmentName', title: 'Phòng ban', width: '170px' },
    { key: 'status', title: 'Trạng thái', type: 'status', width: '120px' },
  ];

  protected rows: UserRow[] = [];
  protected loading = false;
  protected total = 0;
  protected page = 1;
  protected pageSize = 10;
  protected search = '';
  protected departmentFilter: DepartmentCode | '' = '';
  protected subTenantFilter = '';

  protected subTenantOptions: { id: string; name: string }[] = [];

  protected showForm = false;
  protected saving = false;
  protected form: UserForm = this.emptyForm();

  protected createdUser: CreatedUser | null = null;
  protected showCreatedUser = false;

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['scope']) {
      this.page = 1;
      this.departmentFilter = '';
      this.subTenantFilter = this.scope.type === 'sub_tenant' ? this.scope.subTenantId ?? '' : '';
      this.loadSubTenants();
      this.load();
    }
  }

  get roleOptions(): { value: UserRole; label: string }[] {
    if (this.isTenantAdmin) {
      const roles: UserRole[] = ['tenant_admin', 'sub_tenant_admin', 'department_manager', 'member'];
      return roles.map((value) => ({ value, label: USER_ROLE_LABELS[value] }));
    }
    if (this.isSubTenantAdmin) {
      return (['sub_tenant_admin', 'department_manager', 'member'] as UserRole[]).map((value) => ({
        value,
        label: USER_ROLE_LABELS[value],
      }));
    }
    return (['department_manager', 'member'] as UserRole[]).map((value) => ({
      value,
      label: USER_ROLE_LABELS[value],
    }));
  }

  loadSubTenants(): void {
    if (!this.isTenantAdmin) return;
    this.orgApi.listSubTenants({ pageSize: 100 }).subscribe({
      next: (res) => (this.subTenantOptions = res.items.map((s) => ({ id: s.id, name: s.name }))),
      error: () => (this.subTenantOptions = []),
    });
  }

  load(): void {
    this.loading = true;
    this.api
      .listUsers({
        pageNumber: this.page,
        pageSize: this.pageSize,
        search: this.search || undefined,
        departmentCode: this.effectiveDepartmentCode(),
        subTenantId: this.effectiveSubTenantId(),
      })
      .subscribe({
        next: (res) => {
          this.users = res.items;
          this.rows = res.items.map((item) => this.toRow(item));
          this.total = res.total;
          this.loading = false;
        },
        error: (err: unknown) => {
          this.loading = false;
          this.message.error(this.describe(err, 'Không tải được danh sách người dùng'));
        },
      });
  }

  onPage(page: number): void {
    this.page = page;
    this.load();
  }

  onPageSize(pageSize: number): void {
    this.pageSize = pageSize;
    this.page = 1;
    this.load();
  }

  onFilterChange(): void {
    this.page = 1;
    this.load();
  }

  openCreate(): void {
    this.form = this.emptyForm();
    this.form.subTenantId = this.scope.type === 'sub_tenant' ? this.scope.subTenantId ?? '' : '';
    this.form.departmentCode =
      this.scope.type === 'department' ? (this.scope.departmentCode as DepartmentCode) ?? '' : '';
    if (this.isDeptManager) {
      this.form.departmentCode = (this.auth.localProfile()?.departmentCode as DepartmentCode) ?? '';
    }
    this.showForm = true;
  }

  openEdit(row: UserRow): void {
    const user = this.findUser(row.id);
    if (!user) return;

    this.form = {
      id: user.id,
      fullName: user.fullName,
      username: user.username ?? '',
      email: user.email,
      role: user.role,
      departmentCode: (user.departmentCode as DepartmentCode) ?? '',
      subTenantId: user.subTenantId ?? '',
      isActive: user.status === 'active',
    };
    this.showForm = true;
  }

  save(): void {
    if (!this.form.fullName.trim() || !this.form.email.trim()) {
      this.message.warning('Nhập họ tên và email');
      return;
    }

    this.saving = true;
    if (this.form.id) {
      this.api
        .updateUser(this.form.id, {
          fullName: this.form.fullName,
          email: this.form.email,
          role: this.form.role,
          departmentCode: this.form.departmentCode || null,
          subTenantId: this.form.subTenantId || null,
          isActive: this.form.isActive,
        })
        .subscribe({
          next: () => {
            this.saving = false;
            this.showForm = false;
            this.message.success('Đã cập nhật người dùng');
            this.load();
            this.changed.emit();
          },
          error: (err: unknown) => {
            this.saving = false;
            this.message.error(this.describe(err, 'Không cập nhật được người dùng'));
          },
        });
      return;
    }

    this.api
      .createUser({
        username: this.form.username || undefined,
        fullName: this.form.fullName,
        email: this.form.email,
        role: this.form.role,
        departmentCode: this.form.departmentCode || undefined,
        subTenantId: this.form.subTenantId || undefined,
      })
      .subscribe({
        next: (created) => {
          this.saving = false;
          this.showForm = false;
          this.createdUser = created;
          this.showCreatedUser = true;
          this.load();
          this.changed.emit();
        },
        error: (err: unknown) => {
          this.saving = false;
          this.message.error(this.describe(err, 'Không tạo được người dùng'));
        },
      });
  }

  toggleActive(row: UserRow): void {
    const user = this.findUser(row.id);
    if (!user) return;

    const nextActive = user.status !== 'active';
    this.api
      .updateUser(user.id, {
        fullName: user.fullName,
        email: user.email,
        role: user.role,
        departmentCode: user.departmentCode ?? null,
        subTenantId: user.subTenantId ?? null,
        isActive: nextActive,
      })
      .subscribe({
        next: () => {
          this.message.success(nextActive ? 'Đã mở khoá người dùng' : 'Đã khoá người dùng');
          this.load();
        },
        error: (err: unknown) =>
          this.message.error(this.describe(err, 'Không đổi được trạng thái người dùng')),
      });
  }

  remove(row: UserRow): void {
    this.api.deleteUser(row.id).subscribe({
      next: () => {
        this.message.success('Đã xóa người dùng');
        this.load();
        this.changed.emit();
      },
      error: (err: unknown) => this.message.error(this.describe(err, 'Không xoá được người dùng')),
    });
  }

  copyTemporaryPassword(): void {
    const password = this.createdUser?.temporaryPassword;
    if (!password) return;
    navigator.clipboard?.writeText(password).then(
      () => this.message.success('Đã copy mật khẩu tạm'),
      () => this.message.warning('Không copy được — vui lòng chọn và copy thủ công'),
    );
  }

  private effectiveDepartmentCode(): string | undefined {
    if (this.scope.type === 'department') return this.scope.departmentCode ?? undefined;
    return this.departmentFilter || undefined;
  }

  private effectiveSubTenantId(): string | undefined {
    if (this.scope.type === 'sub_tenant') return this.scope.subTenantId ?? undefined;
    if (this.scope.type === 'department') return this.scope.subTenantId ?? undefined;
    return this.subTenantFilter || undefined;
  }

  private findUser(id: string): User | undefined {
    return this.users.find((u) => u.id === id);
  }

  private users: User[] = [];
  private toRow(user: User): UserRow {
    return {
      id: user.id,
      fullName: user.fullName,
      username: user.username ?? user.email,
      email: user.email,
      roleLabel: USER_ROLE_LABELS[user.role],
      departmentName: departmentLabel(user.departmentCode),
      status: user.status,
    };
  }

  private emptyForm(): UserForm {
    return {
      id: null,
      fullName: '',
      username: '',
      email: '',
      role: 'member',
      departmentCode: '',
      subTenantId: '',
      isActive: true,
    };
  }

  private describe(err: unknown, fallback: string): string {
    return err instanceof Error ? err.message : fallback;
  }
}
