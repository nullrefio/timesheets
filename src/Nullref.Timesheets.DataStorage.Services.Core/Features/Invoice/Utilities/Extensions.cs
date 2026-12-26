using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Utilities;

public static class Extensions
{
    public static T ToModel<T>(this DbEntity.Invoice item, T target) where T : InvoiceListModel
    {
        target.InvoiceId = item.Id;
        target.FacilityId = item.FacilityId;
        target.FacilityName = item.Facility.Name;
        target.Status = item.Status;
        target.InvoiceNumber = item.InvoiceNumber;
        target.PeriodStart = LocalDate.FromDateOnly(item.PeriodStart);
        target.PeriodEnd = LocalDate.FromDateOnly(item.PeriodEnd);
        target.IssuedUtc = item.IssuedTimestamp?.ToLocalDateTime();
        target.DueDate = item.DueDate is null ? null : LocalDate.FromDateOnly(item.DueDate.Value);
        target.Total = item.Total;
        target.PaidAmount = item.PaidAmount;
        target.AmountDue = item.Status is InvoiceStatusConstants.Issued or InvoiceStatusConstants.Paid ? item.Total - item.PaidAmount : 0m;
        return target;
    }

    public static InvoiceModel ToDetailModel(this DbEntity.Invoice item)
    {
        var model = item.ToModel(new InvoiceModel());
        model.Notes = item.Notes;
        model.PaidUtc = item.PaidTimestamp?.ToLocalDateTime();
        model.VoidedUtc = item.VoidedTimestamp?.ToLocalDateTime();
        model.VoidReason = item.VoidReason;
        model.PaymentUrl = item.Status == InvoiceStatusConstants.Issued ? item.PaymentUrl : null;
        model.SentUtc = item.SentTimestamp?.ToLocalDateTime();
        model.Payments = item.InvoicePaymentList
            .OrderBy(x => x.ReceivedDate).ThenBy(x => x.CreatedTimestamp)
            .Select(x => new InvoicePaymentModel
            {
                InvoicePaymentId = x.Id,
                Amount = x.Amount,
                ReceivedDate = LocalDate.FromDateOnly(x.ReceivedDate),
                Method = x.Method,
                Source = x.Source,
                Reference = x.Reference,
                RecordedByName = x.RecordedByName,
            })
            .ToList();
        model.Lines = item.InvoiceLineList
            .OrderBy(x => x.SortOrder)
            .Select(x => new InvoiceLineModel
            {
                InvoiceLineId = x.Id,
                SortOrder = x.SortOrder,
                Kind = x.Kind,
                TimesheetId = x.TimesheetId,
                ExpenseId = x.ExpenseId,
                Description = x.Description,
                RateType = x.RateType,
                Minutes = x.Minutes,
                Units = x.Units,
                BillRate = x.BillRate,
                Amount = x.Amount,
            })
            .ToList();
        return model;
    }
}
