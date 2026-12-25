#!/bin/sh
set -eu
q() { psql -v ON_ERROR_STOP=1 -q "$@"; }

echo "[1/3] Cập nhật schema"
for c in Master Application; do q -f "schema/$c.sql" >/dev/null; done

if [ "$(q -Atc "SELECT count(*) FROM tenants WHERE code = 'CNMED'")" = "0" ]; then
  echo "[2/3] Tạo hồ sơ công ty và người dùng"
  q -1 -f seed/01_company.sql
else
  echo "[2/3] Đã có hồ sơ công ty, bỏ qua"
fi

if [ "${SEED_DEMO_DATA:-true}" != "true" ]; then
  echo "[3/3] SEED_DEMO_DATA=false, không nạp dữ liệu mẫu"
elif [ "$(q -Atc "SELECT count(*) FROM connections WHERE tenant_id = 'c0000000-0000-0000-0000-000000000001'")" = "0" ]; then
  echo "[3/3] Nạp dữ liệu mẫu"
  cat seed/02_demo_data.sql seed/03_demo_extra.sql seed/04_demo_skill.sql | q -1 \
    -v md="$(cat skill/SKILL.md)" -v params="$(cat skill/parameters.json)" \
    -v ref_source="$(cat skill/references/nguon-du-lieu.md)" -v ref_template="$(cat skill/references/mau-bao-cao.md)" \
    -f - >/dev/null
else
  echo "[3/3] Đã có nguồn dữ liệu, bỏ qua dữ liệu mẫu"
fi
echo "Hoàn tất."
