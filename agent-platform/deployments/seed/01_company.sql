INSERT INTO tenants (id, name, code, plan, status, plan_expires_at, default_currency, timezone, max_sub_tenants,
                     api_requests_per_day, llm_tokens_per_month, storage_gb, feature_flags,
                     short_name, contact_email, website, description, created, is_deleted)
VALUES ('c0000000-0000-0000-0000-000000000001', 'CN MED Group', 'CNMED', 'Enterprise', 'Active', NULL, 'VND', 'Asia/Ho_Chi_Minh', 10,
        100000, 10000000, 200, '{}'::jsonb,
        'CN MED', 'hello@cnmedgroup.com', 'https://cnmedgroup.com',
        'CN MED Group xây dựng và vận hành các thương hiệu thương mại điện tử, dịch vụ tăng trưởng đa kênh và hạ tầng dữ liệu ứng dụng AI.',
        now(), false);

INSERT INTO sub_tenants (id, name, code, status, inherits_from_tenant, short_name, description, created, is_deleted, tenant_id)
VALUES
 ('c0000000-0000-0000-0001-000000000001', 'CN MED Commerce', 'CNMED_COMMERCE', 'Active', true, 'Commerce',
  'Thương hiệu và bán hàng đa kênh: TikTok Shop, Shopee, B2B.', now(), false, 'c0000000-0000-0000-0000-000000000001'),
 ('c0000000-0000-0000-0001-000000000002', 'CN MED Growth', 'CNMED_GROWTH', 'Active', true, 'Growth',
  'Nội dung, quảng cáo, creator affiliate và livestream.', now(), false, 'c0000000-0000-0000-0000-000000000001');

INSERT INTO users (id, email, full_name, role, department_code, external_user_id, auth_provider, is_active, created, is_deleted, tenant_id, sub_tenant_id)
SELECT ('c0000000-0000-0000-0010-0000000000' || u.no)::uuid, u.username || '@cnmed.example', u.full_name, u.role, u.dept, u.username,
       'keycloak', true, now() - u.no::int * interval '1 minute', false, 'c0000000-0000-0000-0000-000000000001',
       CASE u.sub WHEN 1 THEN 'c0000000-0000-0000-0001-000000000001'::uuid WHEN 2 THEN 'c0000000-0000-0000-0001-000000000002'::uuid END
FROM (VALUES
 ('01', 'admin',     'Nguyễn Minh Anh',  'TenantAdmin',       'BOD',                0),
 ('02', 'kinhdoanh', 'Trần Thu Hà',      'DepartmentManager', 'SALES_CS',           1),
 ('03', 'nhanvien',  'Lê Hoàng Nam',     'Member',            'SALES_CS',           1),
 ('04', 'marketing', 'Phạm Khánh Linh',  'DepartmentManager', 'MARKETING',          2),
 ('05', 'kho',       'Vũ Đức Long',      'DepartmentManager', 'WAREHOUSE',          1),
 ('06', 'ketoan',    'Đỗ Thanh Mai',     'Member',            'FINANCE_ACCOUNTING', 1),
 ('07', 'vanhanh',   'Bùi Quang Huy',    'SubTenantAdmin',    'ECOM_OPERATIONS',    1)
) AS u(no, username, full_name, role, dept, sub);

INSERT INTO user_department_memberships (id, user_id, department_code, is_primary, created, is_deleted)
SELECT gen_random_uuid(), ('c0000000-0000-0000-0010-0000000000' || m.no)::uuid, m.dept, false, now(), false
FROM (VALUES ('04', 'SALES_CS'), ('06', 'SALES_CS'), ('06', 'WAREHOUSE'), ('07', 'SALES_CS'), ('07', 'WAREHOUSE')) AS m(no, dept);
