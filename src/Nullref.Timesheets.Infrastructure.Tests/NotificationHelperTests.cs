namespace Nullref.Timesheets.Infrastructure.Tests;

public class NotificationHelperTests
{
    [Theory]
    [InlineData("(202) 555-0143", "+12025550143")]
    [InlineData("202.555.0143", "+12025550143")]
    [InlineData("1 202 555 0143", "+12025550143")]
    [InlineData("+44 20 7946 0958", "+442079460958")]
    public void PhoneNumber_Normalizes(string input, string expected)
        => Assert.Equal(expected, PhoneNumber.TryNormalize(input));

    [Theory]
    [InlineData("")]
    [InlineData("555-0143")]
    [InlineData("123-456-7890")]
    [InlineData("+0123")]
    [InlineData("call me")]
    public void PhoneNumber_RejectsWhatIsNotANumber(string input)
        => Assert.Null(PhoneNumber.TryNormalize(input));

    [Fact]
    public void PhoneNumber_Display_FormatsUsNumbers()
        => Assert.Equal("(202) 555-0143", PhoneNumber.Display("+12025550143"));

    [Fact]
    public void ShortCode_IsTwelveUnambiguousCharacters_AndDiffers()
    {
        var a = SecureToken.GenerateShortCode();
        var b = SecureToken.GenerateShortCode();
        Assert.Equal(12, a.Length);
        Assert.NotEqual(a, b);
        Assert.DoesNotContain(a, c => "01OIL".Contains(c));
    }

    [Theory]
    [InlineData("a@example.test", true)]
    [InlineData("a@EXAMPLE.TEST", true)]
    [InlineData("a@mail.example.test", true)]
    [InlineData("a@notexample.test", false)]
    [InlineData("a@agency.com", false)]
    [InlineData("no-at-sign", true)]
    public void SuppressedDomains_Match(string email, bool expected)
        => Assert.Equal(expected, new NotificationSettings().IsSuppressed(email));

    [Fact]
    public void TwilioSignature_MatchesTwilioDocumentedAlgorithm()
    {
        // The worked example from Twilio's webhook security documentation.
        var form = new Dictionary<string, string>
        {
            ["CallSid"] = "CA1234567890ABCDE", ["Caller"] = "+14158675309", ["Digits"] = "1234", ["From"] = "+14158675309", ["To"] = "+18005551212",
        };
        var signature = TwilioSignature.Compute("12345", "https://mycompany.com/myapp.php?foo=1&bar=2", form);

        Assert.Equal("RSOYDt4T1cUTdK1PDd93/VVr8B8=", signature);
        Assert.True(TwilioSignature.IsValid("12345", "https://mycompany.com/myapp.php?foo=1&bar=2", form, signature));
        Assert.False(TwilioSignature.IsValid("12345", "https://mycompany.com/other", form, signature));
        Assert.False(TwilioSignature.IsValid("12345", "https://mycompany.com/myapp.php?foo=1&bar=2", form, null));
    }
}
