# Nhật ký sử dụng AI (Prompt Log) — Tiến (Metering & Billing)

Bắt đầu ghi: 2026-12-08 22:32 (giờ Việt Nam)
Công cụ: Claude (claude.ai) — agent "prompt" nhận chỉ đạo, agent "ghi-log" ghi nhật ký.
Quy ước: mỗi mục một số thứ tự; không ghi secret, mật khẩu, connection string, dữ liệu cá nhân thật.

## #001 — 2026-12-08 22:31 (giờ VN)
- **Prompt của Tiến:** "tạo ra 2 con agent, 1 con ghi log, 1 con sẽ nhận prompt từ tôi, tính từ thời điểm hiện tại. Giải thích thêm: con prompt sẽ nhận prompt chỉ đạo từ tôi->giao tiếp với con ghi log rồi ghi lại ngày giờ, rồi ghi việc mà con prompt đã làm và sẽ làm."
- **Use case / phạm vi:** Thiết lập quy trình ghi log sử dụng AI (AI-Usage) cho dự án Dormitory-Management-System; không đụng code module Billing.
- **Agent prompt đã làm:**
  - Main tạo agent ghi-log (đã tạo file AI-Usage/prompt-log.md).
  - Main tạo agent prompt (nhận prompt chỉ đạo từ Tiến, xử lý, rồi gửi log cho ghi-log).
- **File thay đổi:** AI-Usage/prompt-log.md (mới)
- **Gợi ý AI bị Tiến sửa / bác bỏ / chấp nhận:** không có (Tiến chấp nhận cách tổ chức 2 agent như yêu cầu)
- **Kiểm chứng:** ghi-log đã đọc lại phần đầu file AI-Usage/prompt-log.md; không có build/test (không liên quan code)
- **Sẽ làm tiếp:**
  - Chờ Tiến build + tạo migration + commit + push UC08 Tariff (nhánh nguyentien/<UseCase>), rồi mở PR và review.
  - Sau đó làm UC09 Reading thủ công khi Tiến chốt 3 điểm: (1) chỉ số đầu kỳ lấy thế nào; (2) có chặn sửa chỉ số tháng M khi tháng M+1 đã có chỉ số không; (3) reader/tariff trong XML tham chiếu theo mã.

## #002 — 2026-12-08 22:34 (giờ VN)
- **Prompt của Tiến:** "tạo thêm 1 con để review code, rà soát chức năng và các luồng"
- **Use case / phạm vi:** Review UC08 Quản lý biểu giá — Billing (Entities/Configurations/Dtos/Validators/TariffService/TariffsController), Audit (AuditLog + config), diff AppDbContext.cs, Program.cs, SwaggerContractTests.cs, migration 20261208151739_M2_Tariff (untracked). Agent thực hiện: agent "review".
- **Agent prompt đã làm:**
  - Agent review đọc code, đối chiếu luồng tạo/sửa/ngoại lệ/BR-18 với SRS.
  - Rà tình huống biên: EffectiveFrom quá khứ, request đồng thời, Code toàn khoảng trắng, UtilityType viết thường/số, page/pageSize âm/quá lớn, audit rollback cùng.
  - Kết luận: Đạt có điều kiện. 2 lỗi phải sửa: (1) validator UtilityType dùng Enum.TryParse nên nhận "5", "1", "Electricity,Water" → lưu loại "5" hoặc thành Water; (2) EffectiveFrom lùi về quá khứ không bị chặn → đóng biểu giá cũ hồi tố, cần chặn/quyết định + ghi DECISIONS.md.
  - Nên sửa thêm: page quá lớn tràn int → 500; create case-sensitive còn list thì không; catch DbUpdateException quá rộng; thiếu test UC08; chưa có D-xx trong DECISIONS.md.
  - Ghi chú: migration M2_Tariff ĐÃ có (khác với ghi chú "chưa migration" ở #001).
- **File thay đổi:** không
- **Gợi ý AI bị Tiến sửa / bác bỏ / chấp nhận:** chưa có (chờ Tiến quyết định các lỗi review nêu)
- **Kiểm chứng:** chỉ đọc code; không build (VM không có .NET SDK); không thấy lỗi compile khi đọc
- **Sẽ làm tiếp:**
  - Chờ main/Tiến sửa 2 lỗi bắt buộc rồi review lại UC08.
  - Review UC09 khi có (thay stub IsUsedAsync, race BR-18).

## #003 — 2026-12-08 22:37 (giờ VN)
- **Prompt của Tiến:** (22:37) "tổng hợp lại các agent sẽ làm việc trong project"; (22:39) "tạm là giờ có 3 con agent"
- **Use case / phạm vi:** Tổ chức quy trình AI-Usage (các agent làm việc trong project)
- **Agent prompt đã làm:**
  - Main vẽ sơ đồ 3 agent (prompt, review, ghi-log) và luồng giữa chúng lên Whiteboard của Tiến.
  - Tiến chốt tạm dùng 3 agent này.
- **File thay đổi:** không (chỉ Whiteboard trên claude.ai)
- **Gợi ý AI bị Tiến sửa / bác bỏ / chấp nhận:** không
- **Kiểm chứng:** không cần
- **Sẽ làm tiếp:**
  - Chờ Tiến quyết có cho agent prompt sửa 2 lỗi review UC08 (UtilityType nhận số/chuỗi có dấu phẩy; EffectiveFrom quá khứ đóng biểu giá hồi tố) và 3 điểm nhỏ (tràn page, catch chỉ 23505, ThenBy Id).
  - Sau đó Tiến build, test, commit, push UC08 để mở PR.

