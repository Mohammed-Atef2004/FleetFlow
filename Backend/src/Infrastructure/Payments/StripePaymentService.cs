using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Application.Common.Payments;
using Application.Common.Interfaces;
using Domain.Invoices.ValueObjects;
using Domain.Payments;
using Domain.Payments.ValueObjects;
using Infrastructure.Persistence.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Infrastructure.Payments;

public sealed class StripePaymentService : IStripePaymentService
{
    private static readonly TimeSpan SignatureTolerance = TimeSpan.FromMinutes(5);
    private readonly HttpClient _http;
    private readonly StripeSettings _settings;
    private readonly AppDbContext _db;
    private readonly IPaymentRepository _payments;
    private readonly IUnitOfWork _unitOfWork;

    public StripePaymentService(
        HttpClient http,
        IOptions<StripeSettings> settings,
        AppDbContext db,
        IPaymentRepository payments,
        IUnitOfWork unitOfWork)
    {
        _http = http;
        _settings = settings.Value;
        _db = db;
        _payments = payments;
        _unitOfWork = unitOfWork;
    }

    public async Task<StripeCheckoutSession> CreateCheckoutSessionAsync(
        Payment payment,
        string invoiceDescription,
        CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var amountMinor = ToMinorUnits(payment.Amount);
        var successUrl = AddQueryParameter(_settings.SuccessUrl, "paymentId", payment.Id.Value.ToString("D"));
        var cancelUrl = AddQueryParameter(_settings.CancelUrl, "paymentId", payment.Id.Value.ToString("D"));
        var fields = new Dictionary<string, string>
        {
            ["mode"] = "payment",
            ["success_url"] = successUrl,
            ["cancel_url"] = cancelUrl,
            ["client_reference_id"] = payment.Id.Value.ToString("D"),
            ["metadata[payment_id]"] = payment.Id.Value.ToString("D"),
            ["line_items[0][price_data][currency]"] = _settings.Currency.ToLowerInvariant(),
            ["line_items[0][price_data][unit_amount]"] = amountMinor.ToString(CultureInfo.InvariantCulture),
            ["line_items[0][price_data][product_data][name]"] = invoiceDescription,
            ["line_items[0][quantity]"] = "1",
            ["payment_method_types[0]"] = "card"
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/checkout/sessions")
        {
            Content = new FormUrlEncodedContent(fields)
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _settings.SecretKey);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", $"slfms-payment-{payment.Id.Value:N}");

        using var response = await _http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Stripe Checkout could not be created (HTTP {(int)response.StatusCode}).");

        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        var id = root.TryGetProperty("id", out var idValue) ? idValue.GetString() : null;
        var url = root.TryGetProperty("url", out var urlValue) ? urlValue.GetString() : null;
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(url)
            || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps || uri.Host != "checkout.stripe.com")
            throw new InvalidOperationException("Stripe returned an invalid Checkout Session.");

        return new StripeCheckoutSession(id, uri.ToString());
    }

    public async Task<bool> HandleWebhookAsync(
        string payload,
        string signature,
        CancellationToken cancellationToken)
    {
        EnsureConfigured();
        if (!IsValidSignature(payload, signature, _settings.WebhookSecret, DateTimeOffset.UtcNow))
            return false;

        using var document = JsonDocument.Parse(payload);
        var root = document.RootElement;
        var eventId = ReadString(root, "id");
        var eventType = ReadString(root, "type");
        if (string.IsNullOrWhiteSpace(eventId) || eventId.Length > 255 || string.IsNullOrWhiteSpace(eventType))
            return false;

        if (await _db.StripeWebhookReceipts.AnyAsync(receipt => receipt.EventId == eventId, cancellationToken))
            return true;

        Guid? paymentId = null;
        if (eventType is "checkout.session.completed" or "checkout.session.async_payment_succeeded"
            or "checkout.session.async_payment_failed" or "checkout.session.expired")
        {
            if (!root.TryGetProperty("data", out var data)
                || !data.TryGetProperty("object", out var checkout))
                return false;

            var metadata = checkout.TryGetProperty("metadata", out var metadataValue) ? metadataValue : default;
            var paymentIdText = ReadString(metadata, "payment_id");
            if (!Guid.TryParse(paymentIdText, out var parsedPaymentId))
                return false;
            paymentId = parsedPaymentId;

            var payment = await _payments.GetByIdAsync(new PaymentId(parsedPaymentId), cancellationToken);
            if (payment is null)
                return false;

            var sessionId = ReadString(checkout, "id");
            var currency = ReadString(checkout, "currency");
            var paymentStatus = ReadString(checkout, "payment_status");
            var amountTotal = checkout.TryGetProperty("amount_total", out var amountValue) && amountValue.TryGetInt64(out var total)
                ? total
                : -1;

            if (string.IsNullOrWhiteSpace(sessionId)
                || string.IsNullOrWhiteSpace(payment.CheckoutSessionId)
                || !string.Equals(sessionId, payment.CheckoutSessionId, StringComparison.Ordinal))
                return false;

            if (eventType is "checkout.session.completed" or "checkout.session.async_payment_succeeded")
            {
                if (!string.Equals(currency, _settings.Currency, StringComparison.OrdinalIgnoreCase)
                    || amountTotal != ToMinorUnits(payment.Amount)
                    || !string.Equals(paymentStatus, "paid", StringComparison.Ordinal))
                    return false;

                if (payment.Status != Domain.Payments.Enums.PaymentStatus.Processed)
                {
                    var transactionId = ReadString(checkout, "payment_intent") ?? sessionId;
                    var processed = payment.Process(transactionId);
                    if (processed.IsFailure)
                        return false;
                }
            }
            else if (payment.Status == Domain.Payments.Enums.PaymentStatus.Pending)
            {
                var failed = payment.Fail(sessionId, eventType == "checkout.session.expired"
                    ? "Stripe Checkout session expired."
                    : "Stripe reported that the payment failed.");
                if (failed.IsFailure)
                    return false;
            }
        }

        _db.StripeWebhookReceipts.Add(new StripeWebhookReceipt
        {
            EventId = eventId,
            ReceivedAtUtc = DateTime.UtcNow,
            PaymentId = paymentId
        });
        await _unitOfWork.CompleteAsync(cancellationToken);
        return true;
    }

    internal static bool IsValidSignature(string payload, string header, string secret, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(payload) || string.IsNullOrWhiteSpace(header) || string.IsNullOrWhiteSpace(secret))
            return false;

        string? timestamp = null;
        var signatures = new List<string>();
        foreach (var part in header.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var split = part.Split('=', 2);
            if (split.Length != 2) continue;
            if (split[0] == "t") timestamp = split[1];
            if (split[0] == "v1") signatures.Add(split[1]);
        }

        if (!long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var unixSeconds)
            || signatures.Count == 0)
            return false;

        DateTimeOffset signedAt;
        try { signedAt = DateTimeOffset.FromUnixTimeSeconds(unixSeconds); }
        catch (ArgumentOutOfRangeException) { return false; }
        if ((now - signedAt).Duration() > SignatureTolerance) return false;

        var signedPayload = Encoding.UTF8.GetBytes($"{timestamp}.{payload}");
        var key = Encoding.UTF8.GetBytes(secret);
        var expected = HMACSHA256.HashData(key, signedPayload);
        foreach (var signature in signatures)
        {
            try
            {
                var actual = Convert.FromHexString(signature);
                if (actual.Length == expected.Length && CryptographicOperations.FixedTimeEquals(actual, expected))
                    return true;
            }
            catch (FormatException) { }
        }
        return false;
    }

    private long ToMinorUnits(decimal amount)
    {
        var scaled = checked(amount * 100m);
        if (scaled != decimal.Truncate(scaled) || scaled <= 0 || scaled > long.MaxValue)
            throw new InvalidOperationException("The invoice total is outside Stripe's supported currency precision or range.");
        return decimal.ToInt64(scaled);
    }

    private void EnsureConfigured()
    {
        if (!_settings.IsConfigured)
            throw new InvalidOperationException("Stripe payment configuration is incomplete.");
    }

    private static string? ReadString(JsonElement element, string property)
        => element.ValueKind == JsonValueKind.Object
           && element.TryGetProperty(property, out var value)
           && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string AddQueryParameter(string url, string name, string value)
    {
        var builder = new UriBuilder(url);
        var addition = $"{Uri.EscapeDataString(name)}={Uri.EscapeDataString(value)}";
        builder.Query = string.IsNullOrEmpty(builder.Query)
            ? addition
            : builder.Query.TrimStart('?') + "&" + addition;
        return builder.Uri.ToString();
    }
}
