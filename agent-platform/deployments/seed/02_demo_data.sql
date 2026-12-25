CREATE FUNCTION pg_temp.tid() RETURNS text LANGUAGE sql IMMUTABLE AS $$ SELECT 'c0000000-0000-0000-0000-000000000001' $$;
CREATE FUNCTION pg_temp.today() RETURNS date LANGUAGE sql STABLE AS $$ SELECT (now() AT TIME ZONE 'Asia/Ho_Chi_Minh')::date $$;
CREATE FUNCTION pg_temp.r(k text) RETURNS numeric LANGUAGE sql IMMUTABLE AS
 $$ SELECT ((('x' || substr(md5(k), 1, 7))::bit(28)::int)::numeric / 268435456) $$;
CREATE FUNCTION pg_temp.n(lo numeric, hi numeric, k text) RETURNS int LANGUAGE sql IMMUTABLE AS
 $$ SELECT floor(lo + (hi - lo + 1) * pg_temp.r(k))::int $$;
CREATE FUNCTION pg_temp.p(a text[], k text) RETURNS text LANGUAGE sql IMMUTABLE AS
 $$ SELECT a[1 + floor(array_length(a, 1) * pg_temp.r(k))::int] $$;
CREATE FUNCTION pg_temp.ms(d date) RETURNS bigint LANGUAGE sql IMMUTABLE AS
 $$ SELECT (extract(epoch FROM d::timestamp AT TIME ZONE 'Asia/Ho_Chi_Minh') * 1000)::bigint $$;
CREATE FUNCTION pg_temp.sec(d date, h numeric) RETURNS bigint LANGUAGE sql IMMUTABLE AS
 $$ SELECT (extract(epoch FROM d::timestamp AT TIME ZONE 'Asia/Ho_Chi_Minh') + h * 3600)::bigint $$;
CREATE FUNCTION pg_temp.who(name text) RETURNS jsonb LANGUAGE sql IMMUTABLE AS
 $$ SELECT jsonb_build_array(jsonb_build_object('id', 'ou_' || substr(md5(name), 1, 10), 'name', name, 'en_name', name, 'email', '')) $$;
CREATE FUNCTION pg_temp.url(t text) RETURNS jsonb LANGUAGE sql IMMUTABLE AS
 $$ SELECT jsonb_build_object('link', 'https://example.com/' || t, 'text', 'Mở') $$;
CREATE FUNCTION pg_temp.vnd(a numeric) RETURNS jsonb LANGUAGE sql IMMUTABLE AS
 $$ SELECT jsonb_build_object('amount', round(a)::text, 'currency', 'VND') $$;
CREATE FUNCTION pg_temp.k(a numeric) RETURNS bigint LANGUAGE sql IMMUTABLE AS $$ SELECT (round(a / 1000) * 1000)::bigint $$;
CREATE FUNCTION pg_temp.f(d date) RETURNS numeric LANGUAGE sql STABLE AS $$
 SELECT (1 + 0.35 * (1 - (pg_temp.today() - d) / 150.0))
      * CASE WHEN extract(isodow FROM d) >= 6 THEN 1.25 ELSE 1 END
      * CASE WHEN extract(day FROM d) = extract(month FROM d) THEN 2.2 WHEN extract(day FROM d) IN (15, 25) THEN 1.4 ELSE 1 END $$;

CREATE TEMP TABLE nv (i int, name text) ON COMMIT DROP;
INSERT INTO nv VALUES (1,'Trần Thu Hà'),(2,'Lê Hoàng Nam'),(3,'Ngô Bảo Trân'),(4,'Đặng Quốc Việt'),(5,'Hoàng Yến Nhi');
CREATE TEMP TABLE hosts (i int, name text) ON COMMIT DROP;
INSERT INTO hosts VALUES (1,'Mai Phương'),(2,'Thảo Vy'),(3,'Gia Hân'),(4,'Quang Minh');
CREATE TEMP TABLE sp (i int, sku text, name text, brand text, grp text, spec text, price numeric, w numeric) ON COMMIT DROP;
INSERT INTO sp VALUES
 (1,'LF-100','Muối vệ sinh phụ nữ LilyFresh 100ml','LilyFresh','Chăm sóc phụ nữ','Chai 100ml',189000,5),
 (2,'LF-200','Bộ đôi muối vệ sinh LilyFresh','LilyFresh','Chăm sóc phụ nữ','2 chai x 100ml',329000,4),
 (3,'LF-GEL','Gel dưỡng ẩm LilyFresh','LilyFresh','Chăm sóc phụ nữ','Tuýp 50ml',159000,2),
 (4,'LF-WIPE','Khăn ướt vệ sinh LilyFresh','LilyFresh','Chăm sóc phụ nữ','Gói 30 tờ',59000,3),
 (5,'HB-M','Bỉm quần Happy Baby size M','Happy Baby','Mẹ và bé','Gói 62 miếng',245000,4),
 (6,'HB-L','Bỉm quần Happy Baby size L','Happy Baby','Mẹ và bé','Gói 54 miếng',255000,4),
 (7,'HB-XL','Bỉm quần Happy Baby size XL','Happy Baby','Mẹ và bé','Gói 48 miếng',265000,3),
 (8,'HB-WASH','Sữa tắm gội Happy Baby','Happy Baby','Mẹ và bé','Chai 400ml',179000,2),
 (9,'CM-COLL','Collagen CN MED Beauty','CN MED Beauty','Thực phẩm bổ sung','Hộp 30 gói',590000,1),
 (10,'CM-VITC','Viên sủi Vitamin C CN MED','CN MED Beauty','Thực phẩm bổ sung','Tuýp 20 viên',99000,2);
CREATE TEMP TABLE koc (i int, name text, username text, plat text) ON COMMIT DROP;
INSERT INTO koc SELECT i, n, u, (ARRAY['TikTok','TikTok','Shopee','Facebook'])[1 + i % 4] FROM (VALUES
 (1,'Mẹ Bỉm Review','mebim.demo'),(2,'Nhà Có Bống','nhacobong.demo'),(3,'Linh Skincare','linhskin.demo'),(4,'Góc Của Mây','goccuamay.demo'),
 (5,'Hà Săn Sale','hasansale.demo'),(6,'Bác Sĩ Tâm','bacsitam.demo'),(7,'Vợ Chồng Son','vochongson.demo'),(8,'An Nhiên Daily','annhien.demo'),
 (9,'Tổ Ấm Xinh','toamxinh.demo'),(10,'Chị Ba Chốt Đơn','chibachot.demo'),(11,'Minh Unbox','minhunbox.demo'),(12,'Bếp Nhà Sóc','bepnhasoc.demo')
) v(i, n, u);
CREATE TEMP TABLE kh (i int, name text, region text, province text) ON COMMIT DROP;
INSERT INTO kh SELECT i, (ARRAY['Nhà thuốc','Siêu thị mẹ và bé','Phòng khám','Đại lý','Chuỗi cửa hàng'])[1 + i % 5] || ' ' ||
   (ARRAY['An Khang','Minh Châu','Hồng Phúc','Thiên Ân','Bảo Ngọc','Phú Thịnh','Hoà Bình','Tâm Đức'])[1 + i % 8] || ' ' || i,
   (ARRAY['Miền Bắc','Miền Trung','Miền Nam'])[1 + i % 3],
   (ARRAY['Hà Nội','Đà Nẵng','TP. Hồ Chí Minh','Hải Phòng','Nghệ An','Cần Thơ'])[1 + i % 6] FROM generate_series(1, 48) i;
CREATE TEMP TABLE ngay (d date) ON COMMIT DROP;
INSERT INTO ngay SELECT pg_temp.today() - g FROM generate_series(0, 119) g;
CREATE TEMP TABLE tuan (d date, lbl text) ON COMMIT DROP;
INSERT INTO tuan SELECT w, 'Tuần ' || extract(week FROM w) || ' - ' || extract(isoyear FROM w)
 FROM (SELECT date_trunc('week', pg_temp.today())::date - 7 * g AS w FROM generate_series(0, 15) g) x;
CREATE TEMP TABLE thang (d date, lbl text) ON COMMIT DROP;
INSERT INTO thang SELECT m, 'Tháng ' || extract(month FROM m) || ' - ' || extract(year FROM m)
 FROM (SELECT (date_trunc('month', pg_temp.today()) - make_interval(months => g))::date AS m FROM generate_series(0, 5) g) x;

INSERT INTO connections (id, name, connector_type, credential_ref, external_account_name, access_token_encrypted, sync_enabled,
                         sync_frequency_minutes, last_sync_at, last_sync_status, health_status, last_health_check_at, created, is_deleted, tenant_id)
VALUES
 ('c0000000-0000-0000-0020-000000000001', 'Lark Base CN MED (dữ liệu mẫu)', 'lark_base', 'demo/lark', 'Lark Base CN MED (demo)', 'demo-simulated-token',
  true, 0, now() - interval '20 minutes', 'success', 'healthy', now() - interval '20 minutes', now() - interval '60 days', false, pg_temp.tid()),
 ('c0000000-0000-0000-0020-000000000002', 'External raw ingestion', 'external_push', 'keycloak-service-account:data-sync-ingest', NULL, NULL,
  false, 0, now() - interval '10 minutes', 'push', 'healthy', now() - interval '10 minutes', now() - interval '60 days', false, pg_temp.tid());

CREATE TEMP TABLE rec (code text, name text, ext text, payload jsonb) ON COMMIT DROP;

INSERT INTO rec SELECT 'demo_tblms1hfDoE5yJfp', 'SAL-01 / 5.1. KPI hàng tháng', t.team || nv.i || m.d, jsonb_build_object(
  'Ngày thiết lập', pg_temp.ms(m.d), 'Team', t.team, 'Leader phân bổ', pg_temp.who('Trần Thu Hà'), 'Nhân sự', pg_temp.who(nv.name),
  'Doanh số', pg_temp.n(8, 30, 'k1' || t.team || nv.i || m.d) * 10000000, '%AC', round(0.12 + 0.1 * pg_temp.r('k2' || t.team || nv.i || m.d), 3),
  'Số lượng video', pg_temp.n(20, 60, 'k3' || t.team || nv.i || m.d), 'Task vụ ngoài', pg_temp.p(ARRAY['Hỗ trợ livestream','Đào tạo nhân sự mới','Tối ưu gian hàng'], 'k4' || t.team || nv.i || m.d),
  '% tăng trưởng doanh thu (theo tháng)', round(0.05 + 0.15 * pg_temp.r('k5' || t.team || nv.i || m.d), 3), 'Nhân sự xác nhận', pg_temp.r('k6' || t.team || nv.i || m.d) > 0.15)
 FROM thang m, nv, (VALUES ('Team TikTok',1),('Team Shopee',2),('Team FaceBook',3),('Team ZaloOA',4)) t(team, o) WHERE (nv.i + t.o) % 2 = 0;

INSERT INTO rec SELECT 'demo_tblBDm3EE0EKX5cz', 'SAL-01 / 5.2. Hiệu suất nhân sự tháng', x.team || x.i || x.d, jsonb_build_object(
  'Tháng', pg_temp.ms(x.d), 'Team', x.team, 'Nhân sự', pg_temp.who(x.name), 'KPI doanh số', x.kpi, 'Doanh số thực tế', pg_temp.k(x.kpi * x.c), '% hoàn thành KPI', x.c,
  'Số video thực tế', pg_temp.n(18, 62, 'p3' || x.team || x.i || x.d), '%AC thực tế', round(0.11 + 0.12 * pg_temp.r('p4' || x.team || x.i || x.d), 3),
  'Đánh giá', CASE WHEN x.c >= 1.1 THEN 'Xuất sắc' WHEN x.c >= 0.95 THEN 'Đạt' WHEN x.c >= 0.8 THEN 'Cần cải thiện' ELSE 'Không đạt' END)
 FROM (SELECT m.d, nv.i, nv.name, t.team, pg_temp.n(8, 30, 'k1' || t.team || nv.i || m.d) * 10000000::numeric AS kpi, round(0.7 + 0.55 * pg_temp.r('p1' || t.team || nv.i || m.d), 3) AS c
       FROM thang m, nv, (VALUES ('Team TikTok',1),('Team Shopee',2),('Team FaceBook',3),('Team ZaloOA',4)) t(team, o) WHERE (nv.i + t.o) % 2 = 0) x;

INSERT INTO rec SELECT 'demo_tblovTkPCP37uOSI', 'SAL-01 / 1.1. Quản lý Content_Media (Ads)', 'ct' || g, jsonb_build_object(
  'Mã content', 'CT-' || lpad(g::text, 4, '0'), 'Chủ đề', pg_temp.p(ARRAY['Review sản phẩm','Hậu trường','Kiến thức sức khoẻ','Khuyến mãi','Feedback khách hàng'], 'c1' || g),
  'Kênh', pg_temp.p(ARRAY['TikTok','Shopee','Facebook','Zalo OA'], 'c2' || g), 'Quản lý team Content_Media', pg_temp.who('Phạm Khánh Linh'),
  'P.I.C', pg_temp.who((SELECT name FROM nv WHERE i = 1 + g % 5)), 'Người duyệt', pg_temp.who(pg_temp.p(ARRAY['Phạm Khánh Linh','Trần Thu Hà'], 'c3' || g)),
  'Nhân sự Media', pg_temp.who(pg_temp.p(ARRAY['Tuấn Kiệt','Bảo Long','Diễm My'], 'c4' || g)),
  'Deadline content', pg_temp.ms(pg_temp.today() + 10 - g), 'Deadline media', pg_temp.ms(pg_temp.today() + 13 - g),
  'Trạng thái', CASE WHEN g < 8 THEN 'Đang làm' WHEN g < 14 THEN 'Chờ duyệt' WHEN pg_temp.r('c5' || g) < 0.1 THEN 'Cần sửa' ELSE 'Đã đăng' END,
  'Link Content brief', pg_temp.url('brief/' || g), 'Link nội dung', pg_temp.url('content/' || g), 'NOTE', pg_temp.p(ARRAY['','Ưu tiên','Cần thêm cảnh sản phẩm',''], 'c6' || g))
 FROM generate_series(1, 90) g;

CREATE TEMP TABLE bk ON COMMIT DROP AS
SELECT y.*, round(y.ct * (0.28 + 0.2 * pg_temp.r('b2' || y.key)))::int AS ac FROM (
 SELECT n.d, nv.i, nv.name, n.d || '-' || nv.i AS key, pg_temp.p(ARRAY['TikTok','TikTok','Shopee','Facebook'], 'b3' || n.d || '-' || nv.i) AS plat,
        pg_temp.p(ARRAY['LilyFresh','Happy Baby','CN MED Beauty'], 'b4' || n.d || '-' || nv.i) AS brand, pg_temp.n(12, 38, 'b1' || n.d || '-' || nv.i) AS ct
 FROM ngay n, nv WHERE extract(isodow FROM n.d) < 7) y;
ALTER TABLE bk ADD vid int, ADD sold int, ADD rev bigint, ADD cost bigint, ADD ret int;
UPDATE bk SET vid = round(ac * (0.6 + 0.3 * pg_temp.r('b5' || key))), sold = round(pg_temp.n(15, 60, 'b6' || key) * pg_temp.f(d));
UPDATE bk SET rev = pg_temp.k(sold * (180000 + 90000 * pg_temp.r('b7' || key))), cost = ac * pg_temp.n(120, 300, 'b8' || key) * 1000, ret = round(sold * (0.02 + 0.06 * pg_temp.r('b9' || key)));

INSERT INTO rec SELECT 'demo_tbl8ReOWUpY4azQj', 'SAL-01 / Báo cáo booking daily', key, jsonb_build_object('Ngày', pg_temp.ms(d), 'Nhân sự', pg_temp.who(name), 'Nền tảng', plat, 'Brand', brand,
  'Số lượng liên hệ', ct, 'Số lượng nhận booking', ac, 'Số video đã trả', vid, 'Lượt bán', sold, 'Doanh thu', rev, 'Chi phí booking', cost, 'Hàng hoàn', ret) FROM bk;
INSERT INTO rec SELECT 'demo_tblh1ZyQfxmVLR0v', 'SAL-01 / Báo cáo booking weekly', t.d || '-' || b.i || b.plat || b.brand, jsonb_build_object('Tuần', t.lbl, 'Ngày bắt đầu tuần', pg_temp.ms(t.d),
  'Nhân sự', pg_temp.who(b.name), 'Nền tảng', b.plat, 'Brand', b.brand, 'Mục tiêu doanh thu', pg_temp.k(sum(b.rev) * (0.85 + 0.3 * pg_temp.r('bw' || t.d || b.i))), 'Số lượng liên hệ', sum(b.ct),
  'Số lượng nhận booking', sum(b.ac), 'Số video đã trả', sum(b.vid), 'Lượt bán', sum(b.sold), 'Doanh thu', sum(b.rev), 'Chi phí booking', sum(b.cost), 'Hàng hoàn', sum(b.ret))
 FROM tuan t JOIN bk b ON b.d >= t.d AND b.d < t.d + 7 GROUP BY t.d, t.lbl, b.i, b.name, b.plat, b.brand;
CREATE TEMP TABLE bkm ON COMMIT DROP AS SELECT t.d, t.lbl, b.i, b.name, sum(ct) ct, sum(ac) ac, sum(vid) vid, sum(sold) sold, sum(rev) rev, sum(cost) cost, sum(ret) ret
 FROM thang t JOIN bk b ON date_trunc('month', b.d)::date = t.d GROUP BY t.d, t.lbl, b.i, b.name;
INSERT INTO rec SELECT 'demo_tblm2yNOuZm5ZekR', 'SAL-01 / Báo cáo booking monthly', d || '-' || i, jsonb_build_object('Tháng', pg_temp.ms(d), 'Nhân sự', pg_temp.who(name),
  'Mục tiêu doanh thu', pg_temp.k(rev * (0.85 + 0.3 * pg_temp.r('bm' || d || i))), 'Số lượng liên hệ', ct, 'Số lượng nhận booking', ac, 'Số video đã trả', vid, 'Lượt bán', sold,
  'Doanh thu', rev, 'Chi phí booking', cost, 'Hàng hoàn', ret) FROM bkm;
INSERT INTO rec SELECT 'demo_tblnZGmyWkBALCfh', 'SAL-01 / 2.2.3. Mục tiêu booking', d || '-' || i, jsonb_build_object('Tháng', pg_temp.ms(d), 'Nhân sự', pg_temp.who(name), 'Nền tảng', pg_temp.p(ARRAY['TikTok','Shopee'], 'tb' || i),
  'Mục tiêu liên hệ', 650, 'Mục tiêu nhận booking', 240, 'Mục tiêu video', 180, 'Mục tiêu GMV', 260000000, 'GMV thực tế', rev, 'Tỷ lệ hoàn thành', round(rev / 260000000.0, 3)) FROM bkm;
INSERT INTO rec SELECT 'demo_tbllaS7DrX5HP5gO', 'SAL-01 / 2.3.3. KPI nhân sự', d || '-' || i, jsonb_build_object('Tháng', pg_temp.ms(d), 'Nhân sự', pg_temp.who(name), 'KPI liên hệ', 650, 'KPI nhận booking', 240,
  'KPI video air', 180, 'KPI GMV', 260000000, 'Rank mục tiêu', pg_temp.p(ARRAY['A','S','B'], 'kb' || i)) FROM bkm;
INSERT INTO rec SELECT 'demo_tbluXrTZqZpKx7SN', 'SAL-01 / 2.3.1. Hiệu suất nhân sự Booking Tháng', d || '-' || i, jsonb_build_object('Tháng', pg_temp.ms(d), 'Nhân sự', pg_temp.who(name), 'Số liên hệ', ct, 'Số nhận booking', ac,
  'Số video air', vid, 'GMV', rev, 'Chi phí', cost, 'Tỷ lệ nhận booking', round(ac / ct::numeric, 3), 'Rank', CASE WHEN rev > 300000000 THEN 'S' WHEN rev > 220000000 THEN 'A' ELSE 'B' END) FROM bkm;
INSERT INTO rec SELECT 'demo_tblYikrSMbK6YlhL', 'SAL-01 / 2.3.1. Hiệu suất nhân sự Booking Tuần', t.d || '-' || b.i, jsonb_build_object('Tuần', t.lbl, 'Ngày bắt đầu tuần', pg_temp.ms(t.d),
  'Tháng', 'Tháng ' || extract(month FROM t.d) || ' - ' || extract(year FROM t.d), 'Nhân sự', pg_temp.who(b.name), 'Số liên hệ', sum(ct), 'Số nhận booking', sum(ac), 'Số video air', sum(vid), 'GMV', sum(rev),
  'Chi phí', sum(cost), 'Tỷ lệ nhận booking', round(sum(ac) / sum(ct)::numeric, 3), 'Rank', CASE WHEN sum(rev) > 75000000 THEN 'S' WHEN sum(rev) > 55000000 THEN 'A' ELSE 'B' END)
 FROM tuan t JOIN bk b ON b.d >= t.d AND b.d < t.d + 7 GROUP BY t.d, t.lbl, b.i, b.name;
INSERT INTO rec SELECT 'demo_tblWijaprl4l5P01', 'SAL-01 / 2.2.2. Kịch bản Booking', 'kb' || g, jsonb_build_object('Tên kịch bản', 'Kịch bản ' || lpad(g::text, 2, '0') || ' – ' || pg_temp.p(ARRAY['Review thật sau 7 ngày','Một ngày của mẹ bỉm','So sánh trước/sau','Unbox combo sale'], 's1' || g),
  'Nền tảng', pg_temp.p(ARRAY['TikTok','Shopee','Facebook'], 's2' || g), 'Ngành hàng', pg_temp.p(ARRAY['Chăm sóc phụ nữ','Mẹ và bé','Thực phẩm bổ sung'], 's3' || g), 'Mô tả', 'Video 30–60 giây, nêu vấn đề – giải pháp – ưu đãi',
  'Link kịch bản', pg_temp.url('script/' || g), 'Người phụ trách', pg_temp.who((SELECT name FROM nv WHERE i = 1 + g % 5))) FROM generate_series(1, 14) g;
INSERT INTO rec SELECT 'demo_tblOeBDW2cihHQe4', 'SAL-01 / 2.2.8. Cấu hình rank Affiliate', rk, jsonb_build_object('Rank', rk, 'GMV tối thiểu', lo, 'GMV tối đa', hi, 'Lượt xem tối thiểu', v, 'Hoa hồng', c, 'Quyền lợi', b)
 FROM (VALUES ('S',100000000,999000000,500000,0.2,'Ưu tiên hàng mẫu, booking cố định hằng tháng'),('A',50000000,100000000,200000,0.17,'Ưu tiên hàng mẫu'),('B',20000000,50000000,80000,0.15,'Hàng mẫu theo chiến dịch'),('C',0,20000000,0,0.12,'Hoa hồng tiêu chuẩn')) v(rk, lo, hi, v, c, b);
INSERT INTO rec SELECT 'demo_tbl3PAGHRsh9RKz7', 'SAL-01 / 2.3.2. Cấu hình rank Nhân sự booking', rk, jsonb_build_object('Rank', rk, 'KPI liên hệ/tháng', a, 'KPI nhận booking/tháng', b, 'KPI GMV/tháng', c, 'Thưởng', d, 'Mô tả', e)
 FROM (VALUES ('S',800,300,300000000,5000000,'Vượt KPI'),('A',650,240,220000000,2500000,'Đạt KPI'),('B',500,180,150000000,1000000,'Tiệm cận KPI')) v(rk, a, b, c, d, e);
INSERT INTO rec SELECT 'demo_tblktf0edBrZdC2x', 'SAL-01 / WorkSpace', 'ws' || g, jsonb_build_object('Folder', (ARRAY['Booking','Booking','Livestream','Khách hàng','Sản phẩm','Báo cáo'])[g], 'Sheet', (ARRAY['Danh sách KOC','Lịch gửi mẫu','Lịch live','Data B2B','Bảng giá','Báo cáo tuần'])[g],
  'Người thao tác', pg_temp.who((SELECT name FROM nv WHERE i = 1 + g % 5)), 'Người xem', 'Toàn phòng', 'Mô tả', 'Tài liệu làm việc chung', 'Link', pg_temp.url('ws/' || g)) FROM generate_series(1, 6) g;
INSERT INTO rec SELECT 'demo_tblnVf2VELdsIWIS', 'SAL-01 / 2.2.5.  Tài nguyên', 'tn' || i, jsonb_build_object('Tên KOC/KOL', name, 'ID kênh', username, 'Nền tảng', plat, 'Ngành hàng', pg_temp.p(ARRAY['Mẹ và bé','Làm đẹp','Đời sống'], 't1' || i),
  'Follower', pg_temp.n(12, 900, 't2' || i) * 1000, 'Khu vực', pg_temp.p(ARRAY['Miền Bắc','Miền Trung','Miền Nam'], 't3' || i), 'Rank', pg_temp.p(ARRAY['S','A','B','C'], 't4' || i), 'Giá booking', pg_temp.n(5, 80, 't5' || i) * 100000,
  'Nhân sự phụ trách', pg_temp.who((SELECT nv.name FROM nv WHERE nv.i = 1 + koc.i % 5)), 'Trạng thái', pg_temp.p(ARRAY['Đang hợp tác','Đang hợp tác','Đang liên hệ','Tạm dừng'], 't6' || i)) FROM koc;
INSERT INTO rec SELECT 'demo_tblPg3p3MnOBxWxD', 'SAL-01 / 2.2.6. Quản lý hợp tác KOL & KOC', 'ht' || g, jsonb_strip_nulls(jsonb_build_object('Mã booking', 'BK-' || lpad(g::text, 4, '0'), 'Tên KOC', koc.name, 'Brand', sp.brand, 'Sản phẩm', sp.name,
  'Nhân sự booking', pg_temp.who((SELECT name FROM nv WHERE i = 1 + g % 5)), 'Ngày liên hệ', pg_temp.ms(pg_temp.today() - g), 'Ngày gửi mẫu', CASE WHEN g > 4 THEN pg_temp.ms(pg_temp.today() - g + 3) END,
  'Deadline air', pg_temp.ms(pg_temp.today() - g + 14), 'Ngày air', CASE WHEN g > 14 THEN pg_temp.ms(pg_temp.today() - g + 13) END,
  'Trạng thái', CASE WHEN g > 14 THEN 'Đã air' WHEN g > 8 THEN 'Đang quay' WHEN g > 4 THEN 'Đã gửi mẫu' ELSE 'Đang liên hệ' END, 'Chi phí', pg_temp.n(5, 60, 'h1' || g) * 100000,
  'Link video', CASE WHEN g > 14 THEN pg_temp.url('video/' || g) END)) FROM generate_series(1, 80) g JOIN koc ON koc.i = 1 + g % 12 JOIN sp ON sp.i = 1 + g % 10;
INSERT INTO rec SELECT 'demo_tblgSdEQiCo6Yxyy', 'SAL-01 / 2.2.7. Lịch sử rank KOL&KOC', t.d || '-' || koc.i, jsonb_build_object('Mã KOC', 'KOC-' || lpad(koc.i::text, 3, '0'), 'Tên KOC', koc.name, 'Tháng', 'Tháng ' || extract(month FROM t.d), 'Tuần', 'Tuần ' || extract(week FROM t.d),
  'Năm', extract(year FROM t.d), 'Ngày ghi nhận', pg_temp.ms(t.d), 'Rank', CASE WHEN g.v > 80 THEN 'S' WHEN g.v > 50 THEN 'A' WHEN g.v > 20 THEN 'B' ELSE 'C' END, 'GMV', g.v * 1000000, 'Lượt xem', g.v * 4300, 'Số video', 1 + g.v / 15)
 FROM tuan t CROSS JOIN koc CROSS JOIN LATERAL (SELECT pg_temp.n(5, 120, 'rh' || t.d || koc.i) AS v) g;
INSERT INTO rec SELECT 'demo_tblTTLovezFzlLEw', 'SAL-01 / 2.2.1. Plan booking', t.d || sp.sku, jsonb_build_object('Tháng', pg_temp.ms(t.d), 'Brand', sp.brand, 'Nền tảng', pg_temp.p(ARRAY['TikTok','Shopee','Facebook'], 'pl1' || sp.i), 'Sản phẩm', sp.name,
  'Số KOC cần book', pg_temp.n(5, 30, 'pl2' || t.d || sp.i), 'Ngân sách', pg_temp.n(10, 50, 'pl3' || t.d || sp.i) * 1000000, 'Mục tiêu GMV', pg_temp.n(60, 260, 'pl4' || t.d || sp.i) * 1000000, 'Nhân sự phụ trách', pg_temp.who((SELECT nv.name FROM nv WHERE nv.i = 1 + sp.i % 5)), 'Ghi chú', '')
 FROM thang t, sp WHERE sp.i <= 6;

INSERT INTO rec SELECT 'demo_tblGPTNuExxFkHcX', 'SAL-01 / 3.1. Thông tin khách hàng', 'kh' || i, jsonb_build_object('Tên khách hàng', name, 'Mã khách hàng', 'KH-' || lpad(i::text, 4, '0'), 'Khu vực', region, 'Tỉnh/Thành', province,
  'Ngành nghề', split_part((ARRAY['Nhà thuốc','Siêu thị mẹ và bé','Phòng khám','Đại lý phân phối','Chuỗi bán lẻ'])[1 + i % 5], '|', 1), 'Quy mô nhân sự', pg_temp.p(ARRAY['Dưới 10','10–50','50–200','Trên 200'], 'u1' || i),
  'Trạng thái', pg_temp.p(ARRAY['Đang hợp tác','Đang hợp tác','Đã chốt','Tiềm năng','Tạm dừng'], 'u2' || i), 'Khách hàng trọng tâm', pg_temp.r('u3' || i) < 0.3, 'Nhân sự phụ trách', pg_temp.who((SELECT nv.name FROM nv WHERE nv.i = 1 + kh.i % 5)),
  'Doanh thu', pg_temp.n(20, 480, 'u4' || i) * 1000000, 'Lãi gộp', pg_temp.k(pg_temp.n(20, 480, 'u4' || i) * 1000000 * (0.18 + 0.17 * pg_temp.r('u5' || i))), 'Ngày tạo', pg_temp.ms(pg_temp.today() - i * 4), 'Số điện thoại', '0900 000 ' || lpad(i::text, 3, '0')) FROM kh;
INSERT INTO rec SELECT 'demo_tbli72TlbLxGYLZU', 'SAL-01 / 3.0. Quản lý khách hàng tiềm năng', 'ld' || g, jsonb_build_object('Tên khách hàng', 'Khách tiềm năng ' || g, 'Nguồn', pg_temp.p(ARRAY['Hội chợ','Website','Giới thiệu','Facebook'], 'l1' || g), 'Khu vực', pg_temp.p(ARRAY['Miền Bắc','Miền Trung','Miền Nam'], 'l2' || g),
  'Ngành nghề', pg_temp.p(ARRAY['Nhà thuốc','Siêu thị mẹ và bé','Phòng khám'], 'l3' || g), 'Nhu cầu', pg_temp.p(ARRAY['Làm đại lý','Nhập sỉ bỉm','Hợp tác phân phối'], 'l4' || g), 'Mức độ quan tâm', pg_temp.p(ARRAY['Cao','Trung bình','Thấp'], 'l5' || g),
  'Nhân sự phụ trách', pg_temp.who((SELECT name FROM nv WHERE i = 1 + g % 5)), 'Ngày tiếp nhận', pg_temp.ms(pg_temp.today() - g * 2), 'Trạng thái', pg_temp.p(ARRAY['Mới','Đang tư vấn','Đã báo giá','Đã chuyển đổi'], 'l6' || g)) FROM generate_series(1, 30) g;
INSERT INTO rec SELECT 'demo_tblqglLW2gyW3lI2', 'SAL-01 / 3.3. Chăm sóc khách hàng', 'cs' || g, jsonb_build_object('Khách hàng', kh.name, 'Ngày chăm sóc', pg_temp.ms(pg_temp.today() - g), 'Hình thức', pg_temp.p(ARRAY['Gọi điện','Gặp trực tiếp','Zalo'], 'v1' || g),
  'Nội dung', pg_temp.p(ARRAY['Hỏi thăm tồn hàng','Giới thiệu chương trình tháng','Xử lý khiếu nại','Chốt đơn nhập thêm'], 'v2' || g), 'Kết quả', pg_temp.p(ARRAY['Hài lòng','Cần theo dõi','Đặt thêm hàng'], 'v3' || g), 'Nhân sự', pg_temp.who((SELECT name FROM nv WHERE i = 1 + g % 5)),
  'Lịch hẹn tiếp theo', pg_temp.ms(pg_temp.today() - g + 14)) FROM generate_series(1, 70) g JOIN kh ON kh.i = 1 + g % 48;
INSERT INTO rec SELECT 'demo_tblM9TtbJTI6CLbf', 'SAL-01 / 5.2. Quản lý mục tiêu bán hàng', y::text, jsonb_build_object('Năm', y, 'Mục tiêu năm', t, 'Mục tiêu Q1', t * 0.2, 'Mục tiêu Q2', t * 0.23, 'Mục tiêu Q3', t * 0.25, 'Mục tiêu Q4', t * 0.32, 'Tổng doanh số', t * c, 'Tỷ lệ hoàn thành', c)
 FROM (SELECT extract(year FROM pg_temp.today())::int AS y, 24000000000 AS t, round(0.3 + 0.62 * extract(doy FROM pg_temp.today()) / 366.0, 3) AS c) x;
INSERT INTO rec SELECT 'demo_tblSspUSmAGwTxsH', 'SAL-01 / 5.3. Quản lý nhân viên bán hàng', 'nv' || i, jsonb_build_object('Nhân viên', pg_temp.who(name), 'Năm', extract(year FROM pg_temp.today())::int, 'Khu vực', (ARRAY['Miền Bắc','Miền Trung','Miền Nam'])[1 + i % 3],
  'Mục tiêu năm', 4800000000, 'Doanh số', round(4800000000 * c), 'Tỷ lệ hoàn thành', c, 'Số khách hàng', pg_temp.n(8, 24, 'w1' || i), 'Số đơn', pg_temp.n(90, 320, 'w2' || i)) FROM (SELECT *, round(0.62 + 0.45 * pg_temp.r('w3' || i), 3) AS c FROM nv) x;
INSERT INTO rec SELECT 'demo_tbltAYPHsIkwehqu', 'SAL-01 / 6.1. Kế hoạch và nhật kí đi tuyến', 'dt' || g, jsonb_build_object('Ngày đi tuyến', pg_temp.ms(pg_temp.today() + 10 - g), 'Nhân viên', pg_temp.who((SELECT name FROM nv WHERE i = 1 + g % 5)), 'Khách hàng', kh.name, 'Khu vực', kh.region,
  'Mục đích', pg_temp.p(ARRAY['Chăm sóc','Mở mới','Thu công nợ','Trưng bày'], 'x1' || g), 'Loại', CASE WHEN g <= 10 THEN 'Kế hoạch' ELSE 'Nhật kí' END,
  'Kết quả', CASE WHEN g <= 10 THEN 'Chưa đi' WHEN pg_temp.r('x2' || g) < 0.72 THEN 'Thành công' ELSE 'Chưa thành công' END, 'Chi phí', pg_temp.n(1, 9, 'x3' || g) * 100000, 'Ghi chú', '')
 FROM generate_series(1, 130) g JOIN kh ON kh.i = 1 + g % 48;

INSERT INTO rec SELECT 'demo_tbliPBMB2FWwrpcE', 'SAL-01 / 4.1. Thông tin sản phẩm', sku, jsonb_build_object('Sản phẩm', name, 'Nhóm sản phẩm', grp, 'Brand', brand, 'Quy cách', spec, 'Giá niêm yết', price, 'AI THÀNH PHẦN', 'Nội dung mẫu – cập nhật theo hồ sơ công bố', 'AI CÔNG DỤNG', 'Nội dung mẫu',
  'AI CÁCH DÙNG', 'Xem hướng dẫn trên bao bì', 'AI ĐỐI TƯỢNG SỬ DỤNG', CASE grp WHEN 'Mẹ và bé' THEN 'Trẻ em' ELSE 'Người lớn' END) FROM sp;

CREATE TEMP TABLE lv ON COMMIT DROP AS SELECT n.d, s.shift, s.slot, s.h, n.d || s.shift AS key, hs.name AS host, pg_temp.p(ARRAY['TikTok','TikTok','Shopee'], 'y1' || n.d || s.shift) AS plat,
  pg_temp.p(ARRAY['LilyFresh','Happy Baby'], 'y2' || n.d || s.shift) AS brand, 2 + pg_temp.n(0, 4, 'y3' || n.d || s.shift) * 0.5 AS hours,
  pg_temp.k(9000000 * s.w * pg_temp.f(n.d) * (0.6 + 0.8 * pg_temp.r('y4' || n.d || s.shift))) AS rev, pg_temp.n(9, 60, 'y5' || n.d || s.shift) * 1000 AS views
 FROM ngay n CROSS JOIN (VALUES ('Ca sáng','09:00–12:00',9,0.7,1),('Ca chiều','14:00–17:00',14,0.9,2),('Ca tối','19:30–23:00',19.5,1.8,3)) s(shift, slot, h, w, o)
 JOIN hosts hs ON hs.i = 1 + (extract(doy FROM n.d)::int + s.o) % 4;
ALTER TABLE lv ADD orders int, ADD cost bigint; UPDATE lv SET orders = greatest(1, round(rev / (205000 + 60000 * pg_temp.r('y6' || key)))), cost = pg_temp.k(rev * (0.1 + 0.12 * pg_temp.r('y7' || key)));
INSERT INTO rec SELECT 'demo_tblrcip3VLCkpMFb', 'SAL-01 / 3.2.1. Daily Report Live', key, jsonb_build_object('Ngày live', pg_temp.ms(d), 'Ca live', shift, 'Host', pg_temp.who(host), 'PIC', pg_temp.who(pg_temp.p(ARRAY['Trần Thu Hà','Phạm Khánh Linh'], 'y8' || key)), 'Nền tảng', plat, 'Brand', brand, 'Số giờ live', hours,
  'Doanh thu', rev, 'Số đơn', orders, 'Số đơn SKU', round(orders * 1.2), 'Chi phí', cost, 'Lượt xem', views, 'Lượt vào phòng', round(views * 0.32), 'Tỷ lệ vào phòng', round(0.22 + 0.18 * pg_temp.r('y9' || key), 3), 'Tỷ lệ đặt hàng', round(0.02 + 0.05 * pg_temp.r('ya' || key), 4),
  'Đánh giá từ PIC', pg_temp.p(ARRAY['Tốt','Tốt','Khá','Cần cải thiện'], 'yb' || key)) FROM lv WHERE d < pg_temp.today();
INSERT INTO rec SELECT 'demo_tblwDIUTOOArg9VZ', 'SAL-01 / 3.2.2. Daily Report Ads Live', n.d || b, jsonb_build_object('Ngày', pg_temp.ms(n.d), 'Nền tảng', 'TikTok', 'Brand', b, 'Chi phí ads', c, 'Doanh thu ads', pg_temp.k(c * roas), 'ROAS', roas, 'Lượt hiển thị', round(c / 45), 'Lượt click', round(c / 45 * ctr), 'CTR', ctr)
 FROM ngay n CROSS JOIN (VALUES ('LilyFresh'),('Happy Baby')) z(b) CROSS JOIN LATERAL (SELECT pg_temp.k(1800000 * pg_temp.f(n.d) * (0.7 + 0.6 * pg_temp.r('z1' || n.d || b))) AS c, round(3.2 + 3 * pg_temp.r('z2' || n.d || b), 2) AS roas, round(0.012 + 0.02 * pg_temp.r('z3' || n.d || b), 4) AS ctr) q;
INSERT INTO rec SELECT 'demo_tbl6HmYPqi3iGmtt', 'SAL-01 / 3.2.3. Weekly Report Live', t.d || plat, jsonb_build_object('Tuần', t.lbl, 'Ngày bắt đầu tuần', pg_temp.ms(t.d), 'Nền tảng', plat, 'Số phiên', count(*), 'Số giờ live', sum(hours), 'Doanh thu', sum(rev), 'Số đơn', sum(orders), 'Chi phí', sum(cost), '%AC', round(sum(cost) / sum(rev), 3))
 FROM tuan t JOIN lv ON lv.d >= t.d AND lv.d < t.d + 7 GROUP BY t.d, t.lbl, plat;
INSERT INTO rec SELECT 'demo_tblvcapitVuMxEnO', 'SAL-01 / 3.2.4. Monthly Report', t.d || plat, jsonb_build_object('Tháng', pg_temp.ms(t.d), 'Nền tảng', plat, 'Mục tiêu doanh thu', pg_temp.k(sum(rev) / c), 'Doanh thu', sum(rev), 'Tỷ lệ hoàn thành', c, 'Số đơn', sum(orders), 'Chi phí', sum(cost), '%AC', round(sum(cost) / sum(rev), 3))
 FROM thang t JOIN lv ON date_trunc('month', lv.d)::date = t.d CROSS JOIN LATERAL (SELECT round(0.8 + 0.35 * pg_temp.r('lm' || t.d || plat), 3) AS c) q GROUP BY t.d, plat, c;
INSERT INTO rec SELECT 'demo_tblP8jDKeejIRHt8', 'SAL-01 / 3.1.3.  Danh sách host', 'h' || i, jsonb_build_object('Host', pg_temp.who(name), 'Mã host', 'HOST-0' || i, 'Nền tảng sở trường', pg_temp.p(ARRAY['TikTok','Shopee'], 'ho' || i), 'Kinh nghiệm (năm)', i * 0.5 + 1, 'Loại hợp đồng', CASE WHEN i < 3 THEN 'Toàn thời gian' ELSE 'Cộng tác viên' END,
  'Số điện thoại', '0900 111 00' || i, 'Trạng thái', 'Đang làm việc') FROM hosts;
INSERT INTO rec SELECT 'demo_tblBl4F3MfNADHba', 'SAL-01 / 3.3.1. Kế hoạch livestream', t.d || b, jsonb_build_object('Tháng', pg_temp.ms(t.d), 'Brand', b, 'Nền tảng', 'TikTok', 'Số phiên kế hoạch', 45, 'Số giờ kế hoạch', 140, 'Mục tiêu doanh thu', 520000000, 'Ngân sách', 70000000, 'PIC', pg_temp.who('Trần Thu Hà'), 'Ghi chú', '') FROM thang t, (VALUES ('LilyFresh'),('Happy Baby')) z(b);
INSERT INTO rec SELECT 'demo_tbl1E56OSc7YASG8', 'SAL-01 / 3.3.2. KPI nhân sự', t.d || host, jsonb_build_object('Tháng', pg_temp.ms(t.d), 'Host', pg_temp.who(host), 'KPI giờ live', 70, 'KPI doanh thu', 280000000, 'Thực tế giờ live', sum(hours), 'Thực tế doanh thu', sum(rev), '% hoàn thành', round(sum(rev) / 280000000.0, 3))
 FROM thang t JOIN lv ON date_trunc('month', lv.d)::date = t.d GROUP BY t.d, host;
INSERT INTO rec SELECT 'demo_tbl8pFmPYQMNBpCl', 'SAL-01 / 3.1.1.Lịch livestream hàng tháng', 'ls' || g || s.o, jsonb_build_object('Ngày live', pg_temp.ms(pg_temp.today() + g - 7), 'Ca live', s.shift, 'Khung giờ', s.slot, 'Host', pg_temp.who((SELECT name FROM hosts WHERE i = 1 + (g + s.o) % 4)), 'Nền tảng', 'TikTok', 'Brand', pg_temp.p(ARRAY['LilyFresh','Happy Baby'], 'ls1' || g || s.o),
  'Phòng live', 'Phòng ' || (1 + s.o % 2), 'Trạng thái đăng ký', CASE WHEN g < 16 THEN 'Đã xác nhận' ELSE 'Chờ xác nhận' END) FROM generate_series(1, 28) g, (VALUES ('Ca sáng','09:00–12:00',1),('Ca chiều','14:00–17:00',2),('Ca tối','19:30–23:00',3)) s(shift, slot, o);
INSERT INTO rec SELECT 'demo_tblnW9GblzlrItJE', 'SAL-01 / 3.1.2. Lịch sử dụng banner', 'bn' || g, jsonb_build_object('Ngày', pg_temp.ms(pg_temp.today() + 5 - g), 'Banner', pg_temp.p(ARRAY['Sale ngày đôi','Combo mẹ và bé','Freeship tối nay'], 'bn1' || g), 'Brand', pg_temp.p(ARRAY['LilyFresh','Happy Baby'], 'bn2' || g), 'Phiên live', 'Ca tối',
  'Người yêu cầu', pg_temp.who((SELECT name FROM hosts WHERE i = 1 + g % 4)), 'Trạng thái', CASE WHEN g < 6 THEN 'Đang thiết kế' ELSE 'Đã dùng' END) FROM generate_series(1, 30) g;
INSERT INTO rec SELECT 'demo_tbl7rHTDZaMeR2P4', 'SAL-01 / 3.1.4. Set deal', 'sd' || g, jsonb_build_object('Ngày áp dụng', pg_temp.ms(pg_temp.today() + 3 - g), 'Brand', sp.brand, 'Sản phẩm', sp.name, 'Giá gốc', sp.price, 'Giá deal', pg_temp.k(sp.price * (1 - dc)), '% giảm', dc, 'Số lượng deal', pg_temp.n(5, 40, 'sd2' || g) * 10, 'Nền tảng', 'TikTok',
  'PIC', pg_temp.who('Trần Thu Hà'), 'Trạng thái', CASE WHEN g < 4 THEN 'Sắp chạy' ELSE 'Đã chạy' END) FROM (SELECT g, round(0.1 + 0.25 * pg_temp.r('sd1' || g), 2) AS dc FROM generate_series(1, 45) g) q JOIN sp ON sp.i = 1 + g % 10;

CREATE TEMP TABLE ton ON COMMIT DROP AS SELECT sp.*, w.wh, w.o, CASE WHEN (sp.i + w.o) % 5 = 0 THEN pg_temp.n(60, 420, 'st1' || sp.sku || w.o) ELSE pg_temp.n(700, 2400, 'st1' || sp.sku || w.o) END AS oh, 400 AS mn FROM sp, (VALUES ('Kho Hà Nội',1),('Kho TP. Hồ Chí Minh',2)) w(wh, o);
INSERT INTO rec SELECT 'demo_tblKhoTonKho01', 'KHO-01 / 1. Tồn kho', sku || o, jsonb_build_object('SKU', sku, 'Sản phẩm', name, 'Brand', brand, 'Kho', wh, 'Tồn thực tế', oh, 'Đang giữ cho đơn', rs, 'Có thể bán', oh - rs, 'Tồn tối thiểu', mn, 'Giá vốn', pg_temp.k(price * 0.42), 'Giá trị tồn', oh * pg_temp.k(price * 0.42),
  'Hạn sử dụng gần nhất', pg_temp.ms(pg_temp.today() + pg_temp.n(90, 600, 'st3' || sku || o)), 'Tình trạng', CASE WHEN oh - rs < mn THEN 'Sắp hết' WHEN oh > 1900 THEN 'Tồn cao' ELSE 'Đủ hàng' END)
 FROM (SELECT *, round(oh * (0.03 + 0.12 * pg_temp.r('st2' || sku || o)))::int AS rs FROM ton) q;
INSERT INTO rec SELECT 'demo_tblKhoNhapXuat01', 'KHO-01 / 2. Nhập xuất kho', kind || n.d || sp.i, jsonb_build_object('Mã phiếu', pre || to_char(n.d, 'YYMMDD') || '-' || lpad(sp.i::text, 2, '0'), 'Ngày', pg_temp.ms(n.d), 'Loại phiếu', kind, 'SKU', sp.sku, 'Sản phẩm', sp.name, 'Brand', sp.brand,
  'Kho', pg_temp.p(ARRAY['Kho Hà Nội','Kho TP. Hồ Chí Minh'], 'mv1' || kind || n.d || sp.i), 'Số lượng', q, 'Giá trị', q * pg_temp.k(sp.price * 0.42), 'Người thực hiện', pg_temp.who(pg_temp.p(ARRAY['Vũ Đức Long','Nguyễn Văn Tùng'], 'mv2' || kind || n.d || sp.i)),
  'Ghi chú', CASE kind WHEN 'Nhập kho' THEN 'Nhập từ nhà cung cấp' WHEN 'Xuất kho' THEN 'Xuất cho đơn sàn' ELSE 'Khách hoàn / giao thất bại' END)
 FROM ngay n CROSS JOIN sp CROSS JOIN LATERAL (VALUES
  ('Xuất kho', 'PX', CASE WHEN pg_temp.r('mv3' || n.d || sp.i) < 0.6 THEN round(sp.w * pg_temp.n(4, 12, 'mv4' || n.d || sp.i) * pg_temp.f(n.d))::int END),
  ('Nhập kho', 'PN', CASE WHEN pg_temp.r('mv5' || n.d || sp.i) < 0.04 THEN pg_temp.n(30, 90, 'mv6' || n.d || sp.i) * 10 * sp.w::int / 3 END),
  ('Hàng hoàn', 'PH', CASE WHEN pg_temp.r('mv7' || n.d || sp.i) < 0.12 THEN pg_temp.n(1, 9, 'mv8' || n.d || sp.i) END)) m(kind, pre, q) WHERE q > 0;

INSERT INTO rec SELECT 'tiktok:products', 'tiktok / products', '17300000000000000' || lpad(i::text, 2, '0'), jsonb_build_object('id', '17300000000000000' || lpad(i::text, 2, '0'), 'title', name, 'status', CASE WHEN i = 9 THEN 'DRAFT' ELSE 'ACTIVATE' END, 'create_time', pg_temp.sec(pg_temp.today() - 100 - i, 9),
  'skus', jsonb_build_array(jsonb_build_object('id', 's' || i, 'seller_sku', sku, 'price', jsonb_build_object('currency', 'VND', 'tax_exclusive_price', price::text)))) FROM sp;
INSERT INTO rec SELECT 'tiktok:orders', 'tiktok / orders', 'DEMO' || to_char(d, 'YYMMDD') || lpad(g::text, 3, '0'), jsonb_strip_nulls(jsonb_build_object('id', 'DEMO' || to_char(d, 'YYMMDD') || lpad(g::text, 3, '0'),
  'status', st, 'create_time', t, 'paid_time', CASE WHEN st NOT IN ('CANCELLED', 'UNPAID') THEN t + 300 END, 'user_id', 'u' || pg_temp.n(1, 900, 'o1' || key), 'buyer_email', 'khach' || pg_temp.n(1, 900, 'o1' || key) || '@example.com', 'is_cod', cod,
  'payment', jsonb_build_object('currency', 'VND', 'sub_total', sub::text, 'shipping_fee', '20000', 'seller_discount', pg_temp.k(sub * 0.05)::text, 'platform_discount', pg_temp.k(sub * 0.03)::text, 'total_amount', (sub + 20000 - pg_temp.k(sub * 0.05) - pg_temp.k(sub * 0.03))::text),
  'payment_method_name', CASE WHEN cod THEN 'Thanh toán khi nhận hàng' ELSE pg_temp.p(ARRAY['MoMo','ZaloPay','Thẻ ngân hàng'], 'o5' || key) END, 'delivery_type', 'HOME_DELIVERY', 'shipping_provider', pg_temp.p(ARRAY['J&T Express','GHN','Viettel Post'], 'o6' || key),
  'fulfillment_type', 'FULFILLMENT_BY_SELLER', 'tracking_number', 'VN' || abs(hashtext(key)), 'warehouse_id', pg_temp.p(ARRAY['HN01','HCM01'], 'o7' || key)))
 FROM (SELECT q.*, pg_temp.k(sp.price * pg_temp.n(1, 3, 'o4' || q.key)) AS sub,
         CASE WHEN r < 0.07 THEN 'CANCELLED' WHEN d > pg_temp.today() - 2 THEN pg_temp.p(ARRAY['AWAITING_SHIPMENT','UNPAID','AWAITING_COLLECTION'], 'o8' || key) WHEN d > pg_temp.today() - 6 THEN 'IN_TRANSIT' WHEN d > pg_temp.today() - 10 THEN 'DELIVERED' ELSE 'COMPLETED' END AS st
       FROM (SELECT n.d, g, n.d || '-' || g AS key, pg_temp.sec(n.d, 7 + 16 * pg_temp.r('o2' || n.d || g)) AS t, pg_temp.r('o3' || n.d || g) AS r, pg_temp.r('o9' || n.d || g) < 0.58 AS cod
             FROM ngay n CROSS JOIN LATERAL generate_series(1, round(18 * pg_temp.f(n.d))::int) g) q JOIN sp ON sp.i = pg_temp.n(1, 10, 'oa' || q.key)) z WHERE t < extract(epoch FROM now());
INSERT INTO rec SELECT 'tiktok:live_performance', 'tiktok / live_performance', 'live-' || key, jsonb_build_object('id', 'live-' || key, 'title', 'Live ' || brand || ' – ' || lower(shift), 'username', lower(replace(brand, ' ', '')) || '.demo', 'start_time', pg_temp.sec(d, h), 'end_time', pg_temp.sec(d, h + hours),
  'sales_performance', jsonb_build_object('gmv', pg_temp.vnd(rev), '24h_live_gmv', pg_temp.vnd(rev * 1.18), 'avg_price', pg_temp.vnd(rev / orders), 'customers', round(orders * 0.92), 'items_sold', round(orders * 1.35), 'sku_orders', round(orders * 1.2), 'products_added', pg_temp.n(8, 25, 'lp' || key), 'click_to_order_rate', round(4 + 6 * pg_temp.r('lq' || key), 2) || '%'))
 FROM lv WHERE plat = 'TikTok' AND d < pg_temp.today();
INSERT INTO rec SELECT 'tiktok:live_product_performance', 'tiktok / live_product_performance', 'live-' || key || sp.i, jsonb_build_object('id', '17300000000000000' || lpad(sp.i::text, 2, '0'), 'name', sp.name, 'live_id', 'live-' || key, 'sales', jsonb_build_object('direct_gmv', pg_temp.vnd(rev * 0.3), 'items_sold', round(orders * 0.4), 'customers', round(orders * 0.3), 'sku_orders', round(orders * 0.35)),
  'traffic', jsonb_build_object('produt_clicks', round(views * 0.05), 'product_impressions', round(views * 0.6), 'add_to_cart_count', round(views * 0.015), 'ctr', round(3 + 5 * pg_temp.r('lr' || key || sp.i), 2) || '%'))
 FROM lv JOIN sp ON sp.brand = lv.brand WHERE plat = 'TikTok' AND d < pg_temp.today() AND d > pg_temp.today() - 45;
INSERT INTO rec SELECT 'tiktok:video_performance', 'tiktok / video_performance', 'v' || koc.i || '-' || n.d, jsonb_build_object('id', 'v' || koc.i || '-' || n.d, 'title', pg_temp.p(ARRAY['Review thật sau 7 ngày dùng','Mẹ bỉm nên biết','Săn sale cùng mình','Unbox combo mới'], 'vd1' || koc.i || n.d) || ' #' || koc.i, 'username', koc.username, 'creator', jsonb_build_object('nick_name', koc.name),
  'stat_date', n.d::text, 'video_post_time', (n.d - 3)::text || ' 19:30:00', 'views', v, 'likes', round(v * 0.05), 'comments', round(v * 0.004), 'shares', round(v * 0.006), 'gmv', pg_temp.vnd(s * 215000), 'items_sold', s, 'sku_orders', round(s * 0.9), 'product_clicks', round(v * 0.03), 'new_followers', round(v * 0.002),
  'click_through_rate', round(1.5 + 3 * pg_temp.r('vd4' || koc.i || n.d), 2) || '%', 'video_finish_rate', round(12 + 25 * pg_temp.r('vd5' || koc.i || n.d), 2) || '%')
 FROM ngay n CROSS JOIN koc CROSS JOIN LATERAL (SELECT round(pg_temp.n(900, 26000, 'vd2' || koc.i || n.d) * pg_temp.f(n.d)) AS v) a CROSS JOIN LATERAL (SELECT round(a.v * (0.0008 + 0.0014 * pg_temp.r('vd3' || koc.i || n.d)))::int AS s) b WHERE n.d < pg_temp.today();
INSERT INTO rec SELECT 'tiktok:product_performance', 'tiktok / product_performance', sp.sku || n.d, jsonb_build_object('id', '17300000000000000' || lpad(sp.i::text, 2, '0'), 'stat_date', n.d::text, 'total_performance', jsonb_build_object('gmv', pg_temp.vnd(q * sp.price), 'orders', q, 'items_sold', round(q * 1.3), 'sku_orders', round(q * 1.1), 'product_clicks', q * 28, 'product_impressions', q * 900,
  'ctr', round(2 + 2 * pg_temp.r('pp2' || sp.i || n.d), 2) || '%', 'refunds', pg_temp.vnd(q * sp.price * 0.03))) FROM ngay n CROSS JOIN sp CROSS JOIN LATERAL (SELECT round(sp.w * pg_temp.n(2, 8, 'pp1' || sp.i || n.d) * pg_temp.f(n.d))::int AS q) a WHERE n.d < pg_temp.today();

INSERT INTO data_datasets (id, connection_id, code, name, kind, external_ref, columns, row_count, last_synced_at, last_sync_status, is_enabled, created, is_deleted, tenant_id)
SELECT md5('cnmed-ds:' || code)::uuid, CASE WHEN code LIKE 'tiktok:%' THEN 'c0000000-0000-0000-0020-000000000002' ELSE 'c0000000-0000-0000-0020-000000000001' END::uuid, code, name,
       CASE WHEN code LIKE 'tiktok:%' THEN 'external_json' ELSE 'lark_table' END, CASE WHEN code LIKE 'tiktok:%' THEN code ELSE 'bitable:demo:' || substr(code, 6) END,
       (SELECT array_agg(k) FROM jsonb_object_keys((array_agg(payload))[1]) k), count(*), now() - interval '20 minutes', 'success', true, now(), false, pg_temp.tid()
FROM rec GROUP BY code, name;
INSERT INTO raw_ingest_batches (id, dataset_id, connection_id, version, record_count, received_at, created, is_deleted, tenant_id)
SELECT md5('cnmed-batch:' || code)::uuid, id, connection_id, 1, row_count, now() - interval '10 minutes', now(), false, tenant_id FROM data_datasets WHERE code LIKE 'tiktok:%' AND tenant_id = pg_temp.tid();
INSERT INTO raw_ingest_records (id, dataset_id, connection_id, external_id, batch_id, payload, received_at, processed, created, is_deleted, tenant_id)
SELECT gen_random_uuid(), d.id, d.connection_id, r.ext, CASE WHEN r.code LIKE 'tiktok:%' THEN md5('cnmed-batch:' || r.code)::uuid END, r.payload, now() - interval '10 minutes', true, now(), false, pg_temp.tid()
FROM rec r JOIN data_datasets d ON d.code = r.code AND d.tenant_id = pg_temp.tid();

INSERT INTO dataset_department_assignments (id, dataset_id, department_code, created, is_deleted, tenant_id)
SELECT gen_random_uuid(), d.id, x.dept, now(), false, pg_temp.tid() FROM data_datasets d CROSS JOIN LATERAL unnest(CASE
  WHEN d.name LIKE 'KHO-01%' THEN ARRAY['WAREHOUSE','ECOM_OPERATIONS'] WHEN d.code = 'tiktok:orders' THEN ARRAY['ECOM_OPERATIONS','FINANCE_ACCOUNTING']
  WHEN d.code LIKE 'tiktok:%' OR d.name ~ 'Content|KOC|Live|live' THEN ARRAY['MARKETING'] ELSE ARRAY[]::text[] END) x(dept) WHERE d.tenant_id = pg_temp.tid();
INSERT INTO sync_jobs (id, connection_id, dataset_id, job_type, triggered_by, target_entity, status, started_at, completed_at, records_processed, records_created, records_updated, records_deleted, errors_count, retry_count, max_retries, idempotency_key, created, is_deleted, tenant_id)
SELECT gen_random_uuid(), d.connection_id, d.id, 'full', 'manual', d.code, 'completed', now() - interval '21 minutes', now() - interval '20 minutes', d.row_count, d.row_count, 0, 0, 0, 0, 3, 'demo-' || d.id, now() - interval '21 minutes', false, pg_temp.tid()
FROM data_datasets d WHERE d.kind = 'lark_table' AND d.tenant_id = pg_temp.tid();
