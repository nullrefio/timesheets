using Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityBilling.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityBilling.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityBilling.Services;

public interface IFacilityBillingService
{
    [QueryMethod("Find")]
    Task<FacilityBillingModel> Get(Guid facilityId);
    [CommandMethod]
    Task<FacilityBillingModel> Update(Guid facilityId, SaveFacilityBillingModel model);
}

/// <summary>
/// Who a facility's invoices are emailed to: the main contact (also edited on the facility itself), extra contacts that are copied or written to
/// separately, and whether unpaid invoices are chased. Billing staff run invoicing, so this needs <c>InvoiceView</c> to read and <c>InvoiceManage</c> to change.
/// </summary>
[ScopedLifetime]
public class FacilityBillingService : ServiceBase, IFacilityBillingService
{
    public FacilityBillingService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<FacilityBillingModel> Get(Guid facilityId)
    {
        await RequirePermission(PermissionConstants.InvoiceView);
        var facility = await _context.Facility.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == facilityId)
            .ThrowIfNotFoundAsync(nameof(_context.Facility));

        var contacts = await _context.FacilityBillingContact.AsNoTracking()
            .Where(x => x.FacilityId == facilityId)
            .OrderBy(x => x.Name).ThenBy(x => x.Email)
            .ToListAsync();

        return facility.ToModel(contacts);
    }

    public async Task<FacilityBillingModel> Update(Guid facilityId, SaveFacilityBillingModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.InvoiceManage);
        var facility = await _context.Facility
            .FirstOrDefaultAsync(x => x.Id == facilityId)
            .ThrowIfNotFoundAsync(nameof(_context.Facility));

        facility.BillingContactName = string.IsNullOrWhiteSpace(model.PrimaryName) ? null : model.PrimaryName;
        facility.BillingContactEmail = string.IsNullOrWhiteSpace(model.PrimaryEmail) ? null : model.PrimaryEmail;
        facility.InvoiceReminders = model.InvoiceReminders;

        var existing = await _context.FacilityBillingContact.Where(x => x.FacilityId == facilityId).ToListAsync();
        _context.FacilityBillingContact.RemoveRange(existing);
        foreach (var contact in model.Contacts)
            _context.FacilityBillingContact.Add(new DbEntity.FacilityBillingContact { FacilityId = facilityId, Name = contact.Name, Email = contact.Email, IsCc = contact.IsCc });

        await _context.SaveChangesAsync();
        return await Get(facilityId);
    }
}
