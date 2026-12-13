# File XML mẫu – Import/Export chỉ số (UC10, UC11)

Schema: `Dorm.Api/Schemas/UtilityReadings.xsd`, namespace `urn:ssi05:utility-readings:v1`.

| File | Kết quả khi `POST /api/readings/import` |
|---|---|
| `valid.xml` | 200 `{ imported: 6 }` – 3 phòng × điện/nước tháng 11/2026 (cần dữ liệu seed: tòa A, B; tariff `ELEC-2026`, `WATER-2026`; nhân viên `ST001`) |
| `invalid-1.xml` | 400, stage `Schema`: thiếu `Reader`, `Month` sai định dạng |
| `invalid-2.xml` | 400, stage `Schema`: `CurrentReading` âm, `UtilityType` = Gas, trùng khóa (`xs:unique`) |
| `invalid-business.xml` | 400, stage `Business`: BR-20 (Current < Previous); không dòng nào được ghi |

`GET /api/readings/export?month=2026-11` trả file cùng cấu trúc, đã kiểm lại bằng XSD.
