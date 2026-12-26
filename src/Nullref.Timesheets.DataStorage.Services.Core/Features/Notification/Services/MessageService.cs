using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;

public interface IMessageService
{
    [QueryMethod]
    Task<PaginatedResponseModel<MessageModel>> List(MessageQueryModel filter);
    [QueryMethod("Find")]
    Task<MessageDetailModel> Get(Guid messageId);
    [QueryMethod("Count")]
    Task<UnreadMessageCountModel> CountUnread();
    [QueryMethod("ListForTimesheet")]
    Task<List<MessageModel>> ListForTimesheet(Guid timesheetId);
    [CommandMethod]
    Task<MessageModel> MarkRead(Guid messageId);
}

/// <summary>
/// The in-app inbox: every email and text the system stored for the caller, newest first. A person sees their own; an Admin (<c>UserView</c>) can list and
/// open everyone's. Staff who can see a timesheet (<c>TimesheetView</c>) can list the messages about it, without bodies.
/// </summary>
/// <remarks>
/// A body can hold a live approval link, so opening a message is limited to its recipient and an Admin. Listing never loads bodies; it returns a short preview.
/// </remarks>
[ScopedLifetime]
public class MessageService : ServiceBase, IMessageService
{
    public MessageService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<PaginatedResponseModel<MessageModel>> List(MessageQueryModel filter)
    {
        filter.Validate();
        var caller = await GetCaller();
        var query = _context.NotificationMessage.AsNoTracking().AsQueryable();

        if (filter.AllRecipients)
        {
            if (!RolePermissions.Has(caller.Role, PermissionConstants.UserView))
                throw new ForbiddenException();

            if (filter.RecipientUserId is { } recipient)
                query = query.Where(x => x.RecipientUserId == recipient);
        }
        else
        {
            query = query.Where(x => x.RecipientUserId == caller.Id);
        }

        if (filter.Channel is { } channel)
            query = query.Where(x => x.Channel == channel);
        if (filter.Kind is { } kind)
            query = query.Where(x => x.Kind == kind);
        if (filter.UnreadOnly)
            query = query.Where(x => x.ReadTimestamp == null);

        return await query
            .WhereContainsCi(_context.Database.IsRelational(), filter.Search, x => x.Subject, x => x.RecipientName, x => x.TextBody)
            .Mapper(filter, x => x.ToModel(x.TextBody))
            .ApplySort()
            .ToPagedModel();
    }

    public async Task<MessageDetailModel> Get(Guid messageId)
    {
        var (_, message) = await LoadReadable(messageId);
        var model = new MessageDetailModel { HtmlBody = message.HtmlBody, TextBody = message.TextBody };
        model.Fill(message, message.TextBody);
        return model;
    }

    public async Task<UnreadMessageCountModel> CountUnread()
    {
        var caller = await GetCaller();
        var count = await _context.NotificationMessage.CountAsync(x => x.RecipientUserId == caller.Id && x.ReadTimestamp == null);
        return new UnreadMessageCountModel { Count = count };
    }

    public async Task<List<MessageModel>> ListForTimesheet(Guid timesheetId)
    {
        await RequirePermission(PermissionConstants.TimesheetView);

        var rows = await _context.NotificationMessage.AsNoTracking()
            .Where(x => x.RelatedEntityType == "Timesheet" && x.RelatedEntityId == timesheetId)
            .OrderBy(x => x.QueuedTimestamp).ThenBy(x => x.Id)
            .Select(x => new { Message = x, Text = x.TextBody.Substring(0, Math.Min(x.TextBody.Length, 400)) })
            .ToListAsync();

        return rows.Select(x => x.Message.ToModel(x.Text)).ToList();
    }

    public async Task<MessageModel> MarkRead(Guid messageId)
    {
        var caller = await GetCaller();
        var message = await _context.NotificationMessage
            .FirstOrDefaultAsync(x => x.Id == messageId && x.RecipientUserId == caller.Id)
            .ThrowIfNotFoundAsync(nameof(_context.NotificationMessage));

        if (message.ReadTimestamp is null)
        {
            message.ReadTimestamp = _dateService.CurrentDate;
            await _context.SaveChangesAsync();
        }

        return message.ToModel(message.TextBody);
    }

    private async Task<(DbEntity.AppUser Caller, DbEntity.NotificationMessage Message)> LoadReadable(Guid messageId)
    {
        var caller = await GetCaller();
        var message = await _context.NotificationMessage.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == messageId)
            .ThrowIfNotFoundAsync(nameof(_context.NotificationMessage));

        // Someone else's message is a 404, not a 403, unless the caller is an Admin.
        if (message.RecipientUserId != caller.Id && !RolePermissions.Has(caller.Role, PermissionConstants.UserView))
            throw new EntityNotFoundException(nameof(_context.NotificationMessage));

        return (caller, message);
    }
}
