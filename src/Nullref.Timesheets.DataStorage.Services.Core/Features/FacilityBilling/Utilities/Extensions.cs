using Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityBilling.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityBilling.Utilities;

public static class Extensions
{
    public static FacilityBillingContactModel ToModel(this DbEntity.FacilityBillingContact x) => new()
    {
        Name = x.Name,
        Email = x.Email,
        IsCc = x.IsCc,
    };

    public static FacilityBillingModel ToModel(this DbEntity.Facility facility, List<DbEntity.FacilityBillingContact> contacts) => new()
    {
        FacilityId = facility.Id,
        FacilityName = facility.Name,
        PrimaryName = facility.BillingContactName,
        PrimaryEmail = facility.BillingContactEmail,
        InvoiceReminders = facility.InvoiceReminders,
        Contacts = contacts.Select(x => x.ToModel()).ToList(),
    };
}
