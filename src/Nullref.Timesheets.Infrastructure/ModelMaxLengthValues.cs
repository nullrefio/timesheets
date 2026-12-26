namespace Nullref.Timesheets.Infrastructure;

/// <summary>
/// Shared <c>[MaxLength]</c> values for wire models whose source has no entity constant to reuse
/// (standards.md §9: every model string carries a MaxLength, and <c>[MaxLengthUnbounded]</c> is for
/// entities only).
/// </summary>
public static class ModelMaxLengthValues
{
    /// <summary>
    /// For a model property fed from a <c>[MaxLengthUnbounded]</c> (PostgreSQL <c>text</c>)
    /// column. Declares "no cap" explicitly rather than inventing one the column does not have —
    /// an invented cap would turn a long stored value into a 500 when the response is validated.
    /// </summary>
    public const int UnboundedText = int.MaxValue;

    /// <summary>"First Last": two 100-character names and a space.</summary>
    public const int PersonName = 201;

    /// <summary>A short composed label (a rate type, a status, a file name).</summary>
    public const int Label = 200;
}
