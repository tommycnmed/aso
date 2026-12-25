import { registerMockEndpoint, MockHttpError } from '@fe/core-http';
import type { AuthUser, LoginResponse } from './auth.service';

export const AUTH_MOCK_USERS: AuthUser[] = [
  {
    id: 'u-admin',
    email: 'admin@cnmed.example',
    name: 'Nguyễn Văn Admin',
    role: 'tenant_admin',
    plane: 'tenant',
    tenantId: 'tenant-cn',
    subTenantId: 'sub-cn-a',
  },
  {
    id: 'u-sub',
    email: 'sub@cnmed.example',
    name: 'Trần Thị Sub',
    role: 'sub_tenant_admin',
    plane: 'tenant',
    tenantId: 'tenant-cn',
    subTenantId: 'sub-cn-b',
  },
  {
    id: 'u-manager',
    email: 'manager@cnmed.example',
    name: 'Lê Văn Manager',
    role: 'department_manager',
    plane: 'tenant',
    tenantId: 'tenant-cn',
    subTenantId: 'sub-cn-a',
    departmentCode: 'MARKETING',
  },
  {
    id: 'u-member',
    email: 'member@cnmed.example',
    name: 'Phạm Thị Member',
    role: 'member',
    plane: 'tenant',
    tenantId: 'tenant-cn',
    subTenantId: 'sub-cn-a',
    departmentCode: 'SALES_CS',
  },
];

let registered = false;

export function registerAuthMockApi(): void {
  if (registered) return;
  registered = true;

  registerMockEndpoint('POST', '/api/auth/login', (req) => {
    const { email, password, plane } = req.body as {
      email: string;
      password: string;
      plane: string;
    };
    const user = AUTH_MOCK_USERS.find(
      (u) =>
        u.email.toLowerCase() === email?.toLowerCase() &&
        password === 'demo123' &&
        u.plane === plane,
    );
    if (!user) {
      throw new MockHttpError('Email hoặc mật khẩu không đúng', 401, 'UNAUTHORIZED');
    }
    const response: LoginResponse = {
      token: `mock-token-${user.id}-${Date.now()}`,
      user,
    };
    return response;
  });

  registerMockEndpoint('POST', '/api/auth/logout', () => ({}));
}
