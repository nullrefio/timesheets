using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Utilities;

public static class Extensions
{
    public static T ToModel<T>(this DbEntity.PayrollBatch item, T target, Dictionary<Guid, WorkerTypeConstants> workerTypes) where T : PayrollBatchListModel
    {
        target.PayrollBatchId = item.Id;
        target.PeriodStart = LocalDate.FromDateOnly(item.PeriodStart);
        target.PeriodEnd = LocalDate.FromDateOnly(item.PeriodEnd);
        target.PayDate = item.PayDate is null ? null : LocalDate.FromDateOnly(item.PayDate.Value);
        target.Status = item.Status;
        target.ExportedUtc = item.ExportedTimestamp is null ? null : item.ExportedTimestamp.Value.ToLocalDateTime();
        target.ExportFileName = item.ExportFileName;
        target.ClinicianCount = item.PayrollBatchLineList.Select(x => x.ClinicianId).Distinct().Count();
        target.TotalAmount = item.PayrollBatchLineList.Sum(x => x.Amount);
        target.TotalMinutes = item.PayrollBatchLineList.Sum(x => x.Minutes);
        target.LineCount = item.PayrollBatchLineList.Count;
        target.W2Amount = item.PayrollBatchLineList
            .Where(x => workerTypes.GetValueOrDefault(x.ClinicianId) != WorkerTypeConstants.Contractor1099).Sum(x => x.Amount);
        target.Contractor1099Amount = item.PayrollBatchLineList
            .Where(x => workerTypes.GetValueOrDefault(x.ClinicianId) == WorkerTypeConstants.Contractor1099).Sum(x => x.Amount);
        return target;
    }

    public static PayrollBatchLineModel ToModel(this DbEntity.PayrollBatchLine item, Dictionary<Guid, string> clinicianNames) => new()
    {
        PayrollBatchLineId = item.Id,
        SortOrder = item.SortOrder,
        Kind = item.Kind,
        TimesheetId = item.TimesheetId,
        ExpenseId = item.ExpenseId,
        ClinicianId = item.ClinicianId,
        ClinicianName = clinicianNames.GetValueOrDefault(item.ClinicianId, string.Empty),
        Description = item.Description,
        RateType = item.RateType,
        Minutes = item.Minutes,
        Units = item.Units,
        PayRate = item.PayRate,
        Amount = item.Amount,
        NonTaxable = item.NonTaxable,
    };
}
