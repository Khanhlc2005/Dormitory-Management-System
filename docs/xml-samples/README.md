# File XML mẫu – Import/Export chỉ số (UC10, UC11)

Schema: `Dorm.Api/Schemas/UtilityReadings.xsd`, namespace `urn:ssi05:utility-readings:v1`.

| File | Kết quả khi `POST /api/readings/import` |
|---|---|
| `valid.xml` | 200 `{ imported: 6 }` – 3 phòng × điện/nước tháng 11/2026 (cần dữ liệu seed: tòa A, B; tariff `ELEC-2026`, `WATER-2026`; nhân viên `ST001`) |
| `invalid-1.xml` | 400, stage `Schema`: thiếu `Reader`, `Month` sai định dạng |
| `invalid-2.xml` | 400, stage `Schema`: `CurrentReading` âm, `UtilityType` = Gas, trùng khóa (`xs:unique`) |
| `invalid-business.xml` | 400, stage `Business`: BR-20 (Current < Previous); không dòng nào được ghi |

`GET /api/readings/export?month=2026-11` trả file cùng cấu trúc, đã kiểm lại bằng XSD.

## Chuẩn bị dữ liệu để import `valid.xml`

1. Bật seed (`Seed:Enabled = true`) để có tòa A, B (phòng A101, A102, B101) và nhân viên `ST001`.
2. Tạo 2 tariff hiệu lực từ trước tháng 11/2026 (Admin, `POST /api/tariffs`), nếu BillingSeed chưa tạo:
   - `ELEC-2026`, `Electricity`, `unitPrice = 3000`
   - `WATER-2026`, `Water`, `unitPrice = 15000`
3. Phòng chưa có chỉ số tháng 11/2026 (import lại lần 2 sẽ báo BR-19).
