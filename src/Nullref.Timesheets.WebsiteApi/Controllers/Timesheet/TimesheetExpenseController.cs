using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers.Timesheet;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Expenses and receipts on a timesheet")]
public class TimesheetExpenseController : AppControllerBase
{
    public TimesheetExpenseController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = $"{TimesheetController.ControllerMainPath}/{{timesheetId:guid}}/expense";
    internal const string ReceiptPath = "receipt";
    internal const string MileageQuotePath = "mileage-quote";

    [HttpGet]
    [HasPermission(PermissionConstants.TimesheetView, PermissionConstants.TimesheetRecord, PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "List a timesheet's expenses")]
    public async Task<ActionResult<List<ExpenseModel>>> GetExpenses([FromRoute, Required] Guid timesheetId)
        => Ok(await _mediator.Send(new ListExpenseQuery(timesheetId)));

    [HttpGet($"{MileageQuotePath}/{{date}}")]
    [HasPermission(PermissionConstants.TimesheetView, PermissionConstants.TimesheetRecord, PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "The per-mile pay rate that applies on a date, so the form can show miles times rate")]
    public async Task<ActionResult<MileageQuoteModel>> GetMileageQuote([FromRoute, Required] Guid timesheetId, [FromRoute, Required] DateOnly date)
        => Ok(await _mediator.Send(new MileageQuoteExpenseQuery(timesheetId, LocalDate.FromDateOnly(date))));

    [HttpPost]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Add an expense")]
    public async Task<ActionResult<ExpenseModel>> CreateExpense([FromRoute, Required] Guid timesheetId, [FromBody, Required] SaveExpenseModel model)
        => CreatedModel(await _mediator.Send(new AddExpenseCommand(timesheetId, model)));

    [HttpPut($"{{{nameof(expenseId)}:guid}}")]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Update an expense")]
    public async Task<ActionResult<ExpenseModel>> UpdateExpense([FromRoute, Required] Guid timesheetId, [FromRoute, Required] Guid expenseId, [FromBody, Required] SaveExpenseModel model)
        => Ok(await _mediator.Send(new UpdateExpenseCommand(timesheetId, expenseId, model)));

    [HttpDelete($"{{{nameof(expenseId)}:guid}}")]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Delete an expense")]
    public async Task<ActionResult> DeleteExpense([FromRoute, Required] Guid timesheetId, [FromRoute, Required] Guid expenseId)
    {
        await _mediator.Send(new DeleteExpenseCommand(timesheetId, expenseId));
        return NoContent();
    }

    /// <summary>
    /// The one place a controller does more than forward: the multipart file becomes bytes here, with the boundary checks (present, not
    /// empty, not oversized). The service then checks the bytes' own signature against the declared type.
    /// </summary>
    [HttpPost($"{{{nameof(expenseId)}:guid}}/{ReceiptPath}")]
    [Consumes("multipart/form-data")]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Attach a receipt (PDF, JPEG or PNG, up to 5 MB) to an expense")]
    public async Task<ActionResult<ExpenseModel>> CreateReceipt([FromRoute, Required] Guid timesheetId, [FromRoute, Required] Guid expenseId, IFormFile file)
    {
        if (file is null || file.Length == 0)
            throw new BadHttpRequestException("The receipt file is missing or empty.");
        if (file.Length > AddReceiptModel.MaxBytes)
            throw new BadHttpRequestException($"The receipt is larger than {AddReceiptModel.MaxBytes / (1024 * 1024)} MB.");

        await using var stream = file.OpenReadStream();
        using var buffer = new MemoryStream((int)file.Length);
        await stream.CopyToAsync(buffer);

        var model = new AddReceiptModel
        {
            FileName = Path.GetFileName(file.FileName),
            ContentType = file.ContentType,
            Content = buffer.ToArray(),
        };

        return CreatedModel(await _mediator.Send(new AddReceiptExpenseCommand(timesheetId, expenseId, model)));
    }

    [HttpGet($"{{{nameof(expenseId)}:guid}}/{ReceiptPath}/{{{nameof(receiptId)}:guid}}")]
    [Produces("application/pdf", "image/jpeg", "image/png")]
    [HasPermission(PermissionConstants.TimesheetView, PermissionConstants.TimesheetRecord, PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "Download a receipt")]
    public async Task<ActionResult> GetFileReceipt([FromRoute, Required] Guid timesheetId, [FromRoute, Required] Guid expenseId, [FromRoute, Required] Guid receiptId)
    {
        var receipt = await _mediator.Send(new GetReceiptExpenseQuery(timesheetId, expenseId, receiptId));
        return File(receipt.Content, receipt.ContentType, receipt.FileName);
    }

    [HttpDelete($"{{{nameof(expenseId)}:guid}}/{ReceiptPath}/{{{nameof(receiptId)}:guid}}")]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Remove a receipt from an expense")]
    public async Task<ActionResult> DeleteReceipt([FromRoute, Required] Guid timesheetId, [FromRoute, Required] Guid expenseId, [FromRoute, Required] Guid receiptId)
    {
        await _mediator.Send(new DeleteReceiptExpenseCommand(timesheetId, expenseId, receiptId));
        return NoContent();
    }
}
