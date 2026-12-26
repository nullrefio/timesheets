using Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Credentials: licences and certificates, what facilities and assignments require, and the submit gate")]
public class CredentialController : AppControllerBase
{
    public CredentialController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "credential";

    // ---- types ----

    [HttpGet("type")]
    [HasPermission(PermissionConstants.ClinicianView, PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "List credential types")]
    public async Task<ActionResult<List<CredentialTypeModel>>> GetCredentialTypes()
        => Ok(await _mediator.Send(new ListTypesCredentialQuery()));

    [HttpPost("type")]
    [HasPermission(PermissionConstants.ClinicianManage)]
    [SwaggerOperation(Summary = "Create a credential type")]
    public async Task<ActionResult<CredentialTypeModel>> CreateCredentialType([FromBody, Required] SaveCredentialTypeModel model)
        => CreatedModel(await _mediator.Send(new CreateTypeCredentialCommand(model)));

    [HttpPut($"type/{{{nameof(credentialTypeId)}:guid}}")]
    [HasPermission(PermissionConstants.ClinicianManage)]
    [SwaggerOperation(Summary = "Update a credential type")]
    public async Task<ActionResult<CredentialTypeModel>> UpdateCredentialType([FromRoute, Required] Guid credentialTypeId, [FromBody, Required] SaveCredentialTypeModel model)
        => Ok(await _mediator.Send(new UpdateTypeCredentialCommand(credentialTypeId, model)));

    // ---- a clinician's credentials ----

    [HttpGet($"clinician/{{{nameof(clinicianId)}:guid}}")]
    [HasPermission(PermissionConstants.ClinicianView, PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "List a clinician's credentials (a clinician sees only their own)")]
    public async Task<ActionResult<List<CredentialModel>>> GetClinicianCredentials([FromRoute, Required] Guid clinicianId)
        => Ok(await _mediator.Send(new ListForClinicianCredentialQuery(clinicianId)));

    [HttpPost($"clinician/{{{nameof(clinicianId)}:guid}}")]
    [HasPermission(PermissionConstants.ClinicianManage, PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Add a credential to a clinician (a clinician adds their own, unverified)")]
    public async Task<ActionResult<CredentialModel>> CreateClinicianCredential([FromRoute, Required] Guid clinicianId, [FromBody, Required] SaveCredentialModel model)
        => CreatedModel(await _mediator.Send(new AddCredentialCommand(clinicianId, model)));

    [HttpGet("expiring")]
    [HasPermission(PermissionConstants.ClinicianView)]
    [SwaggerOperation(Summary = "Page through the credentials that expire within a number of days, or already have, for active clinicians")]
    public async Task<ActionResult<PaginatedResponseModel<CredentialModel>>> GetExpiringCredentials([FromQuery, Required] CredentialExpiringQueryModel query)
        => Ok(await _mediator.Send(new ListExpiringCredentialQuery(query)));

    [HttpPut($"{{{nameof(credentialId)}:guid}}")]
    [HasPermission(PermissionConstants.ClinicianManage, PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Update a credential, for example with the renewed dates")]
    public async Task<ActionResult<CredentialModel>> UpdateCredential([FromRoute, Required] Guid credentialId, [FromBody, Required] SaveCredentialModel model)
        => Ok(await _mediator.Send(new UpdateCredentialCommand(credentialId, model)));

    [HttpDelete($"{{{nameof(credentialId)}:guid}}")]
    [HasPermission(PermissionConstants.ClinicianManage, PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Delete a credential")]
    public async Task<ActionResult> DeleteCredential([FromRoute, Required] Guid credentialId)
    {
        await _mediator.Send(new DeleteCredentialCommand(credentialId));
        return NoContent();
    }

    [HttpPost($"{{{nameof(credentialId)}:guid}}/verify")]
    [HasPermission(PermissionConstants.ClinicianManage)]
    [SwaggerOperation(Summary = "Mark a credential's document as checked")]
    public async Task<ActionResult<CredentialModel>> ExecuteVerifyCredential([FromRoute, Required] Guid credentialId)
        => Ok(await _mediator.Send(new VerifyCredentialCommand(credentialId)));

    /// <summary>The one place a controller does more than forward: the multipart file becomes bytes here, with the boundary checks; the service checks the bytes' own signature.</summary>
    [HttpPost($"{{{nameof(credentialId)}:guid}}/document")]
    [Consumes("multipart/form-data")]
    [HasPermission(PermissionConstants.ClinicianManage, PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Upload the credential's document (PDF, JPEG or PNG, up to 5 MB)")]
    public async Task<ActionResult<CredentialModel>> CreateCredentialDocument([FromRoute, Required] Guid credentialId, IFormFile file)
    {
        if (file is null || file.Length == 0)
            throw new BadHttpRequestException("The document is missing or empty.");
        if (file.Length > AddCredentialDocumentModel.MaxBytes)
            throw new BadHttpRequestException($"The document is larger than {AddCredentialDocumentModel.MaxBytes / (1024 * 1024)} MB.");

        await using var stream = file.OpenReadStream();
        using var buffer = new MemoryStream((int)file.Length);
        await stream.CopyToAsync(buffer);

        var model = new AddCredentialDocumentModel { FileName = Path.GetFileName(file.FileName), ContentType = file.ContentType, Content = buffer.ToArray() };
        return CreatedModel(await _mediator.Send(new AddDocumentCredentialCommand(credentialId, model)));
    }

    [HttpGet($"{{{nameof(credentialId)}:guid}}/document")]
    [Produces("application/pdf", "image/jpeg", "image/png")]
    [HasPermission(PermissionConstants.ClinicianView, PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Download a credential's document")]
    public async Task<ActionResult> GetCredentialDocument([FromRoute, Required] Guid credentialId)
    {
        var document = await _mediator.Send(new GetDocumentCredentialQuery(credentialId));
        return File(document.Content, document.ContentType, document.FileName);
    }

    // ---- requirements ----

    [HttpGet($"requirement/facility/{{{nameof(facilityId)}:guid}}")]
    [HasPermission(PermissionConstants.FacilityView)]
    [SwaggerOperation(Summary = "The credential types a facility requires")]
    public async Task<ActionResult<CredentialRequirementsModel>> GetFacilityRequirements([FromRoute, Required] Guid facilityId)
        => Ok(await _mediator.Send(new GetFacilityRequirementsCredentialQuery(facilityId)));

    [HttpPut($"requirement/facility/{{{nameof(facilityId)}:guid}}")]
    [HasPermission(PermissionConstants.FacilityManage)]
    [SwaggerOperation(Summary = "Replace the credential types a facility requires")]
    public async Task<ActionResult<CredentialRequirementsModel>> UpdateFacilityRequirements([FromRoute, Required] Guid facilityId, [FromBody, Required] SaveCredentialRequirementsModel model)
        => Ok(await _mediator.Send(new SaveFacilityRequirementsCredentialCommand(facilityId, model)));

    [HttpGet($"requirement/assignment/{{{nameof(assignmentId)}:guid}}")]
    [HasPermission(PermissionConstants.AssignmentView)]
    [SwaggerOperation(Summary = "The credential types an assignment requires, beyond its facility's")]
    public async Task<ActionResult<CredentialRequirementsModel>> GetAssignmentRequirements([FromRoute, Required] Guid assignmentId)
        => Ok(await _mediator.Send(new GetAssignmentRequirementsCredentialQuery(assignmentId)));

    [HttpPut($"requirement/assignment/{{{nameof(assignmentId)}:guid}}")]
    [HasPermission(PermissionConstants.AssignmentManage)]
    [SwaggerOperation(Summary = "Replace the credential types an assignment requires, beyond its facility's")]
    public async Task<ActionResult<CredentialRequirementsModel>> UpdateAssignmentRequirements([FromRoute, Required] Guid assignmentId, [FromBody, Required] SaveCredentialRequirementsModel model)
        => Ok(await _mediator.Send(new SaveAssignmentRequirementsCredentialCommand(assignmentId, model)));

    // ---- the override ----

    [HttpPost($"override/{{{nameof(timesheetId)}:guid}}")]
    [HasPermission(PermissionConstants.CredentialOverride)]
    [SwaggerOperation(Summary = "Clear a timesheet's credential gate so it can be submitted, with a reason that goes on its history")]
    public async Task<ActionResult<List<CredentialIssueModel>>> CreateCredentialOverride([FromRoute, Required] Guid timesheetId, [FromBody, Required] SaveCredentialGateOverrideModel model)
        => Ok(await _mediator.Send(new OverrideGateCredentialCommand(timesheetId, model)));
}
