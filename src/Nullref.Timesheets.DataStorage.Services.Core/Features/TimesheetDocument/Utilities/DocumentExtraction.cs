using System.Globalization;
using System.Text.Json;
using NodaTime;
using NodaTime.Text;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Utilities;

/// <summary>One shift the reader found on a paper timesheet. Times are 24-hour <c>HH:mm</c> wall-clock times; an end at or before the start means the shift runs past midnight.</summary>
public sealed record ExtractedShift(LocalDate Date, string Start, string End, int? BreakMinutes, string? Unit, double Confidence, IReadOnlyList<string> UncertainFields);

public sealed record ExtractedTimesheet(IReadOnlyList<ExtractedShift> Shifts, string? SignerName, string? Notes);

/// <summary>The reader's answer broke the schema, so none of it can be used.</summary>
public sealed class DocumentExtractionException(string message) : Exception(message);

/// <summary>
/// The shape the reader must answer in, and the check every answer goes through before anyone sees it. The reader is told the schema (as a tool
/// input schema), but nothing it says is trusted: a malformed answer is rejected whole, and even a good one is only a suggestion until the clinician saves.
/// </summary>
public static class DocumentExtraction
{
    public const string ToolName = "record_timesheet";

    public const int MaxShifts = 40;
    public static readonly IReadOnlyList<string> Fields = ["date", "start", "end", "break", "unit"];

    /// <summary>JSON Schema for the reader's tool input.</summary>
    public const string SchemaJson = """
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["shifts"],
          "properties": {
            "shifts": {
              "type": "array",
              "maxItems": 40,
              "items": {
                "type": "object",
                "additionalProperties": false,
                "required": ["date", "start", "end", "confidence"],
                "properties": {
                  "date": { "type": "string", "description": "The calendar date the shift starts on, yyyy-MM-dd." },
                  "start": { "type": "string", "description": "Start time, 24-hour HH:mm." },
                  "end": { "type": "string", "description": "End time, 24-hour HH:mm. At or before the start means the shift ends the next day." },
                  "breakMinutes": { "type": ["integer", "null"], "minimum": 0, "maximum": 720, "description": "Unpaid break in minutes, or null when the sheet does not show one." },
                  "unit": { "type": ["string", "null"], "maxLength": 100, "description": "Ward or unit, or null." },
                  "confidence": { "type": "number", "minimum": 0, "maximum": 1, "description": "How sure you are of the whole row." },
                  "uncertainFields": { "type": "array", "items": { "enum": ["date", "start", "end", "break", "unit"] }, "description": "Fields you could not read clearly." }
                }
              }
            },
            "signerName": { "type": ["string", "null"], "maxLength": 200, "description": "The name written as the facility's signer, or null." },
            "notes": { "type": ["string", "null"], "maxLength": 500, "description": "Anything on the sheet that does not fit the fields above." }
          }
        }
        """;

    private static readonly JsonSerializerOptions Canonical = new(JsonSerializerDefaults.Web) { WriteIndented = false };

    /// <summary>
    /// Validates the reader's JSON against the schema and the week. A row dated outside the week is left out (and counted in the notes); anything else
    /// that is wrong rejects the whole answer.
    /// </summary>
    public static ExtractedTimesheet Parse(string json, LocalDate weekStart, LocalDate weekEnd)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
        }
        catch (JsonException)
        {
            throw new DocumentExtractionException("The answer is not valid JSON.");
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new DocumentExtractionException("The answer is not an object.");

            RejectUnknown(root, ["shifts", "signerName", "notes"], "answer");

            if (!root.TryGetProperty("shifts", out var list) || list.ValueKind != JsonValueKind.Array)
                throw new DocumentExtractionException("The answer has no list of shifts.");
            if (list.GetArrayLength() > MaxShifts)
                throw new DocumentExtractionException("The answer has too many shifts.");

            var shifts = new List<ExtractedShift>();
            var outside = 0;
            var index = 0;
            foreach (var item in list.EnumerateArray())
            {
                var shift = ParseShift(item, index++);
                if (shift.Date < weekStart || shift.Date > weekEnd)
                {
                    outside++;
                    continue;
                }

                shifts.Add(shift);
            }

            var signer = OptionalText(root, "signerName", 200, "answer");
            var notes = OptionalText(root, "notes", 500, "answer");
            if (outside > 0)
            {
                var left = $"{outside} {(outside == 1 ? "row" : "rows")} on the scan fell outside this week and {(outside == 1 ? "was" : "were")} left out.";
                notes = notes is null ? left : $"{notes} {left}";
                if (notes.Length > 500)
                    notes = notes[..500];
            }

            return new ExtractedTimesheet(shifts.OrderBy(x => x.Date).ThenBy(x => x.Start, StringComparer.Ordinal).ToList(), signer, notes);
        }
    }

    /// <summary>The canonical JSON stored with the document (what <see cref="Parse"/> would accept again).</summary>
    public static string Serialize(ExtractedTimesheet result) => JsonSerializer.Serialize(new
    {
        shifts = result.Shifts.Select(x => new
        {
            date = x.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            start = x.Start,
            end = x.End,
            breakMinutes = x.BreakMinutes,
            unit = x.Unit,
            confidence = x.Confidence,
            uncertainFields = x.UncertainFields,
        }),
        signerName = result.SignerName,
        notes = result.Notes,
    }, Canonical);

    private static ExtractedShift ParseShift(JsonElement item, int index)
    {
        var where = $"shifts[{index}]";
        if (item.ValueKind != JsonValueKind.Object)
            throw new DocumentExtractionException($"{where} is not an object.");

        RejectUnknown(item, ["date", "start", "end", "breakMinutes", "unit", "confidence", "uncertainFields"], where);

        var dateText = RequiredText(item, "date", where);
        var date = LocalDatePattern.Iso.Parse(dateText);
        if (!date.Success)
            throw new DocumentExtractionException($"{where}.date is not a yyyy-MM-dd date.");

        var start = ClockText(RequiredText(item, "start", where), $"{where}.start");
        var end = ClockText(RequiredText(item, "end", where), $"{where}.end");
        if (start == end)
            throw new DocumentExtractionException($"{where} ends when it starts.");

        int? breakMinutes = null;
        if (item.TryGetProperty("breakMinutes", out var br) && br.ValueKind != JsonValueKind.Null)
        {
            if (br.ValueKind != JsonValueKind.Number || !br.TryGetInt32(out var value) || value < 0 || value > 720)
                throw new DocumentExtractionException($"{where}.breakMinutes is not a whole number of minutes from 0 to 720.");
            breakMinutes = value;
        }

        var unit = OptionalText(item, "unit", 100, where);

        if (!item.TryGetProperty("confidence", out var conf) || conf.ValueKind != JsonValueKind.Number || !conf.TryGetDouble(out var confidence)
            || double.IsNaN(confidence) || confidence < 0 || confidence > 1)
            throw new DocumentExtractionException($"{where}.confidence is not a number from 0 to 1.");

        var uncertain = new List<string>();
        if (item.TryGetProperty("uncertainFields", out var fields) && fields.ValueKind != JsonValueKind.Null)
        {
            if (fields.ValueKind != JsonValueKind.Array)
                throw new DocumentExtractionException($"{where}.uncertainFields is not a list.");
            foreach (var field in fields.EnumerateArray())
            {
                var name = field.ValueKind == JsonValueKind.String ? field.GetString() : null;
                if (name is null || !Fields.Contains(name))
                    throw new DocumentExtractionException($"{where}.uncertainFields has an unknown field.");
                if (!uncertain.Contains(name))
                    uncertain.Add(name);
            }
        }

        return new ExtractedShift(date.Value, start, end, breakMinutes, unit, Math.Round(confidence, 2), uncertain);
    }

    private static void RejectUnknown(JsonElement element, string[] allowed, string where)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (!allowed.Contains(property.Name))
                throw new DocumentExtractionException($"The {where} has an unexpected field \"{property.Name}\".");
        }
    }

    private static string RequiredText(JsonElement element, string name, string where)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
            throw new DocumentExtractionException($"{where}.{name} is missing.");

        return value.GetString()!.Trim();
    }

    private static string? OptionalText(JsonElement element, string name, int maxLength, string where)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != JsonValueKind.String)
            throw new DocumentExtractionException($"{where}.{name} is not text.");

        var text = new string(value.GetString()!.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (text.Length > maxLength)
            throw new DocumentExtractionException($"{where}.{name} is too long.");

        return text.Length == 0 ? null : text;
    }

    /// <summary>A 24-hour <c>H:mm</c> or <c>HH:mm</c> time, returned as <c>HH:mm</c>.</summary>
    private static string ClockText(string text, string where)
    {
        var parts = text.Split(':');
        if (parts.Length != 2 || parts[0].Length is < 1 or > 2 || parts[1].Length != 2
            || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var hour)
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minute)
            || hour > 23 || minute > 59)
            throw new DocumentExtractionException($"{where} is not a 24-hour HH:mm time.");

        return $"{hour:00}:{minute:00}";
    }
}
