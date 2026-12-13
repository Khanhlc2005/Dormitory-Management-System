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

/// <summary>Sort: month (mac dinh, moi nhat truoc), dueDate, total, invoiceNo. Overdue=true: chua huy, con no, qua han (BR-32).</summary>
public class InvoiceListQuery : Dorm.Application.Common.QueryParams
{
    public string? Month { get; set; }
    public string? Status { get; set; }
    public int? BuildingId { get; set; }
    public bool? Overdue { get; set; }
}

public record InvoiceDto(int Id, string InvoiceNo, int ContractId, int ResidentId, string ResidentName,
    int RoomId, string BuildingCode, string RoomNumber, string Month, DateOnly IssueDate, DateOnly DueDate,
    decimal TotalAmount, decimal PaidAmount, decimal Balance, string Status, bool IsOverdue, string? CancelReason);

public record InvoiceLineDto(int Id, string LineType, string Description, decimal Quantity, decimal UnitPrice, decimal Amount, int? ReadingId);

public record PaymentDto(int Id, int InvoiceId, string InvoiceNo, decimal Amount, DateTime PaidAt, string Method,
    string? ReferenceNo, int RecordedBy, string RecordedByName);

public record InvoiceDetailDto(InvoiceDto Invoice, IReadOnlyList<InvoiceLineDto> Lines, IReadOnlyList<PaymentDto> Payments);

/// <summary>UC13: huy hoa don chua co thanh toan, bat buoc ly do (BR-31).</summary>
public record CancelInvoiceRequest(string Reason);

/// <summary>
/// UC14: ghi thanh toan. Method: Cash | BankTransfer (BR-34). PaidAt bo trong = bay gio.
/// PaidAt gui ISO 8601 CO "Z" hoac offset (vd 2026-12-13T07:00:00Z hoac 2026-12-13T14:00:00+07:00; FE dung toISOString()).
/// Chuoi khong co offset bi hieu la UTC (D-76).
/// </summary>
public record CreatePaymentRequest(decimal Amount, string Method, string? ReferenceNo, DateTime? PaidAt);

/// <summary>Sort chi nhan paidAt (mac dinh moi nhat truoc); Search khong dung. From > To -> 400.</summary>
public class PaymentListQuery : Dorm.Application.Common.QueryParams
{
    /// <summary>Ngay (gio VN), tinh ca 2 dau.</summary>
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

/// <summary>Nguoi xem: Resident chi thay hoa don cua minh.</summary>
public record InvoiceViewer(int UserId, bool IsResident);
