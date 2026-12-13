using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Application.Modules.Billing.Services;
using Dorm.Application.Modules.Billing.Validators;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Billing.Entities;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Tests.Billing;

/// <summary>Xem hoa don, UC13 huy (BR-31), UC14 thanh toan (BR-32 -> BR-35).</summary>
public class InvoicePaymentTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    // Hom nay 10/12/2026 12:00 gio VN
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 5, 0, 0, TimeSpan.Zero);
    private static readonly TimeProvider Clock = new FixedTimeProvider(Now);
    private static readonly SemaphoreSlim SeedLock = new(1, 1);

    private sealed record Ctx(AppDbContext Db, InvoiceService Invoices, PaymentService Payments, int FinanceId);

    private async Task<Ctx> NewCtxAsync()
    {
        var db = pg.NewContext();
        await SeedLock.WaitAsync();
        try { await db.Database.MigrateAsync(); }
        finally { SeedLock.Release(); }

        var k = Key();
        var finance = new AppUser { UserName = $"f{k}@dorm.test", Email = $"f{k}@dorm.test", FullName = "Finance", IsActive = true };
        db.Users.Add(finance);
        await db.SaveChangesAsync();
        var invoices = new InvoiceService(db, Clock);
        return new Ctx(db, invoices, new PaymentService(db, Clock, invoices), finance.Id);
    }

    private static string Key() => Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

    /// <summary>Hoa don 1.000.000 d thang 11/2026, lap 01/12, han 11/12 (mac dinh). Tra ve (hoa don, userId cua cu dan).</summary>
    private static async Task<(Invoice Invoice, int ResidentUserId)> InvoiceAsync(Ctx c, DateOnly? issue = null, DateOnly? due = null)
    {
        var k = Key();
        var building = new Building { Code = $"B{k}", Name = "Test" };
        var room = new Room { Building = building, RoomNumber = "101", Floor = 1, Capacity = 4, MonthlyRentPerBed = 1_000_000 };
        var user = new AppUser { UserName = $"r{k}@dorm.test", Email = $"r{k}@dorm.test", FullName = $"Resident {k}" };
        var resident = new Resident
        {
            User = user, StudentCode = $"S{k}", FullName = $"Resident {k}", DateOfBirth = new(2005, 1, 1),
            Phone = "0900000000", Email = $"s{k}@dorm.test", Status = ResidentStatus.Approved,
        };
        var bed = new Bed { Room = room, BedCode = $"B{k}"[..6] };
        var contract = new Contract { Resident = resident, Bed = bed, StartDate = new(2026, 9, 1), EndDate = new(2027, 6, 30), MonthlyRent = 1_000_000 };
        c.Db.AddRange(building, room, user, resident, bed, contract);
        await c.Db.SaveChangesAsync();

        var issueDate = issue ?? new DateOnly(2026, 12, 1);
        var invoice = new Invoice
        {
            InvoiceNo = $"INV-T-{k}", ContractId = contract.Id, ResidentId = resident.Id, RoomId = room.Id,
            Month = new(2026, 11, 1), IssueDate = issueDate, DueDate = due ?? issueDate.AddDays(10), TotalAmount = 1_000_000,
        };
        invoice.Lines.Add(new InvoiceLine { LineType = InvoiceLineType.Rent, Description = "Tien phong", Quantity = 1, UnitPrice = 1_000_000, Amount = 1_000_000 });
        c.Db.Invoices.Add(invoice);
        await c.Db.SaveChangesAsync();
        c.Db.ChangeTracker.Clear();
        return (invoice, user.Id);
    }

    private static CreatePaymentRequest Cash(decimal amount, DateTime? paidAt = null) => new(amount, "Cash", null, paidAt);

    [DockerFact]
    public async Task BR32_BR33_partial_then_full_payment_updates_status()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var (invoice, _) = await InvoiceAsync(c);

        var partial = await c.Payments.AddAsync(invoice.Id, Cash(400_000), c.FinanceId);
        partial.Value!.Invoice.Status.Should().Be("PartiallyPaid");
        partial.Value.Invoice.Balance.Should().Be(600_000);

        var full = await c.Payments.AddAsync(invoice.Id, new(600_000, "BankTransfer", "VCB-123", null), c.FinanceId);
        full.Value!.Invoice.Status.Should().Be("Paid");
        full.Value.Payments.Should().HaveCount(2);
        full.Value.Payments.Should().Contain(p => p.Method == "BankTransfer" && p.ReferenceNo == "VCB-123");
    }

    [DockerFact]
    public async Task BR33_amount_over_balance_is_rejected()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var (invoice, _) = await InvoiceAsync(c);
        await c.Payments.AddAsync(invoice.Id, Cash(900_000), c.FinanceId);

        var result = await c.Payments.AddAsync(invoice.Id, Cash(100_001), c.FinanceId);

        result.StatusCode.Should().Be(409);
        result.RuleCode.Should().Be("BR-33");
        (await c.Db.Invoices.AsNoTracking().SingleAsync(i => i.Id == invoice.Id)).PaidAmount.Should().Be(900_000);
    }

    [DockerFact]
    public async Task BR34_paid_at_must_be_between_issue_date_and_now()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var (invoice, _) = await InvoiceAsync(c);

        // 30/11 23:00 gio VN = 30/11 16:00 UTC, truoc ngay lap 01/12
        var early = await c.Payments.AddAsync(invoice.Id, Cash(1, new DateTime(2026, 11, 30, 16, 0, 0, DateTimeKind.Utc)), c.FinanceId);
        early.StatusCode.Should().Be(400);
        early.RuleCode.Should().Be("BR-34");

        var future = await c.Payments.AddAsync(invoice.Id, Cash(1, Now.UtcDateTime.AddMinutes(1)), c.FinanceId);
        future.StatusCode.Should().Be(400);
        future.RuleCode.Should().Be("BR-34");

        // 30/11 17:00 UTC = 01/12 00:00 gio VN -> hop le
        (await c.Payments.AddAsync(invoice.Id, Cash(1, new DateTime(2026, 11, 30, 17, 0, 0, DateTimeKind.Utc)), c.FinanceId))
            .IsSuccess.Should().BeTrue();
    }

    [DockerFact]
    public async Task BR31_cancel_unpaid_invoice_with_reason()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var (invoice, _) = await InvoiceAsync(c);

        var result = await c.Invoices.CancelAsync(invoice.Id, new CancelInvoiceRequest("Sai chi so"));

        result.Value!.Invoice.Status.Should().Be("Cancelled");
        result.Value.Invoice.CancelReason.Should().Be("Sai chi so");
        (await c.Db.Invoices.AsNoTracking().AnyAsync(i => i.Id == invoice.Id)).Should().BeTrue("hoa don huy khong bi xoa");

        var again = await c.Invoices.CancelAsync(invoice.Id, new CancelInvoiceRequest("lan 2"));
        again.StatusCode.Should().Be(409);
    }

    [DockerFact]
    public async Task BR31_invoice_with_payment_cannot_be_cancelled_and_BR34_cancelled_cannot_be_paid()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var (paid, _) = await InvoiceAsync(c);
        await c.Payments.AddAsync(paid.Id, Cash(1_000), c.FinanceId);

        var cancel = await c.Invoices.CancelAsync(paid.Id, new CancelInvoiceRequest("x"));
        cancel.StatusCode.Should().Be(409);
        cancel.RuleCode.Should().Be("BR-31");

        var (cancelled, _) = await InvoiceAsync(c);
        await c.Invoices.CancelAsync(cancelled.Id, new CancelInvoiceRequest("x"));
        var pay = await c.Payments.AddAsync(cancelled.Id, Cash(1_000), c.FinanceId);
        pay.StatusCode.Should().Be(409);
        pay.RuleCode.Should().Be("BR-34");
    }

    [DockerFact]
    public async Task BR32_overdue_is_computed_not_stored()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var (overdue, _) = await InvoiceAsync(c, new(2026, 11, 25), new(2026, 12, 5));
        var (notDue, _) = await InvoiceAsync(c);
        var (paid, _) = await InvoiceAsync(c, new(2026, 11, 25), new(2026, 12, 5));
        await c.Payments.AddAsync(paid.Id, Cash(1_000_000), c.FinanceId);

        var staff = new InvoiceViewer(c.FinanceId, false);
        var list = await c.Invoices.ListAsync(new InvoiceListQuery { Overdue = true, PageSize = 100 }, staff);

        list.Items.Should().Contain(i => i.Id == overdue.Id && i.IsOverdue && i.Status == "Unpaid");
        list.Items.Should().NotContain(i => i.Id == notDue.Id || i.Id == paid.Id);
    }

    [DockerFact]
    public async Task Resident_sees_only_own_invoices_and_gets_403_for_others()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var (mine, myUserId) = await InvoiceAsync(c);
        var (other, _) = await InvoiceAsync(c);
        var me = new InvoiceViewer(myUserId, IsResident: true);

        var list = await c.Invoices.ListAsync(new InvoiceListQuery { PageSize = 100 }, me);
        list.Items.Should().ContainSingle().Which.Id.Should().Be(mine.Id);

        (await c.Invoices.GetAsync(mine.Id, me)).Value!.Lines.Should().ContainSingle();
        (await c.Invoices.GetAsync(other.Id, me)).StatusCode.Should().Be(403);
        (await c.Invoices.GetAsync(int.MaxValue, me)).StatusCode.Should().Be(404);
    }

    private (AppDbContext Db, InvoiceService Invoices, PaymentService Payments) Second()
    {
        var db = pg.NewContext();
        var invoices = new InvoiceService(db, Clock);
        return (db, invoices, new PaymentService(db, Clock, invoices));
    }

    [DockerFact]
    public async Task D77_concurrent_payments_never_exceed_balance()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var (invoice, _) = await InvoiceAsync(c);
        var other = Second(); await using var __ = other.Db;

        var results = await Task.WhenAll(
            c.Payments.AddAsync(invoice.Id, Cash(600_000), c.FinanceId),
            other.Payments.AddAsync(invoice.Id, Cash(600_000), c.FinanceId));

        results.Count(r => r.IsSuccess).Should().Be(1);
        results.Single(r => !r.IsSuccess).RuleCode.Should().Be("BR-33");
        (await c.Db.Invoices.AsNoTracking().SingleAsync(i => i.Id == invoice.Id)).PaidAmount.Should().Be(600_000);
    }

    [DockerFact]
    public async Task BR31_concurrent_cancel_and_payment_never_leave_paid_cancelled_invoice()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var (invoice, _) = await InvoiceAsync(c);
        var other = Second(); await using var __ = other.Db;

        await Task.WhenAll(
            c.Invoices.CancelAsync(invoice.Id, new CancelInvoiceRequest("dong thoi")),
            other.Payments.AddAsync(invoice.Id, Cash(1_000), c.FinanceId));

        var saved = await c.Db.Invoices.AsNoTracking().Include(i => i.Payments).SingleAsync(i => i.Id == invoice.Id);
        (saved.Status == InvoiceStatus.Cancelled && (saved.PaidAmount > 0 || saved.Payments.Count > 0))
            .Should().BeFalse("hoa don huy khong duoc co thanh toan (BR-31, BR-34)");
    }

    [DockerFact]
    public async Task BR34_future_paid_at_is_400_even_when_amount_exceeds_balance()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var (invoice, _) = await InvoiceAsync(c);

        var result = await c.Payments.AddAsync(invoice.Id, Cash(2_000_000, Now.UtcDateTime.AddHours(1)), c.FinanceId);

        result.StatusCode.Should().Be(400);
        result.RuleCode.Should().Be("BR-34");
    }

    [DockerFact]
    public async Task Payment_list_filters_by_vietnam_dates_inclusive()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var (invoice, _) = await InvoiceAsync(c);
        await c.Payments.AddAsync(invoice.Id, Cash(1, new DateTime(2026, 11, 30, 17, 30, 0, DateTimeKind.Utc)), c.FinanceId); // 01/12 00:30 VN
        await c.Payments.AddAsync(invoice.Id, Cash(2, new DateTime(2026, 12, 5, 16, 30, 0, DateTimeKind.Utc)), c.FinanceId);  // 05/12 23:30 VN
        await c.Payments.AddAsync(invoice.Id, Cash(3, new DateTime(2026, 12, 5, 17, 10, 0, DateTimeKind.Utc)), c.FinanceId);  // 06/12 00:10 VN

        var list = await c.Payments.ListAsync(new PaymentListQuery { From = new(2026, 12, 1), To = new(2026, 12, 5), PageSize = 100 });

        list.Items.Where(p => p.InvoiceId == invoice.Id).Select(p => p.Amount).Should().BeEquivalentTo(new[] { 1m, 2m });
    }

    [Theory]
    [InlineData("Unpaid", 0, "2026-12-09", true)]
    [InlineData("Unpaid", 0, "2026-12-10", false)]
    [InlineData("PartiallyPaid", 500, "2026-12-01", true)]
    [InlineData("Paid", 1000, "2026-12-01", false)]
    [InlineData("Cancelled", 0, "2026-12-01", false)]
    public void BR32_overdue_expression_and_in_memory_check_agree(string status, int paid, string due, bool expected)
    {
        var invoice = new Invoice
        {
            Status = Enum.Parse<InvoiceStatus>(status), PaidAmount = paid, TotalAmount = 1000, DueDate = DateOnly.Parse(due),
        };
        var today = new DateOnly(2026, 12, 10);

        InvoiceService.IsOverdue(invoice, today).Should().Be(expected);
        InvoiceService.IsOverdueExpr(today).Compile()(invoice).Should().Be(expected);
    }

    [Fact]
    public void Payment_list_from_after_to_is_invalid()
    {
        new PaymentListQueryValidator().Validate(new PaymentListQuery { From = new(2026, 12, 5), To = new(2026, 12, 1) })
            .IsValid.Should().BeFalse();
    }

    [Theory]
    [InlineData(0, "Cash", null, false)]
    [InlineData(1000.5, "Cash", null, false)]
    [InlineData(1000, "Card", null, false)]
    [InlineData(1000, "BankTransfer", null, false)]
    [InlineData(1000, "BankTransfer", "VCB-1", true)]
    [InlineData(1000, "Cash", null, true)]
    public void BR33_BR34_payment_request_validation(double amount, string method, string? reference, bool valid)
    {
        new CreatePaymentRequestValidator().Validate(new CreatePaymentRequest((decimal)amount, method, reference, null))
            .IsValid.Should().Be(valid);
    }

    [Fact]
    public void BR31_cancel_requires_reason()
    {
        new CancelInvoiceRequestValidator().Validate(new CancelInvoiceRequest(" ")).IsValid.Should().BeFalse();
        new CancelInvoiceRequestValidator().Validate(new CancelInvoiceRequest("Sai chi so")).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("dueDate", "desc", true)]
    [InlineData("amount", null, false)]
    [InlineData(null, "up", false)]
    public void Invoice_list_query_follows_crud_pattern(string? sort, string? order, bool valid)
    {
        new InvoiceListQueryValidator().Validate(new InvoiceListQuery { Sort = sort, Order = order }).IsValid.Should().Be(valid);
    }
}
