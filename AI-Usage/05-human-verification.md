# 05 – Human verification

Người đã kiểm chứng đầu ra AI như thế nào (build, test, đối chiếu tài liệu, kiểm tay).

## M2 – Tiến

| ID | Cách kiểm chứng | Kết quả | Bằng chứng |
|---|---|---|---|
| AI-030 | `dotnet build Dorm.sln` | 4 project build thành công | Log terminal 08/12 22:10 |
| AI-035 | Mở file migration `20261208151739_M2_Tariff.cs` | Có bảng Tariffs, check constraint, unique index; có thêm AuditLogs (phần M3) | File migration |
| AI-036 | `dotnet test Dorm.sln` (Testcontainers PostgreSQL) | 19/19 pass, migration áp lên PostgreSQL thật | Log terminal 08/12 22:21 |
| AI-040 | Đối chiếu code UC08 với kế hoạch triển khai | 4 chỗ lệch kế hoạch | — |

### Kiểm tay 1 hóa đơn (bắt buộc theo đề)

Phòng A101, tháng 11/2026 – chưa thực hiện (làm sau UC12). Kết quả mong đợi theo kế hoạch mục 6.5: cư dân X 1.680.000 đ, cư dân Y 840.000 đ.

## M1 – Khánh Bùi

| ID | Cách kiểm chứng | Kết quả | Bằng chứng |
|---|---|---|---|

## M3 – Khánh Vũ

| ID | Cách kiểm chứng | Kết quả | Bằng chứng |
|---|---|---|---|
