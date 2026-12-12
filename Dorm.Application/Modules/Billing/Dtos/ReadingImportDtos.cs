namespace Dorm.Application.Modules.Billing.Dtos;

/// <summary>1 loi khi import XML. Stage: "File" | "Schema" | "Business".</summary>
public record ReadingImportError(string Stage, int? Line, int? Position, string? Path, string Message, string? RuleCode = null);

/// <summary>Ket qua UC10: thanh cong thi Imported = so dong da ghi, Errors rong.</summary>
public record ReadingImportResult(int Imported, IReadOnlyList<ReadingImportError> Errors)
{
    public bool IsSuccess => Errors.Count == 0;
}
