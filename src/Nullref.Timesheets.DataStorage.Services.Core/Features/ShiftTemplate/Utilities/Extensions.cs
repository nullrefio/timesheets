using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftTemplate.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftTemplate.Utilities;

public static class Extensions
{
    public static ShiftTemplateModel ToModel(this DbEntity.ShiftTemplate item) => new()
    {
        ShiftTemplateId = item.Id,
        AssignmentId = item.AssignmentId,
        Name = item.Name,
        StartMinute = item.StartMinute,
        DurationMinutes = item.DurationMinutes,
        UnpaidBreakMinutes = item.UnpaidBreakMinutes,
        ShiftType = item.ShiftType,
        Unit = item.Unit,
    };

    public static void Apply(this DbEntity.ShiftTemplate item, SaveShiftTemplateModel model)
    {
        item.Name = model.Name;
        item.StartMinute = model.StartMinute;
        item.DurationMinutes = model.DurationMinutes;
        item.UnpaidBreakMinutes = model.UnpaidBreakMinutes;
        item.ShiftType = model.ShiftType;
        item.Unit = model.Unit;
    }
}
