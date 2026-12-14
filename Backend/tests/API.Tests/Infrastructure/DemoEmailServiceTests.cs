using Application.Common.Settings;
using Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace API.Tests.Infrastructure;

public sealed class DemoEmailServiceTests
{
    [Fact]
    public async Task SendEmailAsync_DemoMode_ReturnsSuccessWithoutSmtpCredentials()
    {
        var service = new EmailService(
            Options.Create(new EmailSettings { DeliveryMode = "Demo" }),
            NullLogger<EmailService>.Instance);

        var result = await service.SendEmailAsync(
            "visitor@example.test",
            "Reset password",
            "secret reset token: never log this body");

        Assert.True(result.IsSuccess);
    }
}
