using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.RateCard.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.RateCard.Utilities;

public static class Extensions
{
    /// <summary>Maps a card, hiding the rates the role is not allowed to see.</summary>
    public static RateCardModel ToModel(this DbEntity.RateCard item, bool canSeePay, bool canSeeBill) => new()
    {
        RateCardId = item.Id,
        AssignmentId = item.AssignmentId,
        Name = item.Name,
        EffectiveFrom = LocalDate.FromDateOnly(item.EffectiveFrom),
        EffectiveTo = item.EffectiveTo is null ? null : LocalDate.FromDateOnly(item.EffectiveTo.Value),
        Lines = item.RateLineList
            .OrderBy(x => x.RateType)
            .Select(x => new RateLineModel
            {
                RateType = x.RateType,
                PayRate = canSeePay ? x.PayRate : null,
                BillRate = canSeeBill ? x.BillRate : null,
                StipendUnit = x.StipendUnit,
            })
            .ToList(),
    };
}
