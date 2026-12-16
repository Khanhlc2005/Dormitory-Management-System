# E2E local — 8 bước (DB tạm, seed demo, dữ liệu giả)

> Bản ghi lịch sử, chụp trước D-98 (khi hợp đồng còn gắn với giường). Giữ nguyên làm bằng chứng; luồng hiện tại xem Postman collection và `docs/evidence/br-test-matrix-m1.md`.

## 1. Admin tạo Building / Room / Bed
- KPI trước: `{"occupancyRate":52.3,"revenue":38668666,"outstanding":28472334,"billed":54870000,"openRepairs":3}`
- `POST /api/buildings` (admin) → **201**
- `POST /api/rooms` (admin) → **201**
- `POST /api/rooms/19/beds` (admin) → **201**

```sql
select "Id","Code","IsActive" from "Buildings" where "Id"=4; select "Id","RoomNumber","Capacity" from "Rooms" where "Id"=19; select "Id","BedCode","Status" from "Beds" where "Id"=73
```
```
Id | Code | IsActive 
----+------+----------
  4 | E8   | t
(1 row)

 Id | RoomNumber | Capacity 
----+------------+----------
 19 | E801       |        2
(1 row)

 Id | BedCode |  Status   
----+---------+-----------
 73 | E801-1  | Available
(1 row)
```
- KPI sau: `{"occupancyRate":51.5,"revenue":38668666,"outstanding":28472334,"billed":54870000,"openRepairs":3}`

## 2. Resident đăng ký, Admin duyệt
- `POST /api/auth/register` (anonymous) → **201**
- `POST /api/residents/56/approve` (admin) → **200**

```sql
select "Id","StudentCode","Status","ReviewedAt" is not null as reviewed from "Residents" where "Id"=56
```
```
Id | StudentCode |  Status  | reviewed 
----+-------------+----------+----------
 56 | SVE2E0001   | Approved | t
(1 row)
```

## 3. Admin tạo hợp đồng
- `POST /api/contracts` (admin) → **201**

```sql
select "Id","ResidentId","BedId","StartDate","EndDate","MonthlyRent","Status" from "Contracts" where "Id"=47
```
```
Id | ResidentId | BedId | StartDate  |  EndDate   | MonthlyRent | Status 
----+------------+-------+------------+------------+-------------+--------
 47 |         56 |    73 | 2026-11-01 | 2027-05-01 |     1200000 | Active
(1 row)
```
- KPI sau: `{"occupancyRate":53,"revenue":38668666,"outstanding":28472334,"billed":54870000,"openRepairs":3}`

## 4. Staff nhập chỉ số
- `POST /api/readings` (staff) → **201**
- `POST /api/readings` (staff) → **201**

```sql
select "RoomId","Month","UtilityType","Consumption","Source" from "UtilityReadings" where "RoomId"=19
```
```
RoomId |   Month    | UtilityType | Consumption | Source 
--------+------------+-------------+-------------+--------
     19 | 2026-11-01 | Electricity |       80.00 | Manual
     19 | 2026-11-01 | Water       |        6.00 | Manual
(2 rows)
```

## 5. Finance sinh hóa đơn
- `POST /api/invoices/generate` (finance) → **200**
- created=1 skipped=3 missing=["A101","A102","A202","A203","B101","B103","B201","B202","B203","C101","C102","C103","C201"]

```sql
select "Id","InvoiceNo","RoomId","Month","TotalAmount","PaidAmount","Status" from "Invoices" where "ContractId"=47
```
```
Id |    InvoiceNo     | RoomId |   Month    | TotalAmount | PaidAmount | Status 
----+------------------+--------+------------+-------------+------------+--------
 40 | INV-202611-00047 |     19 | 2026-11-01 |     1530000 |          0 | Unpaid
(1 row)
```
- KPI sau: `{"occupancyRate":53,"revenue":38668666,"outstanding":30002334,"billed":56400000,"openRepairs":3}`

## 6. Finance ghi payment, KPI đổi
- `POST /api/invoices/40/payments` (finance) → **200**
- Revenue 38668666 → 40198666 (+1530000); Outstanding 30002334 → 28472334 (-1530000); số tiền trả 1530000

```sql
select "InvoiceId","Amount","Method" from "Payments" where "InvoiceId"=40; select "Status","PaidAmount" from "Invoices" where "Id"=40
```
```
InvoiceId | Amount  | Method 
-----------+---------+--------
        40 | 1530000 | Cash
(1 row)

 Status | PaidAmount 
--------+------------
 Paid   |    1530000
(1 row)
```

## 7. Import XML (sai bị chặn, đúng được nhận), export rồi validate XSD
- `POST /api/readings/import` (staff) → **400**  2 error(s); no rows were saved.
  - invalid-1.xml: imported=0, số dòng UtilityReadings 68 → 68; lỗi đầu tiên: {"stage":"Schema","line":12,"position":6,"path":"/UtilityReadingBatch/Reading[1]/ReadingDate","message":"The element 'Reading' in namespace 'urn:ssi05:utility-readings:v1' has invalid child element 'ReadingDate' in names
- `POST /api/readings/import` (staff) → **400**  3 error(s); no rows were saved.
  - invalid-2.xml: imported=0, số dòng UtilityReadings 68 → 68; lỗi đầu tiên: {"stage":"Schema","line":10,"position":25,"path":"/UtilityReadingBatch/Reading[1]/CurrentReading","message":"The 'urn:ssi05:utility-readings:v1:CurrentReading' element is invalid - The value '-5' is invalid according to 
- `POST /api/readings/import` (staff) → **400**  1 error(s); no rows were saved.
  - invalid-business.xml: imported=0, số dòng UtilityReadings 68 → 68; lỗi đầu tiên: {"stage":"Business","line":15,"position":4,"path":"/UtilityReadingBatch/Reading[2]","message":"PreviousReading must equal the current value of 2026-10 (980.00) (BR-21).","ruleCode":"BR-21"}
- `POST /api/readings/import` (staff) → **200**
  - valid.xml: imported=6, số dòng UtilityReadings 68 → 74; lỗi đầu tiên: null
- `GET /api/readings/export?month=2026-11` (finance) → **200**

## 8. Repair: Resident gửi, Admin giao, Staff hoàn thành
- `POST /api/repairs` (resident) → **201**
- KPI sau khi gửi: `{"occupancyRate":53,"revenue":40198666,"outstanding":28472334,"billed":56400000,"openRepairs":4}`
- `GET /api/repairs/assignable-staff` (admin) → **200**
- `POST /api/repairs/7/assign` (admin) → **200**
- `PATCH /api/repairs/7/status` (staff) → **200**
- `PATCH /api/repairs/7/status` (staff) → **200**

```sql
select "FromStatus","ToStatus" from "RequestStatusHistories" where "RequestId"=7 order by "Id"
```
```
FromStatus |  ToStatus  
------------+------------
            | Submitted
 Submitted  | Assigned
 Assigned   | InProgress
 InProgress | Completed
(4 rows)
```
- KPI sau khi hoàn thành: `{"occupancyRate":53,"revenue":40198666,"outstanding":28472334,"billed":56400000,"openRepairs":3}`

## Kiểm thêm: chi tiết phòng và quyền dữ liệu của mình
- `GET /api/contracts?roomId=19` (admin) → **200**
- contracts?roomId: 1 hợp đồng
- `GET /api/contracts?roomId=19` (staff) → **403**  ""
- `GET /api/residents?pageSize=100` (resident) → **200**
  - residents của Resident: 1 bản ghi, residentId khác: 0
- `GET /api/contracts?pageSize=100` (resident) → **200**
  - contracts của Resident: 1 bản ghi, residentId khác: 0
- `GET /api/invoices?pageSize=100` (resident) → **200**
  - invoices của Resident: 1 bản ghi, residentId khác: 0
- `GET /api/repairs?pageSize=100` (resident) → **200**
  - repairs của Resident: 1 bản ghi, residentId khác: 0
- `GET /api/invoices/1` (resident) → **403**  This invoice does not belong to you.
- `GET /api/repairs/1` (resident) → **403**  Bạn không có quyền xem yêu cầu sửa chữa của người khác.
- `GET /api/residents/1` (resident) → **403**  You can only view and edit your own profile.
- `GET /api/contracts/1` (resident) → **403**  You can only view your own contracts.
- `GET /api/payments` (resident) → **403**  ""
- `GET /api/readings` (resident) → **403**  ""
