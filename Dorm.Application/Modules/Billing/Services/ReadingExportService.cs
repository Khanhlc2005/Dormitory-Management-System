using System.Globalization;
using System.Xml.Linq;
using System.Xml.Schema;
using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Application.Modules.Billing.Validators;
using Dorm.Application.Modules.Billing.Xml;
using Dorm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Application.Modules.Billing.Services;

public interface IReadingExportService
{
    Task<BillingResult<ReadingExportFile>> ExportAsync(ReadingExportQuery query, CancellationToken ct = default);
}

/// <summary>
/// UC11 - Xuat chi so 1 thang ra XML cung XSD voi UC10 (file xuat ra import lai duoc).
/// Kiem lai bang XSD truoc khi tra; khong dat XSD thi khong tra file (D-81).
/// </summary>
public class ReadingExportService(AppDbContext db, TimeProvider clock, ReadingXmlSchema schema) : IReadingExportService
{
    /// <summary>Bang maxOccurs cua Reading trong XSD (D-69).</summary>
    public const int MaxRows = 500;

    private static readonly XNamespace Ns = ReadingXmlSchema.Namespace;

    public async Task<BillingResult<ReadingExportFile>> ExportAsync(ReadingExportQuery query, CancellationToken ct = default)
    {
        MonthText.TryParse(query.Month, out var month); // validator da kiem dinh dang
        var q = db.UtilityReadings.AsNoTracking().Where(r => r.Month == month);
        if (query.BuildingId is { } buildingId) q = q.Where(r => r.Room.BuildingId == buildingId);

        var rows = await q
            .OrderBy(r => r.Room.Building.Code).ThenBy(r => r.Room.RoomNumber).ThenBy(r => r.UtilityType)
            .Select(r => new
            {
                BuildingCode = r.Room.Building.Code, r.Room.RoomNumber, r.UtilityType, r.PreviousReading, r.CurrentReading,
                TariffCode = r.Tariff.Code, r.Tariff.UnitPrice, r.Reader.StaffCode, r.ReadingDate,
            })
            .Take(MaxRows + 1).ToListAsync(ct);

        if (rows.Count == 0)
            return BillingResult<ReadingExportFile>.NotFound($"No readings found for {MonthText.Format(month)}.");
        if (rows.Count > MaxRows)
            return BillingResult<ReadingExportFile>.Conflict(
                $"More than {MaxRows} readings; filter by buildingId to export one building at a time (D-69).");

        // BR-22 / XSD: nguoi ghi phai co StaffCode; bao ro phong va loai chi so dau tien bi thieu
        if (rows.FirstOrDefault(r => string.IsNullOrEmpty(r.StaffCode)) is { } noCode)
            return BillingResult<ReadingExportFile>.Conflict(
                $"{noCode.UtilityType} reading of room {noCode.BuildingCode}-{noCode.RoomNumber}: the reader has no StaffCode, so the XML cannot be exported (BR-22).", "BR-22");

        var doc = new XDocument(new XDeclaration("1.0", "UTF-8", null),
            new XElement(Ns + "UtilityReadingBatch",
                new XAttribute("exportedAt", clock.GetUtcNow().UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss'Z'", CultureInfo.InvariantCulture)),
                rows.Select(r => new XElement(Ns + "Reading",
                    new XElement(Ns + "BuildingCode", r.BuildingCode),
                    new XElement(Ns + "RoomNumber", r.RoomNumber),
                    new XElement(Ns + "Month", MonthText.Format(month)),
                    new XElement(Ns + "UtilityType", r.UtilityType.ToString()),
                    new XElement(Ns + "PreviousReading", Number(r.PreviousReading)),
                    new XElement(Ns + "CurrentReading", Number(r.CurrentReading)),
                    new XElement(Ns + "Tariff", new XAttribute("code", r.TariffCode), new XAttribute("unitPrice", r.UnitPrice.ToString("0", CultureInfo.InvariantCulture))),
                    new XElement(Ns + "Reader", new XAttribute("staffCode", r.StaffCode ?? "")),
                    new XElement(Ns + "ReadingDate", r.ReadingDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))))));

        // Kiem lai bang XSD truoc khi tra (ke hoach muc 7), vd nguoi ghi chua co StaffCode
        var errors = new List<string>();
        doc.Validate(schema.Set, (_, e) => errors.Add(e.Message));
        if (errors.Count > 0)
            return BillingResult<ReadingExportFile>.Conflict(
                $"The data does not pass the XSD and cannot be exported (D-81): {string.Join(" | ", errors.Distinct().Take(5))}");

        var content = doc.Declaration + Environment.NewLine + doc.ToString();
        var name = query.BuildingId is { } b ? $"readings-{MonthText.Format(month)}-building-{b}.xml" : $"readings-{MonthText.Format(month)}.xml";
        return BillingResult<ReadingExportFile>.Ok(new ReadingExportFile(name, System.Text.Encoding.UTF8.GetBytes(content), rows.Count));
    }

    /// <summary>Toi da 2 so le, dau cham (xs:decimal). Khop cot numeric(12,2) va fractionDigits=2 trong XSD; doi mot cho thi doi ca ba.</summary>
    private static string Number(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
