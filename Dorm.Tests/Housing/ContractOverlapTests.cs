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
    public void BR11_Overlapping_expression_matches_pure_function(string start, string end, bool expected)
    {
        var contract = new Contract { StartDate = S, EndDate = E, Status = ContractStatus.Active };
        ContractOverlap.Overlapping(DateOnly.Parse(start), DateOnly.Parse(end)).Compile()(contract)
            .Should().Be(expected);
    }

    [Theory]
    [InlineData("2026-11-16", "2026-12-31", false)] // phan da cat: trong
    [InlineData("2026-11-15", "2026-12-31", true)]  // dung ngay terminatedAt: con o
    [InlineData("2026-11-10", "2026-11-12", true)]
    public void BR15_Terminated_contract_keeps_the_place_until_its_cut_end_date(string start, string end, bool expected)
    {
        // Terminate ngay 15/11 -> EndDate = 15/11, Status = Terminated (D-90).
        var terminated = new Contract { StartDate = S, EndDate = new(2026, 11, 15), Status = ContractStatus.Terminated };
        ContractOverlap.Overlapping(DateOnly.Parse(start), DateOnly.Parse(end)).Compile()(terminated).Should().Be(expected);
    }

    [Theory]
    [InlineData("2026-10-31", false)]
    [InlineData("2026-11-01", true)]  // ngay dau
    [InlineData("2026-11-15", true)]
    [InlineData("2026-11-30", true)]  // ngay cuoi
    [InlineData("2026-12-01", false)]
    public void BR06_CoveringDay_includes_first_and_last_day(string day, bool expected)
    {
        var contract = new Contract { StartDate = S, EndDate = E, Status = ContractStatus.Active };
        ContractOverlap.CoveringDay(DateOnly.Parse(day)).Compile()(contract).Should().Be(expected);
    }
}
