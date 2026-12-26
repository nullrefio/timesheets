using System.Text;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Models;
using Nullref.Common.ModelBases.Exceptions;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Utilities;

/// <summary>The wording people sign, the name check, and how a signature row is written. Shared by submit and both approval paths.</summary>
public static class AttestationRules
{
    /// <summary>Bump when a statement changes; every signature keeps the version and the exact text it saw.</summary>
    public const int StatementVersion = 1;

    public const string ClinicianStatement = "I certify these hours and expenses are accurate.";
    public const string ApproverStatement = "I approve these hours and expenses as accurate.";

    /// <summary>Trim, collapse inner spacing and ignore case: "  jane   DOE " is "Jane Doe".</summary>
    public static string Normalise(string? name)
    {
        var parts = (name ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', parts).ToUpperInvariant();
    }

    public static bool NamesMatch(string? typed, IEnumerable<string?> accepted)
    {
        var wanted = Normalise(typed);
        return wanted.Length > 0 && accepted.Any(x => Normalise(x) == wanted);
    }

    /// <summary>Throws a field error on <c>FullName</c> unless the typed name matches one of the accepted names.</summary>
    public static void RequireName(string? typed, params string?[] accepted)
    {
        if (string.IsNullOrWhiteSpace(typed))
            throw new RequestValidationException("FullName", "Type your full name to sign.");

        if (!NamesMatch(typed, accepted))
            throw new RequestValidationException("FullName", "The name does not match the name on your profile. Type your full name as it appears there.");
    }

    /// <summary>The caller's address and browser, when the request pipeline recorded them. Null otherwise (a job, a test).</summary>
    public static (string? Ip, string? Agent) Origin(IUserContextService context)
    {
        var request = context as UserContextModel;
        return (Cut(request?.IpAddress, DbEntity.TimesheetAttestation.MaxLengthValues.IpAddress),
            Cut(request?.UserAgent, DbEntity.TimesheetAttestation.MaxLengthValues.UserAgent));
    }

    public static DbEntity.TimesheetAttestation Record(
        DataContext context, IUserContextService userContext, Guid timesheetId, AttestationRoleConstants role,
        Guid? userId, string name, bool wasTyped, int submissionNumber, bool viaLink, DateTime now)
    {
        var (ip, agent) = Origin(userContext);
        var row = new DbEntity.TimesheetAttestation
        {
            TimesheetId = timesheetId,
            Role = role,
            UserId = userId,
            TypedName = Cut(name, DbEntity.TimesheetAttestation.MaxLengthValues.TypedName) ?? string.Empty,
            WasTyped = wasTyped,
            StatementVersion = StatementVersion,
            StatementText = role == AttestationRoleConstants.Clinician ? ClinicianStatement : ApproverStatement,
            SubmissionNumber = submissionNumber,
            AttestedTimestamp = now,
            IpAddress = ip,
            UserAgent = agent,
            ViaApprovalLink = viaLink,
        };
        context.TimesheetAttestation.Add(row);
        return row;
    }

    public static AttestationModel ToModel(this DbEntity.TimesheetAttestation item) => new()
    {
        AttestationId = item.Id,
        Role = item.Role,
        SignerName = item.TypedName,
        WasTyped = item.WasTyped,
        StatementText = item.StatementText,
        SubmissionNumber = item.SubmissionNumber,
        AttestedUtc = item.AttestedTimestamp.ToLocalDateTime(),
        ViaApprovalLink = item.ViaApprovalLink,
    };

    private static string? Cut(string? value, int max)
        => string.IsNullOrEmpty(value) ? null : value.Length <= max ? value : value[..max];
}
