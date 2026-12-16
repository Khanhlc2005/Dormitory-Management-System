# Mẫu CRUD chuẩn của nhóm

Mẫu lấy từ module Housing (M1), resource **Buildings**. M2, M3 làm resource mới theo đúng luồng này để API, lỗi và test giống nhau giữa các module.

## Luồng

```
HTTP ─► Controller (mỏng) ─► Service ─► Validator (FluentValidation) ─► EF Core (AppDbContext) ─► DTO
                │                  │
                │                  └─ lỗi nghiệp vụ: ném exception có StatusCode (+ ruleCode)
                └─ [Authorize(Roles = ...)], trả 200/201/204; exception filter/handler đổi lỗi thành ProblemDetails
```

| Lớp | Việc | File mẫu |
|---|---|---|
| Controller | Chỉ phân quyền + gọi service + chọn status. Không có `if` nghiệp vụ, không gọi `DbContext`. | `Dorm.Api/Modules/Housing/BuildingsController.cs` |
| Service | Validate request, kiểm business rule, đọc/ghi EF, trả DTO. Ném exception khi lỗi. | `Dorm.Application/Modules/Housing/Services/BuildingService.cs` |
| Validator | FluentValidation cho request và query danh sách (whitelist cột sort). | `Dorm.Application/Modules/Housing/Validators/HousingValidators.cs` |
| DTO | `record` cho request/response; query danh sách kế thừa `ListQuery`. | `Dorm.Application/Modules/Housing/Dtos/BuildingDtos.cs` |
| Entity + cấu hình | Kế thừa `BaseEntity`; ràng buộc bằng `IEntityTypeConfiguration<T>`. | `Dorm.Infrastructure/Modules/Housing/Entities/Building.cs`, `.../Configurations/BuildingConfiguration.cs` |
| Tiện ích chung | Sort + `ThenBy(Id)`, phân trang, bắt lỗi unique/FK, khóa dòng. | `Dorm.Application/Modules/Housing/Services/HousingDb.cs` |
| Test | Unit (validator, hàm thuần) + integration Testcontainers (service, HTTP). | `Dorm.Tests/Housing/HousingServiceTests.cs`, `HousingApiTests.cs`, `HousingValidatorTests.cs` |

> `PagedResult<T>`, `ListQuery`, `HousingException` và `HousingExceptionFilter` đang là **bản tạm** trong `Modules/Housing/_Temp` vì Shared kit của M3 chưa merge. Khi Shared kit vào `main`, đổi sang `PagedResult<T>`, exception và `GlobalExceptionHandler` của M3; luồng ở trên giữ nguyên.

## Danh sách (`GET /api/{resource}`)

- Query: `?search=&sort=field&order=asc|desc&page=1&pageSize=10` cộng filter riêng (vd `isActive`, `buildingId`).
- Trả `PagedResult<T>`: `{ items, page, pageSize, totalCount }`.
- `sort` chỉ nhận cột trong whitelist của validator (`BuildingSorts.All`); giá trị lạ → **400**, không đưa tên cột từ client vào truy vấn. Mỗi kiểu sort có `ThenBy(Id)` để phân trang ổn định.
- Lọc, sắp xếp, phân trang chạy trong SQL (`Skip/Take` trước khi `Select` ra DTO).

```csharp
q = query.Sort?.ToLowerInvariant() switch
{
    "name" => q.SortBy(b => b.Name, desc),
    "createdat" => q.SortBy(b => b.CreatedAt, desc),
    _ => q.SortBy(b => b.Code, desc),
};
return await q.ToPagedAsync(query, ToDto, ct);
```

## Status code và lỗi

| Trường hợp | Status | Cách làm |
|---|---|---|
| Đọc / cập nhật thành công | 200 | `Ok(dto)` |
| Tạo | 201 + `Location` | `CreatedAtAction(nameof(Get), new { id = dto.Id }, dto)` |
| Xóa / vô hiệu hóa | 204 | `NoContent()` |
| Sai dữ liệu đầu vào | 400 `ValidationProblemDetails` có `errors` | `await validator.ValidateAndThrowAsync(request, ct)` trong service |
| Không thấy | 404 ProblemDetails | `throw HousingException.NotFound(...)` |
| Vi phạm business rule | 409 ProblemDetails + `ruleCode` | `throw HousingException.Rule("BR-05", "...")`; `detail` bắt đầu bằng mã rule |
| Trùng bản ghi | 409 ProblemDetails | kiểm `AnyAsync` trước, **và** bắt lỗi unique `23505` khi `SaveChanges` (`SaveOrConflictAsync`) |
| Chưa đăng nhập / sai role | 401 / 403 | `[Authorize(Roles = Roles.ReadMasterData)]` cho đọc, `Roles.DormitoryAdmin` cho ghi |

Ví dụ 409:

```json
{ "status": 409, "title": "Xung dot du lieu.", "detail": "BR-01: Phong A101 da du 4 giuong (Capacity), khong them duoc.", "ruleCode": "BR-01" }
```

Khai báo `[ProducesResponseType]` cho mọi status ở trên để Swagger hiển thị đủ.

## Quy tắc khác

- "Hôm nay" lấy qua `TimeProvider` (đã đăng ký DI), quy đổi giờ `Asia/Ho_Chi_Minh` (`HousingTime.Today(clock)`); test truyền đồng hồ cố định.
- Giá trị suy ra (vd `isOccupied`, `displayStatus`) **tính khi đọc**, không lưu cột.
- Hai request ghi cùng lúc có thể vượt rule (vd thêm giường vượt Capacity): mở transaction và khóa dòng cha bằng `SELECT ... FOR UPDATE` (`LockRoomAsync`).
- Xóa master data: chưa có dữ liệu phụ thuộc → xóa cứng; có → `IsActive = false` hoặc 409 (D-05).
- Không gọi service của module khác; cần dữ liệu thì đọc bảng qua `AppDbContext`.

## Test

- Tên test chứa mã rule: `BR02_ReduceCapacity_BelowPeakOfOverlappingContracts_Returns409`, `BR05_DeactivateRoom_ViaPut_WithActiveContract_Returns409`.
- Test cần DB dùng `[DockerFact]` + `IClassFixture<PostgresFixture>`; mỗi test tự tạo dữ liệu (mã ngẫu nhiên), không phụ thuộc thứ tự chạy hay seed của module khác.
- Mỗi rule có ít nhất: một ca vi phạm (409 + đúng `ruleCode`) và một ca biên được phép.
- Có ít nhất một test HTTP kiểm 401 (không token), 403 (sai role), 201 + `Location`, và body ProblemDetails có `ruleCode`.

## Checklist khi thêm một resource

1. Entity kế thừa `BaseEntity`, cấu hình ràng buộc/unique index trong `Configurations/`; migration chỉ chứa bảng của mình.
2. DTO `record` cho response, create, update; query danh sách kế thừa `ListQuery`.
3. Validator cho mọi request và cho query danh sách (whitelist `sort`, `order`, `pageSize` 1..100).
4. Service có interface, nhận `AppDbContext`, `TimeProvider`, validator qua DI; đăng ký `AddScoped` trong `Program.cs`.
5. Controller mỏng, `[ApiController]`, route `/api/{resource}`, `[Authorize(Roles = ...)]` theo bảng phân quyền.
6. 201 + `Location` cho POST, 204 cho DELETE, 404 khi không thấy.
7. Business rule ném exception có `ruleCode`; thông báo bắt đầu bằng mã rule.
8. Trùng dữ liệu: kiểm trước + bắt `23505`; ghi đồng thời có rủi ro thì transaction + khóa dòng.
9. `[ProducesResponseType]` đủ status; mở Swagger kiểm tra.
10. Test tên `BRxx_...` cho từng rule (vi phạm + ca biên) và test HTTP 401/403; `dotnet test` xanh trước khi mở PR.
