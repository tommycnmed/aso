INSERT INTO sk_skills (id, code, name, description, status, created, is_deleted, tenant_id)
VALUES ('c0000000-0000-0000-0050-000000000001', 'bao-cao-doanh-thu-tuan', 'Báo cáo doanh thu tuần',
        'Lập báo cáo doanh thu tuần này so với tuần trước từ Kho dữ liệu.', 'published', now(), false, 'c0000000-0000-0000-0000-000000000001');
INSERT INTO sk_skill_versions (id, skill_id, version, status, skill_md, files_json, parameters_json, checksum, changelog, published_at, created, is_deleted, tenant_id)
VALUES ('c0000000-0000-0000-0050-000000000002', 'c0000000-0000-0000-0050-000000000001', 1, 'published', :'md',
        jsonb_build_object('references/mau-bao-cao.md', :'ref_template', 'references/nguon-du-lieu.md', :'ref_source'), :'params'::jsonb,
        encode(sha256(convert_to(:'md', 'UTF8')), 'hex'), 'Bản đầu tiên', now(), now(), false, 'c0000000-0000-0000-0000-000000000001');
INSERT INTO sk_skill_assignments (id, skill_id, target_type, target_value, enabled, created, is_deleted, tenant_id)
SELECT gen_random_uuid(), 'c0000000-0000-0000-0050-000000000001', 'department', d, true, now(), false, 'c0000000-0000-0000-0000-000000000001'
FROM unnest(ARRAY['SALES_CS', 'BOD']) d;
