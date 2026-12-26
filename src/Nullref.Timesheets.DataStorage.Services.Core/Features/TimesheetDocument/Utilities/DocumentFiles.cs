namespace Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Utilities;

/// <summary>What the paper-timesheet upload accepts, judged by the file's own first bytes.</summary>
public static class DocumentFiles
{
    public const int MaxBytes = 10 * 1024 * 1024;

    /// <summary>The reader accepts images up to 5 MB; larger photos are stored but not sent.</summary>
    public const int MaxReadableImageBytes = 5 * 1024 * 1024;

    public const string Heic = "image/heic";

    /// <summary>pdf, jpeg, png or heic by signature; null for anything else. The declared content type is only a claim.</summary>
    public static string? Sniff(byte[] content)
    {
        if (content.Length >= 5 && content[0] == 0x25 && content[1] == 0x50 && content[2] == 0x44 && content[3] == 0x46 && content[4] == 0x2D)
            return "application/pdf";
        if (content.Length >= 3 && content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF)
            return "image/jpeg";
        if (content.Length >= 8 && content[0] == 0x89 && content[1] == 0x50 && content[2] == 0x4E && content[3] == 0x47
            && content[4] == 0x0D && content[5] == 0x0A && content[6] == 0x1A && content[7] == 0x0A)
            return "image/png";

        // HEIC/HEIF: an ISO base media file, "ftyp" at byte 4 followed by a heic-family brand.
        if (content.Length >= 12 && content[4] == (byte)'f' && content[5] == (byte)'t' && content[6] == (byte)'y' && content[7] == (byte)'p')
        {
            var brand = System.Text.Encoding.ASCII.GetString(content, 8, 4);
            if (brand is "heic" or "heix" or "hevc" or "hevx" or "heim" or "heis" or "mif1" or "msf1")
                return Heic;
        }

        return null;
    }

    /// <summary>True when the declared type is the sniffed type, or the same family (heif for heic). A blank declaration is accepted: some browsers send none for HEIC.</summary>
    public static bool Matches(string sniffed, string? declared)
    {
        if (string.IsNullOrWhiteSpace(declared))
            return true;

        var claim = declared.Trim().ToLowerInvariant();
        if (sniffed == Heic)
            return claim is "image/heic" or "image/heif" or "image/heic-sequence" or "image/heif-sequence";
        if (sniffed == "image/jpeg")
            return claim is "image/jpeg" or "image/jpg";

        return claim == sniffed;
    }

    public static bool CanBeRead(string contentType, int sizeBytes)
        => contentType == "application/pdf" || (contentType is "image/jpeg" or "image/png" && sizeBytes <= MaxReadableImageBytes);
}
