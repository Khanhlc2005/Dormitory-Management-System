using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Application.Modules.Billing.Services;
using Dorm.Application.Common;
using Dorm.Infrastructure.Modules.Access;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Billing;

/// <summary>UC09 - Record Utility Reading (nhap tay). Ghi: DormitoryAdmin, MaintenanceStaff. Doc: them FinanceOfficer, Manager.</summary>
[ApiController]
[Route("api/readings")]
public class ReadingsController(
    IReadingService readings,
    IReadingImportService importer,
    IReadingExportService exporter,
    IValidator<ReadingExportQuery> exportValidator,
    IValidator<ReadingListQuery> listValidator,
    IValidator<CreateReadingRequest> createValidator,
    IValidator<UpdateReadingRequest> updateValidator) : ControllerBase
{
    private const string WriteRoles = Roles.DormitoryAdmin + "," + Roles.MaintenanceStaff;

    [HttpGet]
    [Authorize(Roles = Roles.ReadMasterData)]
    [ProducesResponseType(typeof(PagedResult<ReadingDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> List([FromQuery] ReadingListQuery query, CancellationToken ct)
    {
        var validation = await listValidator.ValidateAsync(query, ct);
        if (!validation.IsValid) return ToValidationProblem(validation);
        return Ok(await readings.ListAsync(query, ct));
    }

    [HttpGet("{id:int}")]
    [Authorize(Roles = Roles.ReadMasterData)]
    [ProducesResponseType(typeof(ReadingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var dto = await readings.GetAsync(id, ct);
        return dto is null
            ? BillingProblem.Create(this, StatusCodes.Status404NotFound, "Reading not found.", null)
            : Ok(dto);
    }

    [HttpPost]
    [Authorize(Roles = WriteRoles)]
    [ProducesResponseType(typeof(ReadingDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] CreateReadingRequest request, CancellationToken ct)
    {
        var validation = await createValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ToValidationProblem(validation);
        if (CurrentUserId() is not { } userId) return Unauthorized();

        var result = await readings.CreateAsync(request, userId, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value)
            : BillingProblem.Create(this, result.StatusCode!.Value, result.Title, result.RuleCode);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = WriteRoles)]
    [ProducesResponseType(typeof(ReadingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateReadingRequest request, CancellationToken ct)
    {
        var validation = await updateValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ToValidationProblem(validation);
        if (CurrentUserId() is not { } userId) return Unauthorized();

        var result = await readings.UpdateAsync(id, request, userId, ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : BillingProblem.Create(this, result.StatusCode!.Value, result.Title, result.RuleCode);
    }

    /// <summary>
    /// UC10 - Import chi so tu file XML (multipart, field "file"). All-or-nothing:
    /// loi XSD hoac BR -> 400 kem danh sach loi (stage, line, position, path, message), khong ghi dong nao.
    /// </summary>
    [HttpPost("import")]
    [Authorize(Roles = WriteRoles)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ReadingImportService.MaxBytes + 64 * 1024)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Import(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return ImportProblem([new("File", null, null, null, "No XML file was selected.")]);
        if (!string.Equals(Path.GetExtension(file.FileName), ".xml", StringComparison.OrdinalIgnoreCase))
            return ImportProblem([new("File", null, null, null, "Only .xml files are accepted.")]);
        if (file.Length > ReadingImportService.MaxBytes)
            return ImportProblem([new("File", null, null, null, $"The file exceeds {ReadingImportService.MaxBytes / 1024} KB.")]);

        await using var stream = file.OpenReadStream();
        var result = await importer.ImportAsync(stream, ct);
        return result.IsSuccess ? Ok(new { imported = result.Imported }) : ImportProblem(result.Errors);
    }

    /// <summary>
    /// UC11 - Xuat chi so 1 thang ra file XML (cung XSD voi import). Admin, MaintenanceStaff, FinanceOfficer.
    /// Khong co chi so -> 404; qua 500 dong hoac du lieu khong dat XSD -> 409.
    /// </summary>
    [HttpGet("export")]
    [Authorize(Roles = WriteRoles + "," + Roles.FinanceOfficer)]
    [ProducesResponseType(typeof(byte[]), StatusCodes.Status200OK, "application/xml")]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Export([FromQuery] ReadingExportQuery query, CancellationToken ct)
    {
        var validation = await exportValidator.ValidateAsync(query, ct);
        if (!validation.IsValid) return ToValidationProblem(validation);

        var result = await exporter.ExportAsync(query, ct);
        return result.IsSuccess
            ? File(result.Value!.Content, "application/xml", result.Value.FileName)
            : BillingProblem.Create(this, result.StatusCode!.Value, result.Title, result.RuleCode);
    }

    private ObjectResult ImportProblem(IReadOnlyList<ReadingImportError> errors)
    {
        var problem = ProblemDetailsFactory.CreateProblemDetails(HttpContext, StatusCodes.Status400BadRequest,
            "The XML file is invalid.", detail: $"{errors.Count} error(s); no rows were saved.");
        problem.Extensions["errors"] = errors;
        return new ObjectResult(problem) { StatusCode = StatusCodes.Status400BadRequest, ContentTypes = { "application/problem+json" } };
    }

    /// <summary>D-16: id user nam trong claim "sub".</summary>
    private int? CurrentUserId() => int.TryParse(User.FindFirst("sub")?.Value, out var id) ? id : null;

    private IActionResult ToValidationProblem(FluentValidation.Results.ValidationResult validation)
    {
        foreach (var e in validation.Errors) ModelState.AddModelError(e.PropertyName, e.ErrorMessage);
        return ValidationProblem(ModelState);
    }
}
