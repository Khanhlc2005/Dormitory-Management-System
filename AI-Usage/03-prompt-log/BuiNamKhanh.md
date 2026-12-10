# AI Prompt Log — M1 Housing & Access (Bùi Nam Khánh)

Quy ước: ghi ngay khi dùng AI, không ghi bù. Mã AI-xxx tăng dần. Prompt là nguyên văn, đã loại secret và dữ liệu cá nhân.
Thẻ lĩnh vực: occupancy · billing · anomalies · dashboards · code · tests · deployment

> Ghi chú: AI-001 → AI-007 được ghi lại ngày 2026-12-10, vì quy tắc "ghi ngay" mới áp dụng từ plan v2. Ngày 2026-12-10, trước khi push lần nào, người dùng quyết định đánh số lại theo thứ tự thời gian (8 mục) để tách các phiên chat claude.ai khỏi các phiên Claude Code; từ đây không đánh số lại nữa. Nguồn prompt: phiên chat claude.ai (người dùng cung cấp nguyên văn) và transcript Claude Code trên máy (`~/.claude/projects/`). Chỗ `[…]` trong prompt là phần đường dẫn file đính kèm bị rút gọn khi lưu.

## AI-001 — Dựng kế hoạch triển khai M1 (plan theo phase)
- Ngày: 2026-12-07 · Phase/Task: trước Phase 00, lập kế hoạch
- Công cụ / model: Claude (chat claude.ai) · Claude Opus 5.5
- Thẻ: code, deployment
- Prompt (nguyên văn):
  > @[…]SSI-05_K__ho_ch_tri_n_khai.docx tôi cần triển khai plan phần khánh bùi lên claude code. chọn dạng output phù hợp để đưa vào claude code làm plan thực hiện và phải chia theo phase không là hết một lượt. cần thêm thông tin hỏi tôi

  Lựa chọn người dùng trả lời câu hỏi làm rõ: "CLAUDE.md + thư mục phase (Recommended)"; "Theo vertical slice (Recommended)"; "Backend M1 + FE 3 màn hình, Nền tảng + Deploy, Seed + Test + Postman, Tài liệu + AI-Usage log"; "Làm mới từ đầu, chưa có repo".

  > phase 1 hãy thêm tạo cicd phù hợp và thêm phần nối vào repo này giúp tôi và thêm lưu ý xong phase phải review truocs khi đẩy lên https://github.com/Khanhlc2005/Dormitory-Management-System.git

  > thêm phần plan và các phần handoff và phase làm với ai của tôi vào ignore và thêm các phần cần thiết vào gitignore cho phù họp ở phase 1

  > cho phần tạo nhánh trước khi thực hiện vào plan
- Kết quả AI (tóm tắt 1–3 dòng): Bộ kế hoạch riêng của M1 (11 phase, quy ước API, business rule BR-01 → BR-16, review gate). Không đưa vào repo.
- Quyết định: Sửa — người dùng yêu cầu bổ sung vào bản đầu: CI/CD, nối repo và review trước khi push (prompt 2), ignore file plan (prompt 3), tạo nhánh trước khi làm (prompt 4).
- Cách kiểm chứng: Đối chiếu với file kế hoạch nhóm (docx v1.1); bản v2 bổ sung 12 chỗ còn thiếu sau khi đối chiếu (xem AI-006).
- Commit: — (file kế hoạch không commit) · PR: —

## AI-002 — Tạo solution trên Visual Studio và nối với repo
- Ngày: 2026-12-07 · Phase/Task: trước Phase 00
- Công cụ / model: Claude (chat claude.ai) · Claude Sonnet 5.5
- Thẻ: code, deployment
- Prompt (nguyên văn):
  > hướng dẫn tôi chọn và tạo project cho bài này trên visual studio

  > đọc phần này trên powershell và tôi tạo solution riêng khỏi chưa clone về vì nếu thêm vào sẽ lặp tên thư mục sau khi tạo xong làm thế nào để nối đúng với repo và kéo phần còn lại về

  > git và solution đã chung rồi
- Kết quả AI (tóm tắt 1–3 dòng): Hướng dẫn chọn loại project và tạo solution, cách nối thư mục solution đã tạo riêng với repo GitHub mà không lặp tên thư mục.
- Quyết định: Dùng — người dùng làm theo và xác nhận "git và solution đã chung rồi".
- Cách kiểm chứng: `Dorm.sln` và các project nằm cùng thư mục git của repo; build xanh ở Phase 00 (AI-003).
- Commit: — (hướng dẫn trong chat; kết quả được commit ở AI-003) · PR: —

## AI-003 — Sự cố repo SHA-256 và Phase 00 (nối repo)
- Ngày: 2026-12-07 · Phase/Task: Phase 00
- Công cụ / model: Claude (chat claude.ai) cho phần sự cố; Claude Code cho Phase 00 · Claude Sonnet 5.5
- Thẻ: deployment, code
- Prompt (nguyên văn):
  Chat claude.ai:
  > có thể đổi về sha 1 trên repo để sửa lỗi luôn không

  > https://github.com/Khanhlc2005/Dormitory-Management-System.git đã tạo repo móiw

  > hãy ghi phần này ra cho claude code thực hiện

  Claude Code (transcript 2026-12-07):
  > kiểm tra xem có claude.md chưa

  > Làm Phase 00 theo docs/plan/phase-00-connect-repo.md

  > đã đóng hãy thực hiện xong và push lên repo main và không được ghi coauthor hay contributor là claude chỉ để mình tôi
- Kết quả AI (tóm tắt 1–3 dòng): Chẩn đoán lỗi `mismatched algorithms` và lỗi SourceLink do repo ở định dạng SHA-256; sau khi người dùng tạo lại repo SHA-1, Claude Code nối thư mục với repo, thêm `.gitignore` và `DECISIONS.md`, build xanh.
- Người phát hiện lỗi: **Bùi Nam Khánh** — chạy `dotnet build` thấy lỗi SourceLink với hash 64 ký tự, và dán kết quả `git ls-remote` cho thấy remote dùng SHA-256.
- Quyết định: Sửa / từ chối gợi ý đầu — AI gợi ý xóa `.git` và `git init` lại ở SHA-1; gợi ý này sai vì chính remote GitHub là SHA-256, AI đã rút lại. Quyết định cuối do người dùng chọn: xóa và tạo lại repo GitHub ở SHA-1 (DECISIONS D-00).
- Cách kiểm chứng: `git rev-parse --show-object-format` = `sha1` ở local; `git ls-remote` ra mã 40 ký tự sau khi tạo lại repo (kiểm lại 2026-12-10: vẫn `sha1`, HEAD remote 40 ký tự); `dotnet build Dorm.sln` xanh.
- Commit: 72f2e52 · PR: — (theo yêu cầu người dùng, Phase 00 push thẳng `main` trước khi có quy tắc PR)

## AI-004 — Phase 01: nền tảng (Identity + JWT, entity M1, migration, 25 route stub, CI)
- Ngày: 2026-12-07 · Phase/Task: Phase 01
- Công cụ / model: Claude Code · Claude Sonnet 5.5
- Thẻ: code, tests, deployment
- Prompt (nguyên văn, transcript 2026-12-07):
  > thực hiện phase 1 theo plan và cho docs vào gitignore và xóa folder đó trên repo github

  > đã tải xong docker hãy thực hiện ccacs phần chưa đạt và phần decision hãy nêu tùng câu hỏi và phuong án đề xuất để tôi chọn luôn

  > duyệt nhưng phải sửa xóa đoạn generated with claude code, todo và decision phải ghi vào 1 file để báo lại cho các thành viên vì thế giữu lại DECISION.md cũng được, chỉ để contributor mình tôi không có coauthor hay contributor là claude hay ai nào khác. sau khi sửa xong thì push và tạo pr cài gh nếu cần
- Kết quả AI (tóm tắt 1–3 dòng): Entity và EF configuration của M1, Identity khóa `int`, đăng nhập JWT, AccessSeed, migration baseline, 25 route stub, CI build/test, quét secret bằng gitleaks, `DECISIONS.md`.
- Quyết định: Sửa — code AI sinh ban đầu phát claim JWT dạng URI dài trong khi API đặt `MapInboundClaims = false`, nên mọi kiểm tra role trả 403. **Người phát hiện lỗi: Bùi Nam Khánh** (thấy lỗi trước, khi chưa nhắc tới trong prompt); Claude Code phát hiện lại sau, khi chạy test tích hợp sau khi cài Docker (trước đó các test này bị bỏ qua vì chưa có Docker). Đã đổi sang claim ngắn `sub`, `email`, `name`, `role` (DECISIONS D-16) và thêm test kiểm role trong token.
- Cách kiểm chứng: `AuthLoginTests.Role_in_token_is_enforced_by_authorize_attributes` và `Demo_users_can_login_and_token_carries_role` (Testcontainers), 19/19 test pass trên máy; CI của PR #1.
- Commit: 28cad45, a63fed2, b3af995, f6eab3b, dd0e826, 8a03b1f · PR: #1

## AI-005 — Phase 02: deploy backend (endpoint /health, job deploy CI)
- Ngày: 2026-12-09 · Phase/Task: Phase 02
- Công cụ / model: Claude Code · Claude Sonnet 5.5
- Thẻ: deployment
- Prompt (nguyên văn, transcript 2026-12-09):
  > đọc plan và các phần đã thực hiện được phase 1 và bắt đầu làm phase 2
- Kết quả AI (tóm tắt 1–3 dòng): Thêm `/health`, job deploy lên Azure App Service trong CI, mục Deploy trong README; người dùng chọn cách app tự migrate trên Azure (hướng A, DECISIONS D-37).
- Quyết định: Dùng — người dùng chọn phương án khuyến nghị A cho migration.
- Cách kiểm chứng: Build/test xanh ở máy. Chưa kiểm trên Azure: lần deploy đầu chưa chạy.
- Commit: 37974ff · PR: pending

## AI-006 — Rà soát AI-Usage, đối chiếu docx kế hoạch, soạn plan v2 và prompt từng phase
- Ngày: 2026-12-10 · Phase/Task: đồng bộ plan v2 (chuẩn bị)
- Công cụ / model: Claude (chat claude.ai) · [CẦN BỔ SUNG: model]
- Thẻ: code, deployment
- Prompt (nguyên văn):
  > • Ghi log ngay khi dùng AI, không ghi bù vào cuối kỳ. Mỗi mục AI log gắn với commit hoặc PR tương ứng. đã có phần ai usage được cover trong plan chưa

  > đọc lại file docx kế hoạch và so sánh lại với plan xem đã cover được tất cả chưa và chỉ ra đúng các chỗ cần sửa nếu có tránh để trường họp như ai usage

  > vấn đề là tôi đang làm đến đoạn commit xong phase 2 chưa thực hiện trên azure và github của user mà mới chỉ có claude code, hãy viết prompt để thực hiện sửa đúng các phần tương lai vào plan và khắc phục các phần còn thiếu, và viết prompt cho từng phase theo đúng chuẩn prompt của claude quy định giúp tôi (có thể kết hợp vói chuẩn của openai nếu có) để mà khi tôi gọi thực hiện phase n thì sẽ chạy đúng prompt phase đó và thực hiện.
- Kết quả AI (tóm tắt 1–3 dòng): `PLAN-DELTA-v2.md` (12 chỗ plan v1 thiếu so với docx, gồm AI log ghi ngay, StaffCode, cảnh báo chi phí Azure), prompt từng phase và lệnh `/phase`, `PROMPT-SYNC.md`. Tất cả là file riêng.
- Quyết định: Dùng — người dùng chạy `PROMPT-SYNC.md` bằng Claude Code (AI-007).
- Cách kiểm chứng: Người dùng tự phát hiện plan v1 thiếu quy tắc AI log (prompt 1); 12 chỗ thiếu đối chiếu với từng mục docx (ghi số mục trong `PLAN-DELTA-v2.md`).
- Commit: — (file plan riêng) · PR: —

## AI-007 — Đồng bộ plan v2 và khắc phục phần thiếu (StaffCode, AI log, DECISIONS)
- Ngày: 2026-12-10 · Phase/Task: đồng bộ plan v2 (không phải phase mới)
- Công cụ / model: Claude Code · Claude Sonnet 5.5
- Thẻ: code, tests
- Prompt (nguyên văn, transcript 2026-12-10):
  > thực hiện PROMPT-SYNC.md

  (Nội dung `PROMPT-SYNC.md` là kết quả của AI-006; file riêng, không commit.)
- Kết quả AI (tóm tắt 1–3 dòng): Áp 12 mục của plan v2 vào plan riêng; AccessSeed đặt `StaffCode` MS001/AD001, thêm `staff2@dorm.test` (MS002), cập nhật `StaffCode` trống khi chạy lại seed, kèm test; tạo log này; ignore `.claude/commands/`; ghi quyết định v2.
- Quyết định: Dùng phần code, test và log. Đề xuất thứ tự push hai PR chồng nhau trong báo cáo của phiên này bị người dùng từ chối (ghi ở AI-008).
- Cách kiểm chứng: `dotnet build`, `dotnet test` (gồm `AccessSeedTests`), `git check-ignore`, quét secret bằng `git grep`.
- Commit: 510808d, 5888437, 94924cf, e2d0c2f, e665f95 · PR: pending

## AI-008 — Đồng bộ plan v3: một PR, AGENTS.md dùng chung, AI log, file đề
- Ngày: 2026-12-10 · Phase/Task: đồng bộ plan v3 (không phải phase mới)
- Công cụ / model: Claude (chat claude.ai) soạn `PROMPT-SYNC-2.md`; Claude Code thực hiện · Claude Sonnet 5.5
- Thẻ: code, deployment
- Prompt (nguyên văn):
  Chat claude.ai:
  > tại sao đoạn chạy này ko phải merge fix vào nhánh phase 2 trước rồi mới merge vào main mà ngược lại, phần ai log kia đã có chưa nếu thiếu giúp tôi bổ sung (người phát hiện lỗi là tôi), hướng dẫn tôi làm đoạn phase 2 user. bổ sung file đề, gitignore file prompt sync, xóa docs khỏi gitignore, chuyển CLAUDE.md thành AGENT.md để m2 và m3 cũng dùng cùng quy tắc nhưng vì không phải ai cũng dùng claude nên đổi thành chung là agent. trừ đoạn hướng dẫn phase 2 và câu hỏi ban đầu của tôi thì còn lại viết thành prompt và phần file cần cho claude code thục hiện nốt.

  (Tin này kèm đoạn báo cáo "Việc còn chờ bạn / Cách chạy tiếp" của Claude Code ở AI-007; không đưa đoạn đó vào log.)

  Claude Code:
  > thực hiện promt-sync-2
- Kết quả AI (tóm tắt 1–3 dòng): Gộp fast-forward nhánh fix vào nhánh Phase 02; thu hẹp `.gitignore` (chỉ ignore `docs/plan/`, `docs/reference/`, file prompt riêng); `AGENTS.md` dùng chung (`CLAUDE.md` thành file riêng, bị ignore); xác nhận quyết định Azure (D-40, D-41); đánh số lại AI log; nạp mục VII, VIII, IX của đề vào plan riêng.
- Quyết định: **Từ chối một phần** — báo cáo AI-007 đề xuất push hai PR chồng nhau (PR nhánh Phase 02 trước, PR nhánh `fix/housing-plan-v2-gaps` sau). Người dùng từ chối vì nhánh fix nằm ngay trên nhánh Phase 02 và chưa push gì; thay bằng gộp fast-forward nhánh fix vào nhánh Phase 02 ở local rồi mở một PR duy nhất vào `main`.
- Cách kiểm chứng: `git merge-base --is-ancestor feat/housing-deploy-backend fix/housing-plan-v2-gaps` trả đúng; `git merge --ff-only fix/housing-plan-v2-gaps` trên `feat/housing-deploy-backend`: "Updating 37974ff..e665f95, Fast-forward"; `git log --graph` cho một đường thẳng, không có merge commit.
- Commit: 72bd1d1, 94c15aa, f786181, e0435f9, c444990, 65cd91a · PR: pending
