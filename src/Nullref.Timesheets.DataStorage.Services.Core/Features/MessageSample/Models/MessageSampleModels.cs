using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.MessageSample.Models;

/// <summary>One real message, filled with demonstration values, as the public site shows it.</summary>
[ReadOnly(true)]
public class MessageSampleModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(NotificationKindConstants))]
    public NotificationKindConstants Kind { get; internal set; }

    /// <summary>The email subject.</summary>
    [Required]
    [MaxLength(300)]
    public string Subject { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(300)]
    public string Preheader { get; internal set; } = string.Empty;

    [Required]
    public List<string> Paragraphs { get; internal set; } = [];

    /// <summary>The email's button, or null when the message has none.</summary>
    [MaxLength(100)]
    public string? ButtonLabel { get; internal set; }

    /// <summary>The text message, or null when this kind is only an email.</summary>
    [MaxLength(200)]
    public string? Sms { get; internal set; }
}
