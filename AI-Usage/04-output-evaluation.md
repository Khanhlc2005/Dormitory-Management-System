# 04 – Output evaluation

Đánh giá đầu ra của AI: đúng chỗ nào, sai chỗ nào, đã xử lý thế nào.

## M2 – Tiến

| ID | Đầu ra AI | Đánh giá | Xử lý |
|---|---|---|---|
| AI-007 | SRS UC09–UC14 | Phần BR-26..28, 32..34 là AI đoán | Đối chiếu file kế hoạch (AI-040), cập nhật theo kế hoạch |
| AI-014 | Code Tariff theo mẫu giảng viên (SQL Server, DataAnnotations, logic trong controller) | Không khớp quy ước nhóm (PostgreSQL, FluentValidation, Service, Roles.cs) | Bỏ, viết lại ở AI-022 |
| AI-018 | Đặt entity trong project Domain | Sai: repo không có project Domain | Sửa sau khi đọc repo (AI-021) |
| AI-022 | Code UC08 Tariff | Build và test đạt; review (AI-038) chỉ ra: validator UtilityType dùng Enum.TryParse nhận "5"; EffectiveFrom quá khứ không bị chặn; thiếu trường Unit; có AuditLog của M3 | Đang sửa ở PR sau |
| AI-026 | Đề nghị viết lại câu chữ prompt gốc | AI từ chối vì log phải nguyên văn | Giữ nguyên văn, thêm cột diễn giải |

## M1 – Khánh Bùi

| ID | Đầu ra AI | Đánh giá | Xử lý |
|---|---|---|---|

## M3 – Khánh Vũ

| ID | Đầu ra AI | Đánh giá | Xử lý |
|---|---|---|---|
