using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>Step 35: scans of the facility's paper timesheet, the reader's answer check, and the rule that suggestions are never saved.</summary>
public class TimesheetDocumentTests
{
    private static readonly LocalDate WeekStart = new(2026, 10, 12);
    private static readonly LocalDate WeekEnd = new(2026, 10, 18);

    private static readonly byte[] Pdf = [.. "%PDF-1.7 test"u8];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0];
    private static readonly byte[] Heic = [0, 0, 0, 0x18, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'h', (byte)'e', (byte)'i', (byte)'c', 0, 0];

    private const string GoodJson = """
        {"shifts":[
          {"date":"2026-10-12","start":"07:00","end":"19:30","breakMinutes":30,"unit":"ICU","confidence":0.93,"uncertainFields":[]},
          {"date":"2026-10-13","start":"7:00","end":"19:30","breakMinutes":null,"confidence":0.5,"uncertainFields":["end","end","break"]}
        ],"signerName":"Pat Lee","notes":"Initialled"}
        """;

    private sealed class StubExtractor(Func<DocumentExtractionRequest, string> answer) : IDocumentExtractor
    {
        public int Calls { get; private set; }
        public DocumentExtractionRequest? Last { get; private set; }

        public Task<string> Extract(DocumentExtractionRequest request, CancellationToken cancellationToken)
        {
            Calls++;
            Last = request;
            return Task.FromResult(answer(request));
        }
    }

    private sealed class ThrowingExtractor : IDocumentExtractor
    {
        public Task<string> Extract(DocumentExtractionRequest request, CancellationToken cancellationToken) => throw new HttpRequestException("down");
    }

    private static async Task<(Scenario S, ITimesheetDocumentService Docs, Guid TimesheetId)> Start(IDocumentExtractor? extractor = null)
    {
        var s = await Scenario.Create(configure: services =>
        {
            if (extractor is not null)
                services.AddSingleton(extractor);
        });
        s.Harness.SignInAs(s.ClinicianUser);
        var timesheet = await s.Harness.Get<ITimesheetService>().Open(new OpenTimesheetModel { AssignmentId = s.Assignment.Id, Date = new LocalDate(2026, 10, 14) });
        return (s, s.Harness.Get<ITimesheetDocumentService>(), timesheet.TimesheetId);
    }

    private static AddTimesheetDocumentModel Scan(byte[] content, string name = "week.pdf", string? type = "application/pdf")
        => new() { FileName = name, ContentType = type, Content = content };

    // ---- the answer check ----

    [Fact]
    public void Parse_AGoodAnswer_GivesNormalisedShifts()
    {
        // Act
        var result = DocumentExtraction.Parse(GoodJson, WeekStart, WeekEnd);

        // Assert
        Assert.Equal(2, result.Shifts.Count);
        Assert.Equal("07:00", result.Shifts[1].Start);
        Assert.Equal(["end", "break"], result.Shifts[1].UncertainFields);
        Assert.Null(result.Shifts[1].BreakMinutes);
        Assert.Equal("Pat Lee", result.SignerName);
    }

    [Fact]
    public void Parse_RowsOutsideTheWeek_AreLeftOutAndNoted()
    {
        // Arrange
        var json = """{"shifts":[{"date":"2026-10-20","start":"07:00","end":"15:00","confidence":0.9},{"date":"2026-10-13","start":"07:00","end":"15:00","confidence":0.9}]}""";

        // Act
        var result = DocumentExtraction.Parse(json, WeekStart, WeekEnd);

        // Assert
        Assert.Single(result.Shifts);
        Assert.Contains("1 row on the scan fell outside this week", result.Notes);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"shifts":"x"}""")]
    [InlineData("""{"shifts":[],"extra":1}""")]
    [InlineData("""{"shifts":[1]}""")]
    [InlineData("""{"shifts":[{"date":"2026-10-12","start":"07:00","end":"15:00"}]}""")]
    [InlineData("""{"shifts":[{"date":"12/10/2026","start":"07:00","end":"15:00","confidence":0.9}]}""")]
    [InlineData("""{"shifts":[{"date":"2026-10-12","start":"7am","end":"15:00","confidence":0.9}]}""")]
    [InlineData("""{"shifts":[{"date":"2026-10-12","start":"25:00","end":"15:00","confidence":0.9}]}""")]
    [InlineData("""{"shifts":[{"date":"2026-10-12","start":"07:00","end":"07:00","confidence":0.9}]}""")]
    [InlineData("""{"shifts":[{"date":"2026-10-12","start":"07:00","end":"15:00","confidence":1.5}]}""")]
    [InlineData("""{"shifts":[{"date":"2026-10-12","start":"07:00","end":"15:00","confidence":"high"}]}""")]
    [InlineData("""{"shifts":[{"date":"2026-10-12","start":"07:00","end":"15:00","confidence":0.9,"breakMinutes":-5}]}""")]
    [InlineData("""{"shifts":[{"date":"2026-10-12","start":"07:00","end":"15:00","confidence":0.9,"breakMinutes":30.5}]}""")]
    [InlineData("""{"shifts":[{"date":"2026-10-12","start":"07:00","end":"15:00","confidence":0.9,"uncertainFields":["colour"]}]}""")]
    [InlineData("""{"shifts":[{"date":"2026-10-12","start":"07:00","end":"15:00","confidence":0.9,"hours":8}]}""")]
    public void Parse_AMalformedAnswer_IsRejectedWhole(string json)
    {
        // Act & Assert
        Assert.Throws<DocumentExtractionException>(() => DocumentExtraction.Parse(json, WeekStart, WeekEnd));
    }

    [Fact]
    public void Parse_TooManyShifts_IsRejected()
    {
        // Arrange
        var row = """{"date":"2026-10-12","start":"07:00","end":"15:00","confidence":0.9}""";
        var json = $$"""{"shifts":[{{string.Join(",", Enumerable.Repeat(row, DocumentExtraction.MaxShifts + 1))}}]}""";

        // Act & Assert
        Assert.Throws<DocumentExtractionException>(() => DocumentExtraction.Parse(json, WeekStart, WeekEnd));
    }

    [Fact]
    public void Serialize_RoundTripsThroughParse()
    {
        // Arrange
        var first = DocumentExtraction.Parse(GoodJson, WeekStart, WeekEnd);

        // Act
        var again = DocumentExtraction.Parse(DocumentExtraction.Serialize(first), WeekStart, WeekEnd);

        // Assert
        Assert.Equal(first.Shifts.Count, again.Shifts.Count);
        Assert.Equal(first.Shifts[0], again.Shifts[0] with { UncertainFields = first.Shifts[0].UncertainFields });
        Assert.Equal(first.SignerName, again.SignerName);
    }

    // ---- file type and size ----

    [Fact]
    public void Sniff_RecognisesTheFourTypes_AndNothingElse()
    {
        // Assert
        Assert.Equal("application/pdf", DocumentFiles.Sniff(Pdf));
        Assert.Equal("image/jpeg", DocumentFiles.Sniff(Jpeg));
        Assert.Equal("image/png", DocumentFiles.Sniff(Png));
        Assert.Equal("image/heic", DocumentFiles.Sniff(Heic));
        Assert.Null(DocumentFiles.Sniff("MZ not a scan"u8.ToArray()));
        Assert.Null(DocumentFiles.Sniff([]));
    }

    [Theory]
    [InlineData("image/heic", "image/heif", true)]
    [InlineData("image/heic", null, true)]
    [InlineData("image/jpeg", "image/jpg", true)]
    [InlineData("application/pdf", "image/png", false)]
    public void Matches_ComparesTheDeclaredTypeToTheRealOne(string sniffed, string? declared, bool expected)
        => Assert.Equal(expected, DocumentFiles.Matches(sniffed, declared));

    [Fact]
    public async Task Add_AnUnsupportedFile_IsRefused()
    {
        // Arrange
        var (s, docs, id) = await Start();
        using var _ = s;

        // Act
        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => docs.Add(id, Scan("MZ not a scan"u8.ToArray(), "x.exe", "application/octet-stream")));

        // Assert
        Assert.Contains("Content", ex.Errors.Keys);
        Assert.Empty(await docs.List(id));
    }

    [Fact]
    public async Task Add_ADeclaredTypeThatIsNotTheRealOne_IsRefused()
    {
        // Arrange
        var (s, docs, id) = await Start();
        using var _ = s;

        // Act & Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => docs.Add(id, Scan(Pdf, "week.png", "image/png")));
    }

    [Fact]
    public async Task Add_AFileOverTenMegabytes_IsRefused()
    {
        // Arrange
        var (s, docs, id) = await Start();
        using var _ = s;
        var big = new byte[DocumentFiles.MaxBytes + 1];
        Pdf.CopyTo(big, 0);

        // Act & Assert
        await Assert.ThrowsAnyAsync<Exception>(() => docs.Add(id, Scan(big)));
        Assert.Empty(await docs.List(id));
    }

    [Fact]
    public async Task Add_AnElevenTh_IsRefused()
    {
        // Arrange
        var (s, docs, id) = await Start();
        using var _ = s;
        for (var i = 0; i < TimesheetDocumentService.MaxDocumentsPerTimesheet; i++)
            await docs.Add(id, Scan(Pdf, $"p{i}.pdf"));

        // Act & Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => docs.Add(id, Scan(Pdf, "extra.pdf")));
    }

    // ---- without a reader ----

    [Fact]
    public async Task Add_WithoutAReader_StoresTheScanUnread()
    {
        // Arrange
        var (s, docs, id) = await Start();
        using var _ = s;

        // Act
        var added = await docs.Add(id, Scan(Pdf, @"C:\scans\week 42.pdf"));

        // Assert
        Assert.Equal(DocumentExtractionStatusConstants.NotAttempted, added.ExtractionStatus);
        Assert.Equal("week 42.pdf", added.FileName);
        Assert.Null(added.Suggestion);
        Assert.Contains("Type the hours", added.ExtractionMessage);
        var content = await docs.GetContent(id, added.DocumentId);
        Assert.Equal(Pdf, content.Content);
        Assert.Equal("application/pdf", content.ContentType);
    }

    // ---- with a reader ----

    [Fact]
    public async Task Add_WithAReader_KeepsSuggestionsAndSavesNoShift()
    {
        // Arrange
        var extractor = new StubExtractor(_ => GoodJson);
        var (s, docs, id) = await Start(extractor);
        using var _ = s;

        // Act
        var added = await docs.Add(id, Scan(Jpeg, "photo.jpg", "image/jpeg"));

        // Assert
        Assert.Equal(DocumentExtractionStatusConstants.Succeeded, added.ExtractionStatus);
        Assert.Equal(2, added.Suggestion!.Shifts.Count);
        Assert.Equal(WeekStart, extractor.Last!.WeekStart);
        Assert.Equal(WeekEnd, extractor.Last.WeekEnd);
        Assert.Equal("image/jpeg", extractor.Last.ContentType);
        Assert.Equal(0, await s.Context.ShiftEntry.CountAsync());
        var listed = (await docs.List(id)).Single();
        Assert.Equal(2, listed.Suggestion!.Shifts.Count);
        Assert.Equal("Pat Lee", listed.Suggestion.SignerName);
    }

    [Fact]
    public async Task Add_WhenTheReaderAnswersBadly_StoresTheScanAsFailed()
    {
        // Arrange
        var extractor = new StubExtractor(_ => """{"shifts":[{"date":"2026-10-12","start":"07:00","end":"15:00","confidence":7}]}""");
        var (s, docs, id) = await Start(extractor);
        using var _ = s;

        // Act
        var added = await docs.Add(id, Scan(Pdf));

        // Assert
        Assert.Equal(DocumentExtractionStatusConstants.Failed, added.ExtractionStatus);
        Assert.Null(added.Suggestion);
        Assert.Single(await docs.List(id));
        Assert.Equal(0, await s.Context.ShiftEntry.CountAsync());
    }

    [Fact]
    public async Task Add_WhenTheReaderThrows_StoresTheScanAsFailed()
    {
        // Arrange
        var (s, docs, id) = await Start(new ThrowingExtractor());
        using var _ = s;

        // Act
        var added = await docs.Add(id, Scan(Png, "a.png", "image/png"));

        // Assert
        Assert.Equal(DocumentExtractionStatusConstants.Failed, added.ExtractionStatus);
        Assert.Contains("stored with the timesheet", added.ExtractionMessage);
    }

    [Fact]
    public async Task Add_AHeicPhoto_IsStoredButNotSent()
    {
        // Arrange
        var extractor = new StubExtractor(_ => GoodJson);
        var (s, docs, id) = await Start(extractor);
        using var _ = s;

        // Act
        var added = await docs.Add(id, Scan(Heic, "IMG_1.HEIC", ""));

        // Assert
        Assert.Equal(DocumentExtractionStatusConstants.Unsupported, added.ExtractionStatus);
        Assert.Equal("image/heic", added.ContentType);
        Assert.Equal(0, extractor.Calls);
    }

    [Fact]
    public async Task Add_AnImageOverFiveMegabytes_IsStoredButNotSent()
    {
        // Arrange
        var extractor = new StubExtractor(_ => GoodJson);
        var (s, docs, id) = await Start(extractor);
        using var _ = s;
        var big = new byte[DocumentFiles.MaxReadableImageBytes + 1];
        Jpeg.CopyTo(big, 0);

        // Act
        var added = await docs.Add(id, Scan(big, "big.jpg", "image/jpeg"));

        // Assert
        Assert.Equal(DocumentExtractionStatusConstants.Unsupported, added.ExtractionStatus);
        Assert.Equal(0, extractor.Calls);
    }

    [Fact]
    public async Task Add_APdfOverFiveMegabytes_IsStillSent()
    {
        // Arrange
        var extractor = new StubExtractor(_ => GoodJson);
        var (s, docs, id) = await Start(extractor);
        using var _ = s;
        var big = new byte[DocumentFiles.MaxReadableImageBytes + 10];
        Pdf.CopyTo(big, 0);

        // Act
        var added = await docs.Add(id, Scan(big));

        // Assert
        Assert.Equal(DocumentExtractionStatusConstants.Succeeded, added.ExtractionStatus);
    }

    // ---- who and when ----

    [Fact]
    public async Task Add_AfterTheWeekIsSubmitted_IsRefused_ButItCanStillBeViewed()
    {
        // Arrange
        var (s, docs, id) = await Start();
        using var _ = s;
        var added = await docs.Add(id, Scan(Pdf));
        await s.Harness.Get<Features.ShiftEntry.Services.IShiftEntryService>().Add(id, new Features.ShiftEntry.Models.SaveShiftEntryModel
        {
            Start = new LocalDateTime(2026, 10, 14, 8, 0), End = new LocalDateTime(2026, 10, 14, 16, 0), ShiftType = ShiftTypeConstants.Regular,
        });
        await s.Submit(id);

        // Act & Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => docs.Add(id, Scan(Pdf, "late.pdf")));
        await Assert.ThrowsAsync<RequestValidationException>(() => docs.Delete(id, added.DocumentId));
        s.Harness.SignInAs(s.Approver);
        Assert.Single(await docs.List(id));
        Assert.Equal(Pdf, (await docs.GetContent(id, added.DocumentId)).Content);
    }

    [Fact]
    public async Task Delete_RemovesTheScan()
    {
        // Arrange
        var (s, docs, id) = await Start();
        using var _ = s;
        var added = await docs.Add(id, Scan(Pdf));

        // Act
        await docs.Delete(id, added.DocumentId);

        // Assert
        Assert.Empty(await docs.List(id));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => docs.GetContent(id, added.DocumentId));
    }

    [Fact]
    public async Task AnotherApprover_CannotSeeTheScan()
    {
        // Arrange
        var (s, docs, id) = await Start();
        using var _ = s;
        var added = await docs.Add(id, Scan(Pdf));

        // Act
        s.Harness.SignInAs(s.OtherApprover);

        // Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => docs.List(id));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => docs.GetContent(id, added.DocumentId));
    }

    [Fact]
    public async Task AnApprover_CannotAddAScan()
    {
        // Arrange
        var (s, docs, id) = await Start();
        using var _ = s;
        s.Harness.SignInAs(s.Approver);

        // Act & Assert
        await Assert.ThrowsAnyAsync<Exception>(() => docs.Add(id, Scan(Pdf)));
    }
}
