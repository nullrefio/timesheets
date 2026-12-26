using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollExportSetting.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollExportSetting.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollExportSetting.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Payroll export settings: company code, batch id prefix, bill accounts and the code for each kind of pay")]
public class PayrollExportSettingController : AppControllerBase
{
    public PayrollExportSettingController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "payroll-export-setting";

    [HttpGet]
    [HasPermission(PermissionConstants.PayrollView)]
    [SwaggerOperation(Summary = "Get the payroll export settings")]
    public async Task<ActionResult<PayrollExportSettingModel>> GetPayrollExportSetting()
        => Ok(await _mediator.Send(new FindPayrollExportSettingQuery()));

    [HttpPut]
    [HasPermission(PermissionConstants.PayrollManage)]
    [SwaggerOperation(Summary = "Save the payroll export settings")]
    public async Task<ActionResult<PayrollExportSettingModel>> UpdatePayrollExportSetting([FromBody, Required] SavePayrollExportSettingModel model)
        => Ok(await _mediator.Send(new SavePayrollExportSettingCommand(model)));
}
