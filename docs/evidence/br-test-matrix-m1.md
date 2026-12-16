# Ma trận truy vết BR → test (M1 Housing & Access)

Lập ngày 2026-12-15, Phase 09; cập nhật 2026-12-16 theo D-98..D-102 (hợp đồng gắn Room, bỏ Bed). Test nằm trong `Dorm.Tests/Housing/`.

- Loại `integration`: chạy trên PostgreSQL thật (Testcontainers), ở tầng service hoặc qua HTTP. `unit`: không cần DB.
- Cột kết quả đếm theo ca (mỗi `InlineData` là một ca), lấy từ lượt chạy thứ 3.
- `dotnet test Dorm.Tests` sau D-98..D-102: toàn bộ test đạt, 0 bỏ qua (số ca của riêng M1 ở cột Kết quả).

| BR | Quy tắc tóm tắt | Test (tên, file) | Loại | Kết quả |
|---|---|---|---|---|
| BR-01 | Capacity 1..20; mỗi phòng giữ dòng nội thất Bed với tổng >= Capacity (D-103) | `BR01_deleting_the_Bed_row_that_keeps_the_total_at_capacity_returns_409` (FurnitureApiTests.cs) | integration | 1/1 đạt |
| BR-01 | Capacity 1..20; mỗi phòng giữ dòng nội thất Bed với tổng >= Capacity (D-103) | `BR01_CreateRoom_WithCapacityZero_Returns400` (HousingApiTests.cs) | integration | 1/1 đạt |
| BR-01 | Capacity 1..20; mỗi phòng giữ dòng nội thất Bed với tổng >= Capacity (D-103) | `BR01_CreateRoom_WithCapacityZero_IsValidationError` (HousingServiceTests.cs) | integration | 1/1 đạt |
| BR-01 | Capacity 1..20; mỗi phòng giữ dòng nội thất Bed với tổng >= Capacity (D-103) | `BR01_CreateRoom_CapacityBelowOne_IsInvalid` (HousingValidatorTests.cs) | unit | 2/2 đạt |
| BR-02 | Không giảm Capacity xuống dưới số hợp đồng chồng nhau nhiều nhất từ hôm nay | `BR02_capacity_cannot_drop_below_the_peak_of_overlapping_contracts_from_today` (ContractTests.cs) | integration | 1/1 đạt |
| BR-02 | Không giảm Capacity xuống dưới số hợp đồng chồng nhau nhiều nhất từ hôm nay | `BR02_ReduceCapacity_BelowPeakOfOverlappingContracts_Returns409` (HousingServiceTests.cs) | integration | 1/1 đạt |
| BR-02 | Không giảm Capacity xuống dưới số hợp đồng chồng nhau nhiều nhất từ hôm nay | `BR02_ReduceCapacity_IgnoresContractsThatAlreadyEnded` (HousingServiceTests.cs) | integration | 1/1 đạt |
| BR-05 | Không vô hiệu hóa/xóa Room, Building còn hợp đồng chưa hết hạn; xóa chỉ khi chưa từng dùng (D-101) | `BR05_unusable_room_is_rejected` (ContractTests.cs) | integration | 2/2 đạt |
| BR-05 | Không vô hiệu hóa/xóa Room, Building còn hợp đồng chưa hết hạn; xóa chỉ khi chưa từng dùng (D-101) | `BR05_contract_and_deactivation_cannot_both_succeed` (ContractTests.cs) | integration | 2/2 đạt |
| BR-05 | Không vô hiệu hóa/xóa Room, Building còn hợp đồng chưa hết hạn; xóa chỉ khi chưa từng dùng (D-101) | `BR05_DeactivateRoom_ViaPut_WithActiveContract_Returns409` (HousingServiceTests.cs) | integration | 1/1 đạt |
| BR-05 | Không vô hiệu hóa/xóa Room, Building còn hợp đồng chưa hết hạn; xóa chỉ khi chưa từng dùng (D-101) | `BR05_DeleteRoom_WithActiveContract_Returns409` (HousingServiceTests.cs) | integration | 1/1 đạt |
| BR-05 | Không vô hiệu hóa/xóa Room, Building còn hợp đồng chưa hết hạn; xóa chỉ khi chưa từng dùng (D-101) | `BR05_DeactivateBuilding_ViaPut_And_Delete_WithActiveContract_Returns409` (HousingServiceTests.cs) | integration | 1/1 đạt |
| BR-05 | Không vô hiệu hóa/xóa Room, Building còn hợp đồng chưa hết hạn; xóa chỉ khi chưa từng dùng (D-101) | `BR05_Deactivate_WhenContractsEndedOrTerminated_IsAllowed` (HousingServiceTests.cs) | integration | 1/1 đạt |
| BR-05 | Không vô hiệu hóa/xóa Room, Building còn hợp đồng chưa hết hạn; xóa chỉ khi chưa từng dùng (D-101) | `BR05_CreateRoom_InDeactivatedBuilding_Returns409` (HousingServiceTests.cs) | integration | 1/1 đạt |
| BR-06 | Phòng đầy tính từ hợp đồng, không lưu | `BR06_CoveringDay_includes_first_and_last_day` (ContractOverlapTests.cs) | unit | 5/5 đạt |
| BR-06 | Phòng đầy tính từ hợp đồng, không lưu | `BR06_IsOccupied_ComputedFromContractsToday` (HousingServiceTests.cs) | integration | 5/5 đạt |
| BR-06 | Phòng đầy tính từ hợp đồng, không lưu | `BR06_IsOccupied_MeansFull_NotJustAnyContract` (HousingServiceTests.cs) | integration | 1/1 đạt |
| BR-06 | Phòng đầy tính từ hợp đồng, không lưu | `BR06_TerminatedContract_HoldsAPlaceOnlyUntilItsCutEndDate` (HousingServiceTests.cs) | integration | 2/2 đạt |
| BR-07 | Đăng ký tạo hồ sơ Pending, chỉ xem hồ sơ của mình | `BR07_register_creates_pending_resident_who_can_login_and_see_only_own_profile` (ResidentTests.cs) | integration | 1/1 đạt |
| BR-07 | Đăng ký tạo hồ sơ Pending, chỉ xem hồ sơ của mình | `BR07_failure_while_saving_the_profile_leaves_no_orphan_user` (ResidentTests.cs) | integration | 1/1 đạt |
| BR-08 | Duyệt/từ chối chỉ từ Pending, có audit | `BR08_approve_and_reject_only_from_pending_and_are_audited` (ResidentTests.cs) | integration | 1/1 đạt |
| BR-09 | Chỉ Approved được có hợp đồng; điều kiện chuyển Inactive | `BR09_resident_must_be_approved` (ContractTests.cs) | integration | 3/3 đạt |
| BR-09 | Chỉ Approved được có hợp đồng; điều kiện chuyển Inactive | `BR09_only_approved_resident_can_have_contract` (ResidentTests.cs) | unit | 3/3 đạt |
| BR-09 | Chỉ Approved được có hợp đồng; điều kiện chuyển Inactive | `BR09_inactive_is_blocked_while_a_contract_has_not_ended` (ResidentTests.cs) | integration | 1/1 đạt |
| BR-09 | Chỉ Approved được có hợp đồng; điều kiện chuyển Inactive | `BR09_terminated_contract_blocks_inactive_only_until_TerminatedAt` (ResidentTests.cs) | integration | 3/3 đạt |
| BR-10 | StudentCode/Email duy nhất; định dạng email, điện thoại, tuổi ≥ 16 | `BR10_age_boundary_uses_today_in_vietnam` (ResidentTests.cs) | unit | 3/3 đạt |
| BR-10 | StudentCode/Email duy nhất; định dạng email, điện thoại, tuổi ≥ 16 | `BR10_rejects_bad_phone` (ResidentTests.cs) | unit | 5/5 đạt |
| BR-10 | StudentCode/Email duy nhất; định dạng email, điện thoại, tuổi ≥ 16 | `BR10_rejects_bad_email` (ResidentTests.cs) | unit | 3/3 đạt |
| BR-10 | StudentCode/Email duy nhất; định dạng email, điện thoại, tuổi ≥ 16 | `BR10_duplicate_student_code_or_email_returns_409_on_that_field` (ResidentTests.cs) | integration | 1/1 đạt |
| BR-10 | StudentCode/Email duy nhất; định dạng email, điện thoại, tuổi ≥ 16 | `BR10_admin_email_change_moves_login_and_rejects_taken_email` (ResidentTests.cs) | integration | 1/1 đạt |
| BR-11 | Mỗi ngày số hợp đồng trong phòng < Capacity (tính cả hai đầu, D-99) | `BR11_Overlaps_edge_cases` (ContractOverlapTests.cs) | unit | 6/6 đạt |
| BR-11 | Mỗi ngày số hợp đồng trong phòng < Capacity (tính cả hai đầu, D-99) | `BR11_Overlapping_expression_matches_pure_function` (ContractOverlapTests.cs) | unit | 4/4 đạt |
| BR-11 | Mỗi ngày số hợp đồng trong phòng < Capacity (tính cả hai đầu, D-99) | `BR11_a_full_room_rejects_overlapping_periods` (ContractTests.cs) | integration | 6/6 đạt |
| BR-11 | Mỗi ngày số hợp đồng trong phòng < Capacity (tính cả hai đầu, D-99) | `BR11_counts_per_day_not_per_overlapping_contract` (ContractTests.cs) | integration | 1/1 đạt |
| BR-11 | Mỗi ngày số hợp đồng trong phòng < Capacity (tính cả hai đầu, D-99) | `BR11_room_with_capacity_n_takes_exactly_n_residents_per_day` (ContractTests.cs) | integration | 1/1 đạt |
| BR-12 | Một cư dân không có hai hợp đồng trùng thời gian | `BR12_same_resident_cannot_hold_two_rooms_in_the_same_period` (ContractTests.cs) | integration | 1/1 đạt |
| BR-12 | Một cư dân không có hai hợp đồng trùng thời gian | `BR12_database_rejects_a_second_contract_of_the_same_resident_even_without_the_service` (ContractTests.cs) | integration | 1/1 đạt |
| BR-13 | EndDate > StartDate, tối đa 12 tháng; sao chép giá thuê | `BR13_duration_limits_and_rent_is_copied_at_creation` (ContractTests.cs) | integration | 1/1 đạt |
| BR-14 | Kiểm trùng và tạo trong một transaction (chống đua) | `BR14_concurrent_creates_give_exactly_one_201_and_one_409` (ContractTests.cs) | integration | 2/2 đạt |
| BR-15 | Terminate trong [StartDate, EndDate], cắt EndDate, bắt buộc lý do | `BR15_Terminated_contract_keeps_the_place_until_its_cut_end_date` (ContractOverlapTests.cs) | unit | 3/3 đạt |
| BR-15 | Terminate trong [StartDate, EndDate], cắt EndDate, bắt buộc lý do | `BR15_terminate_cuts_the_end_date_and_frees_the_place_from_the_next_day` (ContractTests.cs) | integration | 1/1 đạt |
| BR-15 | Terminate trong [StartDate, EndDate], cắt EndDate, bắt buộc lý do | `BR15_terminate_on_the_start_date_is_allowed` (ContractTests.cs) | integration | 1/1 đạt |
| BR-15 | Terminate trong [StartDate, EndDate], cắt EndDate, bắt buộc lý do | `BR15_future_termination_keeps_the_place_taken_until_the_cut_date` (ContractTests.cs) | integration | 1/1 đạt |
| BR-16 | Expired tính ra, không lưu; không sửa ngày hợp đồng | `BR16_expired_is_computed_and_filterable_and_roomId_filters` (ContractTests.cs) | integration | 1/1 đạt |
| BR-16 | Expired tính ra, không lưu; không sửa ngày hợp đồng | `BR16_contract_dates_cannot_be_edited_only_terminated` (ContractTests.cs) | integration | 1/1 đạt |
| D-101 | Xóa cứng chỉ khi chưa từng dùng, ngược lại 409 BR-05 | `D101_Delete_RoomNeverUsed_IsHardDeleted_WithItsFurniture` (HousingServiceTests.cs) | integration | 1/1 đạt |
| D-101 | Xóa cứng chỉ khi chưa từng dùng, ngược lại 409 BR-05 | `D101_Delete_RoomEverUsed_Returns409_WithInactiveHint_AndStaysActive` (HousingServiceTests.cs) | integration | 1/1 đạt |
| D-101 | Xóa cứng chỉ khi chưa từng dùng, ngược lại 409 BR-05 | `D101_Delete_BuildingWithRooms_Returns409_EmptyBuilding_IsHardDeleted` (HousingServiceTests.cs) | integration | 1/1 đạt |
| D-102 | Danh sách mặc định Active; status=Active\|Inactive\|All | `D102_Lists_DefaultToActive_AndStatusSelectsInactiveOrAll` (HousingServiceTests.cs) | integration | 1/1 đạt |
| D-103 | Dòng Bed tự tạo và tự bù theo Capacity, không xóa khi giảm | `D103_new_room_gets_Bed_equal_to_capacity_and_capacity_changes_top_up_but_never_remove` (FurnitureApiTests.cs) | integration | 1/1 đạt |
| D-103 | Dòng Bed tự tạo và tự bù theo Capacity, không xóa khi giảm | `D103_Bed_can_move_between_available_and_broken_and_manual_add_only_accumulates` (FurnitureApiTests.cs) | integration | 1/1 đạt |

## Ca biên bắt buộc

| Ca | Test |
|---|---|
| Overlap trên phòng đầy: 6 ca quanh [2026-11-01, 2026-11-30], thêm ca sau Terminate | `BR11_a_full_room_rejects_overlapping_periods`, `BR11_Overlaps_edge_cases`, `BR15_Terminated_contract_keeps_the_place_until_its_cut_end_date` |
| BR-13: đúng 12 tháng được nhận, 12 tháng + 1 ngày bị từ chối; `EndDate` bằng và trước `StartDate` | `BR13_duration_limits_and_rent_is_copied_at_creation` |
| BR-10: đủ 16 tuổi đúng sinh nhật, còn thiếu 1 ngày (15 tuổi) | `BR10_age_boundary_uses_today_in_vietnam` |
| BR-14: hai request đồng thời, lặp 20 vòng cho mỗi ca | `BR14_concurrent_creates_give_exactly_one_201_and_one_409` |

## Đồng hồ trong test

Test tầng service dùng `HousingTestClock` (hôm nay = 10/12/2026). Test qua HTTP chạy đồng hồ thật (hạn JWT cần giờ thật), nên ngày hợp đồng được tính tương đối theo hôm nay.

## Bao phủ dòng lệnh của `Modules/Housing`

Đo bằng `dotnet test Dorm.Tests --collect:"XPlat Code Coverage"`, tính mọi file có đường dẫn chứa `Modules/Housing` (gồm cả HousingSeed và cấu hình EF). Đây là số đo, không phải chỉ tiêu.

| Project | Bao phủ |
|---|---|
| Dorm.Api | 102/108 dòng (94.4%) |
| Dorm.Application | 701/764 dòng (91.8%) |
| Dorm.Infrastructure | 308/323 dòng (95.4%) |
| Tổng | 1111/1195 dòng (93.0%) |
