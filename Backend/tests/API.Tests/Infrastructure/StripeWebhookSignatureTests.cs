using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Infrastructure.Payments;

namespace API.Tests.Infrastructure;

public sealed class StripeWebhookSignatureTests
{
    private const string Secret = "whsec_test_signing_secret";

    [Fact]
    public void Accepts_a_valid_recent_signature()
    {
        var now = DateTimeOffset.UtcNow;
        var payload = "{\"id\":\"evt_test\",\"type\":\"checkout.session.completed\"}";

        StripePaymentService.IsValidSignature(payload, Sign(payload, now), Secret, now)
            .Should().BeTrue();
    }

    [Fact]
    public void Rejects_tampered_payloads()
    {
        var now = DateTimeOffset.UtcNow;
        var signature = Sign("{\"id\":\"evt_test\"}", now);

        StripePaymentService.IsValidSignature("{\"id\":\"evt_other\"}", signature, Secret, now)
            .Should().BeFalse();
    }

    [Fact]
    public void Rejects_stale_and_malformed_signatures()
    {
        var now = DateTimeOffset.UtcNow;
        var payload = "{}";

        StripePaymentService.IsValidSignature(payload, Sign(payload, now.AddMinutes(-6)), Secret, now)
            .Should().BeFalse();
        StripePaymentService.IsValidSignature(payload, "t=bad,v1=not-hex", Secret, now)
            .Should().BeFalse();
    }

    private static string Sign(string payload, DateTimeOffset at)
    {
        var timestamp = at.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);
        var digest = HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secret),
            Encoding.UTF8.GetBytes($"{timestamp}.{payload}"));
        return $"t={timestamp},v1={Convert.ToHexString(digest).ToLowerInvariant()}";
    }
}
