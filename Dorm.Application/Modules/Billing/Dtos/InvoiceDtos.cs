namespace Dorm.Application.Modules.Billing.Dtos;

/// <summary>UC12: sinh hoa don cho thang "yyyy-MM" (thang da ket thuc, BR-25).</summary>
public record GenerateInvoicesRequest(string Month);

public record GeneratedInvoiceDto(int Id, string InvoiceNo, int ContractId, int ResidentId, int RoomId, decimal TotalAmount);

/// <summary>Phong thieu chi so dien/nuoc nen bo qua (BR-29).</summary>
public record MissingReadingRoomDto(int RoomId, string BuildingCode, string RoomNumber, IReadOnlyList<string> MissingTypes);

/// <summary>Phong co tieu thu nhung khong ai o trong thang (BR-29).</summary>
public record VacantRoomDto(int RoomId, string BuildingCode, string RoomNumber, decimal ElectricityConsumption, decimal WaterConsumption);

/// <summary>
/// Ket qua sinh: Created moi; Skipped = so hop dong o phong du chi so nhung da co hoa don chua huy (BR-30, idempotent).
/// Hop dong o phong Missing khong duoc dem vao Skipped (ca phong bi bo qua).
/// </summary>
public record GenerateInvoicesResult(
    string Month,
    IReadOnlyList<GeneratedInvoiceDto> Created,
    int Skipped,
    IReadOnlyList<MissingReadingRoomDto> Missing,
    IReadOnlyList<VacantRoomDto> Vacant);
