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
public class ReadingImportService(AppDbContext db, TimeProvider clock, ReadingXmlSchema schema) : IReadingImportService
{
    /// <summary>Gioi han kich thuoc file (ke hoach muc 7).</summary>
    public const int MaxBytes = 1024 * 1024;

    private static readonly XNamespace Ns = ReadingXmlSchema.Namespace;

    private sealed record Row(int Index, int Line, int Position, string BuildingCode, string RoomNumber, string Month,
        string UtilityType, decimal Previous, decimal Current, string TariffCode, decimal UnitPrice, string StaffCode, DateOnly ReadingDate);

    public async Task<ReadingImportResult> ImportAsync(Stream xml, CancellationToken ct = default)
    {
        var (rows, schemaErrors) = await ParseAsync(xml, ct);
        if (schemaErrors.Count > 0) return new(0, schemaErrors);

        var errors = new List<ReadingImportError>();
        var service = new ReadingService(db, clock);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            // Thang cu truoc de file co the chua chuoi thang lien tiep cua cung 1 phong (BR-21)
            foreach (var row in rows.OrderBy(r => r.Month, StringComparer.Ordinal).ThenBy(r => r.Index))
            {
                var path = $"/UtilityReadingBatch/Reading[{row.Index}]";
                void Fail(string message, string? rule) => errors.Add(new("Business", row.Line, row.Position, path, message, rule));

                var room = await db.Rooms.AsNoTracking()
                    .Where(r => r.RoomNumber == row.RoomNumber && r.Building.Code == row.BuildingCode)
                    .Select(r => (int?)r.Id).FirstOrDefaultAsync(ct);
                if (room is null) { Fail($"Khong tim thay phong {row.BuildingCode}-{row.RoomNumber}.", null); continue; }

                var reader = await db.Users.AsNoTracking()
                    .Where(u => u.StaffCode == row.StaffCode).Select(u => (int?)u.Id).FirstOrDefaultAsync(ct);
                if (reader is null) { Fail($"Khong tim thay nhan vien co ma {row.StaffCode} (BR-22).", "BR-22"); continue; }

                var request = new CreateReadingRequest(room.Value, row.Month, row.UtilityType, row.Previous, row.Current, row.ReadingDate);
                var result = await service.CreateCoreAsync(request, reader.Value, ReadingSource.XmlImport, ct);
                if (!result.IsSuccess) { Fail(result.Title ?? "Dong khong hop le.", result.RuleCode); continue; }

                // BR-18: tariff ghi trong file phai dung tariff dang hieu luc cua thang
                var saved = result.Value!;
                if (saved.TariffCode != row.TariffCode || saved.UnitPrice != row.UnitPrice)
                    Fail($"Tariff trong file ({row.TariffCode}, {row.UnitPrice}) khac tariff hieu luc thang {row.Month} ({saved.TariffCode}, {saved.UnitPrice}) (BR-18).", "BR-18");
            }

            if (errors.Count > 0)
            {
                await tx.RollbackAsync(ct);
                db.ChangeTracker.Clear();
                return new(0, errors.OrderBy(e => e.Line).ToList());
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

    /// <summary>Buoc Schema: doc XML co kiem XSD, gom moi loi kem dong/cot. Khong cham DB.</summary>
    private async Task<(List<Row> Rows, List<ReadingImportError> Errors)> ParseAsync(Stream xml, CancellationToken ct)
    {
        var errors = new List<ReadingImportError>();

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
            errors.Add(new("Schema", e.Exception?.LineNumber, e.Exception?.LinePosition,
                (sender as XmlReader)?.LocalName is { Length: > 0 } name ? name : null, e.Message));

        XDocument doc;
        try
        {
            using var reader = XmlReader.Create(buffer, settings);
            doc = XDocument.Load(reader, LoadOptions.SetLineInfo);
        }
        catch (XmlException ex)
        {
            errors.Add(new("Schema", ex.LineNumber, ex.LinePosition, null, ex.Message));
            return ([], errors);
        }
        if (errors.Count > 0) return ([], errors);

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
        return (rows, errors);
    }
}
