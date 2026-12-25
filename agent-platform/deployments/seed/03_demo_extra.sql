INSERT INTO reports (id, sub_tenant_id, department_code, title, description, period, status, source, content_json, version, created_by_name, created, last_modified, is_deleted, tenant_id)
SELECT ('c0000000-0000-0000-0030-00000000000' || r.n)::uuid, 'c0000000-0000-0000-0001-000000000001', r.dept, r.title, r.des, r.period, r.st, 'manual', r.content::jsonb, 1, r.author,
       now() - r.age, now() - r.age / 2, false, 'c0000000-0000-0000-0000-000000000001'
FROM (VALUES
 (1,'MARKETING','Hiệu quả chiến dịch creator tuần này','Bản nháp tổng hợp hiệu quả KOC đang chạy.','7d','draft','Phạm Khánh Linh', interval '1 day',
  '{"blocks":[{"id":"a1","type":"kpi","title":"Chỉ số tổng quan","items":[{"key":"revenue","label":"GMV từ creator","value":412000000,"change":8.6,"format":"money"},{"key":"roas","label":"ROAS","value":4.35,"change":0.22,"format":"number"}]},{"id":"a2","type":"text","title":"Nhận xét","content":"Nhóm KOC mẹ và bé giữ hiệu quả tốt; đề xuất tăng hàng mẫu cho 3 kênh dẫn đầu."}]}'),
 (2,'SALES_CS','Báo cáo doanh thu tháng','So sánh doanh thu và đơn hàng với tháng trước.','30d','pending','Trần Thu Hà', interval '6 hours',
  '{"blocks":[{"id":"b1","type":"kpi","title":"Chỉ số tổng quan","items":[{"key":"revenue","label":"Doanh thu","value":2380000000,"change":11.2,"format":"money"},{"key":"orders","label":"Đơn hàng","value":9120,"change":9.4,"format":"number"},{"key":"aov","label":"Giá trị đơn TB","value":261000,"change":1.6,"format":"money"}]},{"id":"b2","type":"text","title":"Nhận xét","content":"Tăng trưởng đến từ ca live tối và bộ đôi LilyFresh. Tỷ lệ huỷ giữ ở mức 7%."}]}'),
 (3,'WAREHOUSE','Đối chiếu tồn kho cuối tháng','Chênh lệch kiểm kê hai kho.','30d','rejected','Vũ Đức Long', interval '3 days',
  '{"blocks":[{"id":"c1","type":"text","title":"Nội dung","content":"Kho Hà Nội lệch 14 sản phẩm so với phần mềm; kho TP. Hồ Chí Minh khớp."}]}'),
 (4,'ECOM_OPERATIONS','Tỷ lệ giao đúng hạn','Theo dõi vận hành đơn sàn.','7d','approved','Bùi Quang Huy', interval '5 days',
  '{"blocks":[{"id":"d1","type":"kpi","title":"Chỉ số tổng quan","items":[{"key":"ontime","label":"Giao đúng hạn (%)","value":96.4,"change":1.8,"format":"number"}]},{"id":"d2","type":"text","title":"Đề xuất","content":"Bổ sung 1 nhân sự đóng gói khung 14h–16h vào cuối tuần."}]}')
) AS r(n, dept, title, des, period, st, author, age, content);

INSERT INTO report_shares (id, report_id, from_department_code, to_department_code, status, message, sent_by_name, sent_at_utc, sent_version, reviewed_by_name, reviewed_at_utc, review_note, reject_reason, created, is_deleted, tenant_id)
SELECT gen_random_uuid(), ('c0000000-0000-0000-0030-00000000000' || s.n)::uuid, s.f, s.t, s.st, s.msg, s.by, now() - s.age, 1, s.rv, CASE WHEN s.rv IS NOT NULL THEN now() - s.age / 2 END, s.note, s.reason, now() - s.age, false, 'c0000000-0000-0000-0000-000000000001'
FROM (VALUES
 (2,'SALES_CS','BOD','pending','Nhờ Ban Giám đốc duyệt trước cuộc họp thứ Sáu.','Trần Thu Hà', interval '5 hours', NULL, NULL, NULL),
 (2,'SALES_CS','FINANCE_ACCOUNTING','pending','Nhờ kế toán đối chiếu doanh thu.','Trần Thu Hà', interval '5 hours', NULL, NULL, NULL),
 (3,'WAREHOUSE','FINANCE_ACCOUNTING','rejected','Gửi kế toán đối chiếu.','Vũ Đức Long', interval '2 days','Đỗ Thanh Mai', NULL,'Thiếu biên bản kiểm kê kho Hà Nội, vui lòng bổ sung.'),
 (4,'ECOM_OPERATIONS','BOD','approved','Báo cáo tuần.','Bùi Quang Huy', interval '4 days','Nguyễn Minh Anh','Đồng ý phương án tăng ca.', NULL)
) AS s(n, f, t, st, msg, by, age, rv, note, reason);

INSERT INTO ai_provider_connections (id, label, provider_code, default_model, is_enabled, created, is_deleted, tenant_id)
VALUES ('c0000000-0000-0000-0040-000000000001', 'AI dùng chung toàn công ty (chưa nhập khoá)', 'openai', 'gpt-4o-mini', true, now() - interval '6 days', false, 'c0000000-0000-0000-0000-000000000001');

INSERT INTO audit_logs (id, tenant_id, plane, actor_type, actor_id, actor_name, action, resource_type, resource_id, input_data, result, error_message, occurred_at, created, is_deleted)
SELECT gen_random_uuid(), 'c0000000-0000-0000-0000-000000000001', 'tenant', a.kind, a.actor, a.name, a.act, a.res, a.rid, a.inp::jsonb, a.rs, NULL, now() - a.age, now() - a.age, false
FROM (VALUES
 ('user','admin','Nguyễn Minh Anh','connection.created','connections','c0000000-0000-0000-0020-000000000001','{"name":"Lark Base CN MED (dữ liệu mẫu)"}','success', interval '9 days'),
 ('user','admin','Nguyễn Minh Anh','connection.oauth_connected','connections','c0000000-0000-0000-0020-000000000001','{"connectorType":"lark_base"}','success', interval '9 days' - interval '3 minutes'),
 ('user','admin','Nguyễn Minh Anh','ai.connection.created','ai_provider_connections','c0000000-0000-0000-0040-000000000001','{"providerCode":"openai"}','success', interval '6 days'),
 ('user','vanhanh','Bùi Quang Huy','report.sent','reports','c0000000-0000-0000-0030-000000000004','{"toDepartmentCodes":["BOD"]}','success', interval '4 days'),
 ('user','admin','Nguyễn Minh Anh','report.approved','reports','c0000000-0000-0000-0030-000000000004','{"toDepartmentCode":"BOD"}','success', interval '2 days'),
 ('user','ketoan','Đỗ Thanh Mai','report.rejected','reports','c0000000-0000-0000-0030-000000000003','{"toDepartmentCode":"FINANCE_ACCOUNTING"}','success', interval '1 day'),
 ('user','kinhdoanh','Trần Thu Hà','report.sent','reports','c0000000-0000-0000-0030-000000000002','{"toDepartmentCodes":["BOD","FINANCE_ACCOUNTING"]}','success', interval '5 hours'),
 ('user','admin','Nguyễn Minh Anh','connection.sync_triggered','connections','c0000000-0000-0000-0020-000000000001','{"triggeredBy":"manual"}','success', interval '20 minutes')
) AS a(kind, actor, name, act, res, rid, inp, rs, age);

INSERT INTO dashboard_metric_snapshots (id, sub_tenant_id, period_type, period_start, period_end, revenue, profit, gmv, ad_cost, orders, created, is_deleted, tenant_id)
SELECT gen_random_uuid(), s.id, 'daily', x.d, x.d, round(x.rev), round(x.rev * (0.19 + 0.03 * sin(x.i / 9.0))), round(x.rev * 1.12), round(x.rev * (0.13 + 0.02 * cos(x.i / 7.0))),
       round(x.rev / 262000), now(), false, 'c0000000-0000-0000-0000-000000000001'
FROM (VALUES ('c0000000-0000-0000-0001-000000000001'::uuid, 62000000.0), ('c0000000-0000-0000-0001-000000000002'::uuid, 21000000.0)) s(id, base)
CROSS JOIN LATERAL (SELECT g AS i, (now() AT TIME ZONE 'Asia/Ho_Chi_Minh')::date - g AS d, s.base * (1.2 - g / 400.0) * (1 + 0.14 * sin(g / 5.0)) AS rev FROM generate_series(0, 179) g) x;

INSERT INTO products (id, sub_tenant_id, sku, name, category, gmv, revenue, orders, conversion_rate, profit, trend_pct, created, is_deleted, tenant_id)
SELECT gen_random_uuid(), 'c0000000-0000-0000-0001-000000000001', p.sku, p.name, p.cat, p.rev * 1.12, p.rev, round(p.rev / p.price), p.cr, p.rev * 0.2, p.trend, now(), false, 'c0000000-0000-0000-0000-000000000001'
FROM (VALUES ('LF-200','Bộ đôi muối vệ sinh LilyFresh','Chăm sóc phụ nữ',612000000,329000,0.058,14.0),('HB-L','Bỉm quần Happy Baby size L','Mẹ và bé',488000000,255000,0.049,6.5),
             ('LF-100','Muối vệ sinh phụ nữ LilyFresh 100ml','Chăm sóc phụ nữ',431000000,189000,0.063,9.2),('HB-M','Bỉm quần Happy Baby size M','Mẹ và bé',395000000,245000,0.047,-3.1),
             ('CM-COLL','Collagen CN MED Beauty','Thực phẩm bổ sung',142000000,590000,0.021,-8.4)) p(sku, name, cat, rev, price, cr, trend);
