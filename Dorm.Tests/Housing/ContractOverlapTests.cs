using Dorm.Application.Modules.Housing.Services;
using Dorm.Infrastructure.Modules.Housing.Entities;
using FluentAssertions;

namespace Dorm.Tests.Housing;

/// <summary>BR-11 / BR-06: bang "Vi du ca bien" trong business rules. Hop dong co san [2026-11-01, 2026-11-30].</summary>
public class ContractOverlapTests
{
    private static readonly DateOnly S = new(2026, 11, 1), E = new(2026, 11, 30);

    [Theory]
    [InlineData("2026-10-01", "2026-11-01", true)]  // trung dung ngay dau
    [InlineData("2026-11-30", "2026-12-31", true)]  // trung dung ngay cuoi
    [InlineData("2026-11-10", "2026-11-20", true)]  // long ben trong
    [InlineData("2026-10-01", "2026-12-31", true)]  // bao trum
    [InlineData("2026-10-01", "2026-10-31", false)] // ke truoc
    [InlineData("2026-12-01", "2026-12-31", false)] // ke sau
    public void BR11_Overlaps_edge_cases(string start, string end, bool expected)
    {
        var (s, e) = (DateOnly.Parse(start), DateOnly.Parse(end));
        ContractOverlap.Overlaps(S, E, s, e).Should().Be(expected);
        ContractOverlap.Overlaps(s, e, S, E).Should().Be(expected, "trung la quan he doi xung");
    }

    [Theory]
    [InlineData("2026-10-01", "2026-11-01", true)]
    [InlineData("2026-11-30", "2026-12-31", true)]
    [InlineData("2026-10-01", "2026-10-31", false)]
    [InlineData("2026-12-01", "2026-12-31", false)]
    public void BR11_ActiveOverlapping_expression_matches_pure_function(string start, string end, bool expected)
    {
        var contract = new Contract { StartDate = S, EndDate = E, Status = ContractStatus.Active };
        ContractOverlap.ActiveOverlapping(DateOnly.Parse(start), DateOnly.Parse(end)).Compile()(contract)
            .Should().Be(expected);
    }

    [Fact]
    public void BR11_Terminated_contract_does_not_block_the_freed_days()
    {
        // Hop dong bi Terminate ngay 15/11 -> EndDate = 15/11, Status = Terminated.
        var terminated = new Contract { StartDate = S, EndDate = new(2026, 11, 15), Status = ContractStatus.Terminated };
        ContractOverlap.ActiveOverlapping(new(2026, 11, 16), new(2026, 12, 31)).Compile()(terminated).Should().BeFalse();
        // Ke ca khoang trung voi phan da cat, hop dong Terminated khong con tinh.
        ContractOverlap.ActiveOverlapping(new(2026, 11, 10), new(2026, 11, 20)).Compile()(terminated).Should().BeFalse();
    }

    [Theory]
    [InlineData("2026-10-31", false)]
    [InlineData("2026-11-01", true)]  // ngay dau
    [InlineData("2026-11-15", true)]
    [InlineData("2026-11-30", true)]  // ngay cuoi
    [InlineData("2026-12-01", false)]
    public void BR06_ActiveOn_includes_first_and_last_day(string day, bool expected)
    {
        var contract = new Contract { StartDate = S, EndDate = E, Status = ContractStatus.Active };
        ContractOverlap.ActiveOn(DateOnly.Parse(day)).Compile()(contract).Should().Be(expected);
    }
}
