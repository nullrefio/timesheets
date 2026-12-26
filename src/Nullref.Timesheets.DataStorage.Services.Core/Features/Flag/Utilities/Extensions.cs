using Nullref.Timesheets.DataStorage.Services.Core.Features.Flag.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Flag.Utilities;

public static class Extensions
{
    public static TimesheetFlagModel ToModel(this DbEntity.TimesheetFlag x) => new()
    {
        FlagId = x.Id,
        Kind = x.Kind,
        Severity = x.Severity,
        Message = x.Message,
        ShiftEntryId = x.ShiftEntryId,
        ExpenseId = x.ExpenseId,
        IsAcknowledged = x.AcknowledgedTimestamp is not null,
        AcknowledgedByName = x.AcknowledgedByName,
        AcknowledgedUtc = x.AcknowledgedTimestamp is { } at ? at.ToLocalDateTime() : null,
        Note = x.AcknowledgementNote,
    };
}
