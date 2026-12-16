using Dorm.Application.Modules.Service.Dtos;
using Dorm.Application.Modules.Service.Services;
using Dorm.Application.Modules.Service.Validators;
using Dorm.Infrastructure.Modules.Service.Entities;
using FluentAssertions;

namespace Dorm.Tests.Service;

public class ServiceUnitTests
{
    [Theory]
    // Valid transitions (BR-37)
    [InlineData(RepairStatus.Submitted, "assign", true)]
    [InlineData(RepairStatus.Assigned, "assign", true)]
    [InlineData(RepairStatus.InProgress, "assign", true)]
    [InlineData(RepairStatus.Assigned, "start", true)]
    [InlineData(RepairStatus.InProgress, "complete", true)]
    [InlineData(RepairStatus.Submitted, "reject", true)]
    [InlineData(RepairStatus.Submitted, "cancel", true)]
    // Invalid transitions (BR-37)
    [InlineData(RepairStatus.Submitted, "start", false)]
    [InlineData(RepairStatus.Submitted, "complete", false)]
    [InlineData(RepairStatus.Assigned, "complete", false)]
    [InlineData(RepairStatus.Assigned, "reject", false)]
    [InlineData(RepairStatus.Assigned, "cancel", false)]
    [InlineData(RepairStatus.InProgress, "start", false)]
    [InlineData(RepairStatus.InProgress, "reject", false)]
    [InlineData(RepairStatus.InProgress, "cancel", false)]
    [InlineData(RepairStatus.Completed, "assign", false)]
    [InlineData(RepairStatus.Completed, "start", false)]
    [InlineData(RepairStatus.Completed, "complete", false)]
    [InlineData(RepairStatus.Completed, "reject", false)]
    [InlineData(RepairStatus.Completed, "cancel", false)]
    [InlineData(RepairStatus.Rejected, "assign", false)]
    [InlineData(RepairStatus.Rejected, "start", false)]
    [InlineData(RepairStatus.Cancelled, "assign", false)]
    [InlineData(RepairStatus.Cancelled, "start", false)]
    public void BR37_state_machine_transition_matrix(RepairStatus from, string action, bool expected)
    {
        ReportCalculations.CanTransition(from, action).Should().Be(expected);
    }

    [Theory]
    [InlineData(61, 68, 89.7)]
    [InlineData(4, 4, 100.0)]
    [InlineData(0, 10, 0.0)]
    [InlineData(0, 0, null)]
    [InlineData(5, 0, null)]
    public void OccupancyRate_handles_normal_and_zero_usable_capacity(int occupied, int usable, double? expected)
    {
        var result = ReportCalculations.CalculateOccupancyRate(occupied, usable);
        result.Should().Be(expected.HasValue ? (decimal)expected.Value : null);
    }

    [Fact]
    public void OpenRepairs_counts_only_submitted_assigned_inprogress()
    {
        var statuses = new[]
        {
            RepairStatus.Submitted,
            RepairStatus.Assigned,
            RepairStatus.InProgress,
            RepairStatus.Completed,
            RepairStatus.Rejected,
            RepairStatus.Cancelled,
            RepairStatus.Submitted
        };

        ReportCalculations.CountOpenRepairs(statuses).Should().Be(4);
    }

    [Theory]
    [InlineData(182, 100.0, true, "High")]
    [InlineData(40, 100.0, true, "Low")]
    [InlineData(0, 100.0, true, "Zero")]
    [InlineData(0, null, true, "Zero")]
    [InlineData(0, null, false, null)]
    [InlineData(100, 100.0, true, null)]
    public void AbnormalUsage_classification_matches_formula(
        decimal consumption, double? avg, bool occupied, string? expectedFlag)
    {
        var flag = ReportCalculations.ClassifyAbnormalUsage(
            consumption,
            avg.HasValue ? (decimal)avg.Value : null,
            occupied);

        flag.Should().Be(expectedFlag);
    }

    [Fact]
    public void Repair_validators_enforce_BR36_and_action_rules()
    {
        var createValidator = new CreateRepairRequestValidator();
        createValidator.Validate(new CreateRepairRequest(0, "", new string('x', 1001))).IsValid.Should().BeFalse();
        createValidator.Validate(new CreateRepairRequest(1, new string('A', 101), "ok")).IsValid.Should().BeFalse();
        createValidator.Validate(new CreateRepairRequest(1, "Valid title", "Valid description")).IsValid.Should().BeTrue();

        var statusValidator = new ChangeRepairStatusRequestValidator();
        statusValidator.Validate(new ChangeRepairStatusRequest("InvalidAction")).IsValid.Should().BeFalse();
        statusValidator.Validate(new ChangeRepairStatusRequest("Complete", ResolutionNote: "Fixed")).IsValid.Should().BeTrue();
    }
}
