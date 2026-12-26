using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollExportSetting.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Layouts;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollExportSetting.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollExportSetting.Services;

public interface IPayrollExportSettingService
{
    [QueryMethod("Find")]
    Task<PayrollExportSettingModel> Get();
    [CommandMethod]
    Task<PayrollExportSettingModel> Save(SavePayrollExportSettingModel model);
}

/// <summary>
/// The company code, batch id prefix, bill accounts and the code for each kind of pay that payroll files use. Reading needs
/// <c>PayrollView</c>; saving needs <c>PayrollManage</c>. Codes not saved fall back to <see cref="PayrollExportDefaults"/>.
/// </summary>
[ScopedLifetime]
public class PayrollExportSettingService : ServiceBase, IPayrollExportSettingService
{
    public PayrollExportSettingService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<PayrollExportSettingModel> Get()
    {
        await RequirePermission(PermissionConstants.PayrollView);
        return await Read();
    }

    public async Task<PayrollExportSettingModel> Save(SavePayrollExportSettingModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.PayrollManage);

        var unknown = model.Codes.Select(x => x.Key).Where(k => PayrollExportDefaults.Find(k) is null).ToList();
        if (unknown.Count > 0)
            throw new RequestValidationException(nameof(model.Codes), $"There is no kind of pay called {string.Join(", ", unknown)}.");

        var setting = await _context.PayrollExportSetting.OrderBy(x => x.CreatedTimestamp).FirstOrDefaultAsync();
        if (setting is null)
        {
            setting = new DbEntity.PayrollExportSetting();
            _context.PayrollExportSetting.Add(setting);
        }

        setting.CompanyCode = Blank(model.CompanyCode)?.ToUpperInvariant();
        setting.BatchIdPrefix = Blank(model.BatchIdPrefix)?.ToUpperInvariant();
        setting.ContractorAccount = Blank(model.ContractorAccount);
        setting.ExpenseAccount = Blank(model.ExpenseAccount);
        setting.PayFrequency = model.PayFrequency;
        setting.PayAnchorDate = model.PayFrequency == PayFrequencyConstants.Unknown ? null : model.PayAnchorDate?.ToDateOnly();

        var rows = await _context.PayrollCodeMap.ToDictionaryAsync(x => x.Key);
        foreach (var item in model.Codes)
        {
            var code = Blank(item.Code)?.ToUpperInvariant();
            if (rows.TryGetValue(item.Key, out var row))
                row.Code = code;
            else
                _context.PayrollCodeMap.Add(new DbEntity.PayrollCodeMap { Key = item.Key, Code = code });
        }

        await _context.SaveChangesAsync();
        return await Read();
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private async Task<PayrollExportSettingModel> Read()
    {
        var settings = await PayrollExportLoader.LoadSettings(_context);
        var schedule = await _context.PayrollExportSetting.AsNoTracking().OrderBy(x => x.CreatedTimestamp).FirstOrDefaultAsync();
        var next = PaySchedule.Next(schedule?.PayFrequency ?? PayFrequencyConstants.Unknown, schedule?.PayAnchorDate, DateOnly.FromDateTime(_dateService.Today));
        return new PayrollExportSettingModel
        {
            PayFrequency = schedule?.PayFrequency ?? PayFrequencyConstants.Unknown,
            PayAnchorDate = schedule?.PayAnchorDate is { } anchor ? LocalDate.FromDateOnly(anchor) : null,
            NextPayDate = next is { } date ? LocalDate.FromDateOnly(date) : null,
            CompanyCode = settings.CompanyCode,
            BatchIdPrefix = settings.BatchIdPrefix,
            ContractorAccount = settings.ContractorAccount,
            ExpenseAccount = settings.ExpenseAccount,
            Codes = PayrollExportDefaults.Codes.Select(x => new PayrollCodeModel
            {
                Key = x.Key,
                Label = x.Label,
                Slot = x.Slot,
                Code = settings.Codes[x.Key],
                DefaultCode = x.DefaultCode,
            }).ToList(),
        };
    }
}
