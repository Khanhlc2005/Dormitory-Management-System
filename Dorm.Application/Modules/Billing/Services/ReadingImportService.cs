using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Application.Modules.Billing.Xml;
using Dorm.Infrastructure.Modules.Billing.Entities;
using Dorm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Application.Modules.Billing.Services;

public interface IReadingImportService
{
    Task<ReadingImportResult> ImportAsync(Stream xml, CancellationToken ct = default);
}

/// <summary>
/// UC10 - Import chi so tu XML. 3 buoc: Schema (XSD, khong cham DB) -> Business (BR-18..24)
/// -> ghi tat ca trong 1 transaction. Co 1 loi la khong ghi dong nao (all-or-nothing).
/// </summary>
public class ReadingImportService(AppDbContext db, ReadingService readings, ReadingXmlSchema schema) : IReadingImportService
{
    /// <summary>Gioi han kich thuoc file (ke hoach muc 7).</summary>
    public const int MaxBytes = 1024 * 1024;

    /// <summary>So loi toi da tra ve; phan con lai gom thanh 1 dong "con N loi" (D-70).</summary>
    public const int MaxErrors = 100;

    private const string RowPath = "/UtilityReadingBatch/Reading";
    private static readonly XNamespace Ns = ReadingXmlSchema.Namespace;

    private sealed record Row(int Index, int Line, int Position, string BuildingCode, string RoomNumber, string Month,
        string UtilityType, decimal Previous, decimal Current, string TariffCode, decimal UnitPrice, string StaffCode, DateOnly ReadingDate);

    private sealed record SchemaIssue(int? Line, int? Position, string? Name, bool IsAttribute, string Message);

    public async Task<ReadingImportResult> ImportAsync(Stream xml, CancellationToken ct = default)
    {
        var (rows, schemaErrors) = await ParseAsync(xml, ct);
        if (schemaErrors.Count > 0) return Failed(schemaErrors);

        // Nap truoc phong va nhan vien theo lo (2 truy van), tra bang dictionary
        var buildingCodes = rows.Select(r => r.BuildingCode).Distinct().ToList();
        var rooms = (await db.Rooms.AsNoTracking()
                .Where(r => buildingCodes.Contains(r.Building.Code))
                .Select(r => new { r.Id, r.RoomNumber, r.Building.Code }).ToListAsync(ct))
            .ToDictionary(r => (r.Code, r.RoomNumber), r => r.Id);
        var staffCodes = rows.Select(r => r.StaffCode).Distinct().ToList();
        var staff = (await db.Users.AsNoTracking()
                .Where(u => u.StaffCode != null && staffCodes.Contains(u.StaffCode))
                .Select(u => new { u.Id, u.StaffCode }).ToListAsync(ct))
            .ToDictionary(u => u.StaffCode!, u => u.Id);

        var errors = new List<ReadingImportError>();
        var failedChains = new HashSet<(int RoomId, string Type)>();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            // Thang cu truoc de file co the chua chuoi thang lien tiep cua cung 1 phong (BR-21, D-68)
            foreach (var row in rows.OrderBy(r => r.Month, StringComparer.Ordinal).ThenBy(r => r.Index))
            {
                void Fail(string message, string? rule) =>
                    errors.Add(new("Business", row.Line, row.Position, $"{RowPath}[{row.Index}]", message, rule));

                if (!rooms.TryGetValue((row.BuildingCode, row.RoomNumber), out var roomId))
                { Fail($"Khong tim thay phong {row.BuildingCode}-{row.RoomNumber}.", null); continue; }

                // Dong thang truoc cua cung phong/loai da loi -> bo qua de khong bao loi BR-21 day chuyen
                if (failedChains.Contains((roomId, row.UtilityType))) continue;

                if (!staff.TryGetValue(row.StaffCode, out var readerId))
                {
                    Fail($"Khong tim thay nhan vien co ma {row.StaffCode} (BR-22).", "BR-22");
                    failedChains.Add((roomId, row.UtilityType));
                    continue;
                }

                // Savepoint tung dong: loi DB (vd unique 23505 khi 2 import chay cung luc) lam Postgres abort
                // transaction; quay ve savepoint de cac dong sau van kiem duoc va tra 400 thay vi 500.
                await tx.CreateSavepointAsync("row", ct);
                var request = new CreateReadingRequest(roomId, row.Month, row.UtilityType, row.Previous, row.Current, row.ReadingDate);
                var result = await readings.CreateCoreAsync(request, readerId, ReadingSource.XmlImport, ct);

                string? error = null, rule = null;
                if (!result.IsSuccess) (error, rule) = (result.Title ?? "Dong khong hop le.", result.RuleCode);
                else if (result.Value!.TariffCode != row.TariffCode || result.Value.UnitPrice != row.UnitPrice)
                    // BR-18: tariff ghi trong file phai dung tariff dang hieu luc cua thang (D-65)
                    (error, rule) = ($"Tariff trong file ({row.TariffCode}, {row.UnitPrice}) khac tariff hieu luc thang {row.Month} ({result.Value.TariffCode}, {result.Value.UnitPrice}) (BR-18).", "BR-18");

                if (error is null) { await tx.ReleaseSavepointAsync("row", ct); continue; }

                await tx.RollbackToSavepointAsync("row", ct);
                db.ChangeTracker.Clear();
                Fail(error, rule);
                failedChains.Add((roomId, row.UtilityType));
            }

            if (errors.Count > 0)
            {
                await tx.RollbackAsync(ct);
                db.ChangeTracker.Clear();
                return Failed(errors.OrderBy(e => e.Line).ToList());
            }

            await tx.CommitAsync(ct);
            return new(rows.Count, []);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            throw;
        }
    }

    /// <summary>Cat danh sach loi o MaxErrors, them 1 dong bao so loi con lai (D-70).</summary>
    private static ReadingImportResult Failed(List<ReadingImportError> errors)
    {
        if (errors.Count <= MaxErrors) return new(0, errors);
        var shown = errors.Take(MaxErrors).ToList();
        shown.Add(new(errors[MaxErrors].Stage, null, null, null, $"Con {errors.Count - MaxErrors} loi khac khong hien thi."));
        return new(0, shown);
    }

    /// <summary>Buoc Schema: doc XML co kiem XSD, gom moi loi kem dong/cot/path. Khong cham DB.</summary>
    private async Task<(List<Row> Rows, List<ReadingImportError> Errors)> ParseAsync(Stream xml, CancellationToken ct)
    {
        // Doc toi da MaxBytes + 1 de biet file qua lon ma khong nap het vao bo nho
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int n;
        while ((n = await xml.ReadAsync(chunk, ct)) > 0)
        {
            buffer.Write(chunk, 0, n);
            if (buffer.Length > MaxBytes)
                return ([], [new("File", null, null, null, $"File vuot qua {MaxBytes / 1024} KB.")]);
        }
        buffer.Position = 0;

        var issues = new List<SchemaIssue>();
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,   // chan XXE / billion laughs
            XmlResolver = null,
            ValidationType = ValidationType.Schema,
            Schemas = schema.Set,
            // Giu co mac dinh ProcessIdentityConstraints de xs:unique (dong trung trong file) duoc kiem
            ValidationFlags = XmlSchemaValidationFlags.ProcessIdentityConstraints
                            | XmlSchemaValidationFlags.AllowXmlAttributes
                            | XmlSchemaValidationFlags.ReportValidationWarnings,
        };
        settings.ValidationEventHandler += (sender, e) =>
        {
            var reader = sender as XmlReader;
            issues.Add(new(e.Exception?.LineNumber, e.Exception?.LinePosition,
                reader?.LocalName is { Length: > 0 } name ? name : null, reader?.NodeType == XmlNodeType.Attribute, e.Message));
        };

        XDocument doc;
        try
        {
            using var reader = XmlReader.Create(buffer, settings);
            doc = XDocument.Load(reader, LoadOptions.SetLineInfo);
        }
        catch (XmlException ex)
        {
            var errors = issues.Select(i => new ReadingImportError("Schema", i.Line, i.Position, null, i.Message)).ToList();
            errors.Add(new("Schema", ex.LineNumber, ex.LinePosition, null, ex.Message));
            return ([], errors);
        }
        if (issues.Count > 0)
            return ([], issues.Select(i => new ReadingImportError("Schema", i.Line, i.Position, PathOf(doc, i), i.Message)).ToList());

        var rows = doc.Root!.Elements(Ns + "Reading").Select((e, i) =>
        {
            var info = (IXmlLineInfo)e;
            string Text(string name) => e.Element(Ns + name)!.Value.Trim();
            decimal Num(string text) => decimal.Parse(text, NumberStyles.Number, CultureInfo.InvariantCulture);
            return new Row(i + 1, info.LineNumber, info.LinePosition,
                Text("BuildingCode"), Text("RoomNumber"), Text("Month")[..7], Text("UtilityType"),
                Num(Text("PreviousReading")), Num(Text("CurrentReading")),
                e.Element(Ns + "Tariff")!.Attribute("code")!.Value, Num(e.Element(Ns + "Tariff")!.Attribute("unitPrice")!.Value),
                e.Element(Ns + "Reader")!.Attribute("staffCode")!.Value,
                DateOnly.ParseExact(Text("ReadingDate")[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture));
        }).ToList();
        return (rows, []);
    }

    /// <summary>Path cung kieu voi loi Business, vd /UtilityReadingBatch/Reading[2]/UtilityType hoac .../Tariff/@unitPrice.</summary>
    private static string? PathOf(XDocument doc, SchemaIssue issue)
    {
        if (issue.Name is null || issue.Line is null) return null;
        static bool At(IXmlLineInfo x, SchemaIssue i) => x.LineNumber == i.Line && x.LinePosition <= i.Position;

        if (issue.IsAttribute)
        {
            var attr = doc.Descendants().Attributes()
                .Where(a => a.Name.LocalName == issue.Name && At(a, issue))
                .OrderByDescending(a => ((IXmlLineInfo)a).LinePosition).FirstOrDefault();
            return attr is null ? null : $"{ElementPath(attr.Parent!)}/@{attr.Name.LocalName}";
        }

        var element = doc.Descendants()
            .Where(x => x.Name.LocalName == issue.Name && At(x, issue))
            .OrderByDescending(x => ((IXmlLineInfo)x).LinePosition).FirstOrDefault();
        return element is null ? null : ElementPath(element);
    }

    private static string ElementPath(XElement element) =>
        string.Concat(element.AncestorsAndSelf().Reverse().Select(x =>
            x.Name.LocalName == "Reading"
                ? $"/Reading[{x.ElementsBeforeSelf(x.Name).Count() + 1}]"
                : $"/{x.Name.LocalName}"));
}
