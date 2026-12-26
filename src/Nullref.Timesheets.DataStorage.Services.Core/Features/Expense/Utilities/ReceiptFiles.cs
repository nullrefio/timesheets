namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Utilities;

public static class ReceiptFiles
{
    /// <summary>
    /// The type of a file judged by its first bytes, or null when it is not a PDF, JPEG or PNG. The declared
    /// content type is only a claim; the bytes decide.
    /// </summary>
    public static string? SniffReceiptType(byte[] content)
    {
        if (content.Length >= 5 && content[0] == 0x25 && content[1] == 0x50 && content[2] == 0x44 && content[3] == 0x46 && content[4] == 0x2D)
            return "application/pdf";
        if (content.Length >= 3 && content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF)
            return "image/jpeg";
        if (content.Length >= 8 && content[0] == 0x89 && content[1] == 0x50 && content[2] == 0x4E && content[3] == 0x47
            && content[4] == 0x0D && content[5] == 0x0A && content[6] == 0x1A && content[7] == 0x0A)
            return "image/png";
        return null;
    }

    /// <summary>The bare file name: no directories, no control or path characters, never empty.</summary>
    public static string SafeFileName(string fileName)
    {
        var name = fileName.Replace('\\', '/').Split('/').Last();
        var cleaned = new string(name.Where(c => !char.IsControl(c) && c != '"' && c != ':' && c != '*' && c != '?' && c != '<' && c != '>' && c != '|').ToArray()).Trim().TrimStart('.');
        if (cleaned.Length > DbEntity.ExpenseReceipt.MaxLengthValues.FileName)
            cleaned = cleaned[..DbEntity.ExpenseReceipt.MaxLengthValues.FileName];
        return cleaned.Length == 0 ? "receipt" : cleaned;
    }
}
