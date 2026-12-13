using Application.Common.Interfaces;
using Domain.SharedKernel;

namespace API.Tests.Integration;

/// <summary>Captures account links for HTTP integration tests without external email.</summary>
public sealed class EmailTestSink : IEmailService
{
    public string? ConfirmationLink { get; private set; }
    public string? PasswordResetLink { get; private set; }
    public bool FailPasswordResetDelivery { get; set; }

    public Task<Result> SendConfirmationEmailAsync(string email, string name, string confirmationLink, CancellationToken ct = default)
    {
        ConfirmationLink = confirmationLink;
        return Task.FromResult(Result.Success());
    }

    public Task<Result> SendPasswordResetEmailAsync(string email, string name, string token, CancellationToken ct = default)
    {
        if (FailPasswordResetDelivery)
            return Task.FromResult(Result.Failure(new Error("Email.DeliveryFailed", "Simulated email delivery failure.")));

        PasswordResetLink = token;
        return Task.FromResult(Result.Success());
    }

    public Task<Result> SendEmailAsync(string to, string subject, string body, CancellationToken ct = default) =>
        Task.FromResult(Result.Success());

    public Task<Result> SendEmailChangeWarningAsync(string email, string name, CancellationToken ct = default) =>
        Task.FromResult(Result.Success());

    public Task<Result> SendEmailChangeConfirmationAsync(string email, string name, string link, CancellationToken ct = default) =>
        Task.FromResult(Result.Success());

    public Task<Result> SendActivationReminderEmailAsync(string email, string name, string link, CancellationToken ct = default)
    {
        ConfirmationLink = link;
        return Task.FromResult(Result.Success());
    }
}
