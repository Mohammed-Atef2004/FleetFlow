using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Application.Features.Users;
using FluentAssertions;
using Infrastructure.Identity;
using Infrastructure.Persistence.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.WebUtilities;

namespace API.Tests.Integration;

/// <summary>
/// End-to-end tests that exercise the real HTTP pipeline. They cover the
/// cross-cutting pieces the unit tests cannot: routing, the Problem Details
/// contract, JWT authentication, the outbox interceptor and pagination.
/// </summary>
public class ApiIntegrationTests
{
    [Fact]
    public async Task Customer_can_register_and_log_in_in_development_email_mode()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var registration = await client.PostAsJsonAsync("/api/authentication/register", new
        {
            email = "new.customer@slfms.test", username = "newcustomer",
            password = "CustomerPass3!", firstName = "New", lastName = "Customer",
        });

        registration.StatusCode.Should().Be(HttpStatusCode.OK,
            await registration.Content.ReadAsStringAsync());

        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var createdUser = await users.FindByEmailAsync("new.customer@slfms.test");
            createdUser.Should().NotBeNull();
            createdUser!.EmailConfirmed.Should().BeTrue();
        }

        var login = await client.PostAsJsonAsync("/api/authentication/login", new
        {
            email = "new.customer@slfms.test", password = "CustomerPass3!",
        });

        login.StatusCode.Should().Be(HttpStatusCode.OK,
            await login.Content.ReadAsStringAsync());

        using var payload = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        payload.RootElement.GetProperty("value").GetProperty("token").GetString()
            .Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Customer_must_confirm_the_email_link_before_login_in_smtp_mode()
    {
        await using var factory = new ApiFactory(useEmailTestSink: true);
        var client = factory.CreateClient();
        var registration = await client.PostAsJsonAsync("/api/authentication/register", new
        {
            email = "mail.customer@slfms.test", username = "mailcustomer",
            password = "CustomerPass4!", firstName = "Mail", lastName = "Customer",
        });
        registration.StatusCode.Should().Be(HttpStatusCode.OK,
            await registration.Content.ReadAsStringAsync());

        var emailSink = factory.Services.GetRequiredService<EmailTestSink>();
        var confirmationLink = emailSink.ConfirmationLink;
        confirmationLink.Should().NotBeNull();

        var blockedLogin = await client.PostAsJsonAsync("/api/authentication/login", new
        {
            email = "mail.customer@slfms.test", password = "CustomerPass4!",
        });
        blockedLogin.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var query = QueryHelpers.ParseQuery(new Uri(confirmationLink!).Query);
        var confirmation = await client.GetAsync(
            "/api/authentication/confirm-email" +
            $"?userId={Uri.EscapeDataString(query["userId"].ToString())}" +
            $"&token={Uri.EscapeDataString(query["token"].ToString())}");
        confirmation.StatusCode.Should().Be(HttpStatusCode.OK,
            await confirmation.Content.ReadAsStringAsync());

        var replayedConfirmation = await client.GetAsync(
            "/api/authentication/confirm-email" +
            $"?userId={Uri.EscapeDataString(query["userId"].ToString())}" +
            $"&token={Uri.EscapeDataString(query["token"].ToString())}");
        replayedConfirmation.StatusCode.Should().Be(HttpStatusCode.OK,
            "confirming an already-confirmed account should be safely idempotent");

        var login = await client.PostAsJsonAsync("/api/authentication/login", new
        {
            email = "mail.customer@slfms.test", password = "CustomerPass4!",
        });
        login.StatusCode.Should().Be(HttpStatusCode.OK,
            await login.Content.ReadAsStringAsync());

        using var loginPayload = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var oldRefreshToken = loginPayload.RootElement.GetProperty("value")
            .GetProperty("refreshToken").GetString()!;

        var unknownForgotPassword = await client.PostAsJsonAsync("/api/authentication/forgot-password", new
        {
            email = "unknown@slfms.test",
        });
        var forgotPassword = await client.PostAsJsonAsync("/api/authentication/forgot-password", new
        {
            email = "mail.customer@slfms.test",
        });
        unknownForgotPassword.StatusCode.Should().Be(HttpStatusCode.OK);
        forgotPassword.StatusCode.Should().Be(HttpStatusCode.OK);
        (await unknownForgotPassword.Content.ReadAsStringAsync())
            .Should().Be(await forgotPassword.Content.ReadAsStringAsync());
        var resetLink = emailSink.PasswordResetLink;
        resetLink.Should().NotBeNull();
        var resetQuery = QueryHelpers.ParseQuery(new Uri(resetLink!).Query);

        var reset = await client.PostAsJsonAsync("/api/authentication/reset-password", new
        {
            userId = Guid.Parse(resetQuery["userId"].ToString()),
            token = resetQuery["token"].ToString(),
            newPassword = "CustomerPass5!",
            twoFactorCode = (string?)null,
        });
        reset.StatusCode.Should().Be(HttpStatusCode.OK,
            await reset.Content.ReadAsStringAsync());

        var replayedReset = await client.PostAsJsonAsync("/api/authentication/reset-password", new
        {
            userId = Guid.Parse(resetQuery["userId"].ToString()),
            token = resetQuery["token"].ToString(),
            newPassword = "CustomerPass6!",
            twoFactorCode = (string?)null,
        });
        replayedReset.IsSuccessStatusCode.Should().BeFalse(
            "a password-reset token must be invalidated after a successful reset");

        (await client.GetAsync("/api/profile")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var oldRefresh = await factory.CreateClient().PostAsJsonAsync(
            "/api/authentication/refresh-token", new { refreshToken = oldRefreshToken });
        oldRefresh.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var newPasswordLogin = await client.PostAsJsonAsync("/api/authentication/login", new
        {
            email = "mail.customer@slfms.test", password = "CustomerPass5!",
        });
        newPasswordLogin.StatusCode.Should().Be(HttpStatusCode.OK,
            await newPasswordLogin.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Expired_email_confirmation_and_password_reset_links_are_rejected()
    {
        await using var factory = new ApiFactory(
            useEmailTestSink: true,
            identityTokenLifespan: TimeSpan.FromSeconds(10));
        var client = factory.CreateClient();
        var registration = await client.PostAsJsonAsync("/api/authentication/register", new
        {
            email = "expired.links@slfms.test", username = "expiredlinks",
            password = "CustomerPass8!", firstName = "Expired", lastName = "Links",
        });
        registration.StatusCode.Should().Be(HttpStatusCode.OK,
            await registration.Content.ReadAsStringAsync());

        var emailSink = factory.Services.GetRequiredService<EmailTestSink>();
        var confirmationQuery = QueryHelpers.ParseQuery(new Uri(emailSink.ConfirmationLink!).Query);
        var confirmation = await client.GetAsync(
            "/api/authentication/confirm-email" +
            $"?userId={Uri.EscapeDataString(confirmationQuery["userId"].ToString())}" +
            $"&token={Uri.EscapeDataString(confirmationQuery["token"].ToString())}");
        confirmation.StatusCode.Should().Be(HttpStatusCode.OK,
            await confirmation.Content.ReadAsStringAsync());

        var forgotPassword = await client.PostAsJsonAsync("/api/authentication/forgot-password", new
        {
            email = "expired.links@slfms.test",
        });
        forgotPassword.StatusCode.Should().Be(HttpStatusCode.OK);
        var resetQuery = QueryHelpers.ParseQuery(new Uri(emailSink.PasswordResetLink!).Query);

        await Task.Delay(TimeSpan.FromSeconds(11));

        var expiredConfirmation = await client.GetAsync(
            "/api/authentication/confirm-email" +
            $"?userId={Uri.EscapeDataString(confirmationQuery["userId"].ToString())}" +
            $"&token={Uri.EscapeDataString(confirmationQuery["token"].ToString())}");
        expiredConfirmation.IsSuccessStatusCode.Should().BeFalse();

        var expiredReset = await client.PostAsJsonAsync("/api/authentication/reset-password", new
        {
            userId = Guid.Parse(resetQuery["userId"].ToString()),
            token = resetQuery["token"].ToString(),
            newPassword = "CustomerPass9!",
            twoFactorCode = (string?)null,
        });
        expiredReset.IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task Password_reset_email_delivery_failure_keeps_generic_response_and_is_audited()
    {
        await using var factory = new ApiFactory(useEmailTestSink: true);
        var client = factory.CreateClient();
        var registration = await client.PostAsJsonAsync("/api/authentication/register", new
        {
            email = "mail.failure@slfms.test", username = "mailfailure",
            password = "CustomerPass10!", firstName = "Mail", lastName = "Failure",
        });
        registration.StatusCode.Should().Be(HttpStatusCode.OK,
            await registration.Content.ReadAsStringAsync());

        var emailSink = factory.Services.GetRequiredService<EmailTestSink>();
        var confirmationQuery = QueryHelpers.ParseQuery(new Uri(emailSink.ConfirmationLink!).Query);
        var confirmation = await client.GetAsync(
            "/api/authentication/confirm-email" +
            $"?userId={Uri.EscapeDataString(confirmationQuery["userId"].ToString())}" +
            $"&token={Uri.EscapeDataString(confirmationQuery["token"].ToString())}");
        confirmation.StatusCode.Should().Be(HttpStatusCode.OK);

        emailSink.FailPasswordResetDelivery = true;
        var knownAccount = await client.PostAsJsonAsync("/api/authentication/forgot-password", new
        {
            email = "mail.failure@slfms.test",
        });
        var unknownAccount = await client.PostAsJsonAsync("/api/authentication/forgot-password", new
        {
            email = "unknown.mail.failure@slfms.test",
        });
        knownAccount.StatusCode.Should().Be(HttpStatusCode.OK);
        unknownAccount.StatusCode.Should().Be(HttpStatusCode.OK);
        (await knownAccount.Content.ReadAsStringAsync())
            .Should().Be(await unknownAccount.Content.ReadAsStringAsync());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.AuditLogs.Should().Contain(entry => entry.Action == AuditActions.UserForgotPassword
            && !entry.Succeeded
            && entry.FailureReason == "Simulated email delivery failure.");
    }

    [Fact]
    public async Task Liveness_probe_is_public()
    {
        await using var factory = new ApiFactory();

        var response = await factory.CreateClient().GetAsync("/health/live");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Protected_endpoint_rejects_a_missing_token_with_problem_details()
    {
        await using var factory = new ApiFactory();

        var response = await factory.CreateClient().GetAsync("/api/profile");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task Business_endpoints_require_authentication_by_default()
    {
        await using var factory = new ApiFactory();

        // No [Authorize] on ShipmentsController: the fallback policy must
        // protect it anyway.
        var response = await factory.CreateClient().GetAsync("/api/shipments");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Readiness_probe_stays_public_and_reports_healthy()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();

        // Touch the host so the in-memory database is created, then probe.
        await factory.LoginAsync();

        var response = await client.GetAsync("/health/ready");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Authentication_endpoint_is_rate_limited_per_client()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();

        // ApiFactory pins the login policy to 10 requests per 60 seconds.
        var responses = new List<HttpResponseMessage>();
        for (var attempt = 0; attempt < 11; attempt++)
        {
            responses.Add(await client.PostAsJsonAsync("/api/authentication/login", new
            {
                email = "rate-limit@slfms.test",
                password = "WrongPassword!1",
            }));
        }

        var throttled = responses[^1];
        throttled.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        throttled.Content.Headers.ContentType!.MediaType
            .Should().Be("application/problem+json");
    }

    [Fact]
    public async Task Email_confirmation_token_attempts_are_rate_limited_per_client()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var responses = new List<HttpResponseMessage>();

        for (var attempt = 0; attempt < 11; attempt++)
        {
            responses.Add(await client.GetAsync(
                $"/api/authentication/confirm-email?userId={Guid.NewGuid()}&token=%25%25%25"));
        }

        responses[^1].StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Email_change_requests_are_rate_limited_per_authenticated_account()
    {
        await using var factory = new ApiFactory();
        var customer = await factory.LoginCustomerAsync();
        var responses = new List<HttpResponseMessage>();

        for (var attempt = 0; attempt < 6; attempt++)
        {
            responses.Add(await customer.Client.PostAsJsonAsync("/api/profile/change-email", new
            {
                newEmail = "next.email@slfms.test",
                currentPassword = "CustomerPass1!",
                twoFactorCode = (string?)null,
            }));
        }

        responses.Take(5).Should().OnlyContain(response => response.StatusCode == HttpStatusCode.OK);
        responses[^1].StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        var otherCustomer = await factory.LoginOtherCustomerAsync();
        var otherAccountRequest = await otherCustomer.Client.PostAsJsonAsync("/api/profile/change-email", new
        {
            newEmail = "other.next.email@slfms.test",
            currentPassword = "CustomerPass2!",
            twoFactorCode = (string?)null,
        });
        otherAccountRequest.StatusCode.Should().Be(HttpStatusCode.OK,
            "email-change limits should be isolated per account even when users share an IP");
    }

    [Fact]
    public async Task Five_failed_password_attempts_lock_customer_until_admin_unlocks_account()
    {
        await using var factory = new ApiFactory();
        var customer = await factory.LoginCustomerAsync();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var response = await customer.Client.PostAsJsonAsync("/api/authentication/login", new
            {
                email = "customer@slfms.test",
                password = "WrongPassword!1",
            });
            response.IsSuccessStatusCode.Should().BeFalse();
        }

        Guid customerId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var lockedCustomer = await db.DomainUsers.SingleAsync(user => user.Email.Value == "customer@slfms.test");
            lockedCustomer.FailedLoginAttempts.Should().Be(5);
            lockedCustomer.LockedUntil.Should().NotBeNull();
            customerId = lockedCustomer.Id;
        }

        var correctPasswordWhileLocked = await customer.Client.PostAsJsonAsync("/api/authentication/login", new
        {
            email = "customer@slfms.test",
            password = "CustomerPass1!",
        });
        correctPasswordWhileLocked.IsSuccessStatusCode.Should().BeFalse();

        var admin = await factory.LoginAsync();
        var unlock = await admin.Client.PostAsync($"/api/admin/users/{customerId}/unlock", content: null);
        unlock.StatusCode.Should().Be(HttpStatusCode.NoContent,
            await unlock.Content.ReadAsStringAsync());

        var loginAfterUnlock = await customer.Client.PostAsJsonAsync("/api/authentication/login", new
        {
            email = "customer@slfms.test",
            password = "CustomerPass1!",
        });
        loginAfterUnlock.StatusCode.Should().Be(HttpStatusCode.OK,
            await loginAfterUnlock.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_token_authorizes_the_profile_endpoint()
    {
        await using var factory = new ApiFactory();
        var login = await factory.LoginAsync();

        var response = await login.Client.GetAsync("/api/profile");

        response.StatusCode.Should().Be(
            HttpStatusCode.OK,
            $"body={await response.Content.ReadAsStringAsync()} " +
            $"www={string.Join(",", response.Headers.WwwAuthenticate)}");

        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        payload.RootElement.GetProperty("email").GetString().Should().Be(ApiFactory.AdminEmail);
    }

    [Fact]
    public async Task Dashboard_summary_returns_global_counters_for_an_authenticated_user()
    {
        await using var factory = new ApiFactory();
        var login = await factory.LoginAsync();

        var response = await login.Client.GetAsync("/api/dashboard/summary");

        response.StatusCode.Should().Be(
            HttpStatusCode.OK,
            $"body={await response.Content.ReadAsStringAsync()}");

        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = payload.RootElement;
        root.GetProperty("totalShipments").GetInt32().Should().Be(0);
        root.GetProperty("trackedVehicles").GetInt32().Should().Be(0);
        root.GetProperty("pendingClaims").GetInt32().Should().Be(0);
        root.GetProperty("totalPaidAmount").GetDecimal().Should().Be(0m);
    }

    [Fact]
    public async Task Refresh_token_is_persisted_as_a_digest()
    {
        await using var factory = new ApiFactory();
        var login = await factory.LoginAsync();

        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var identity = await users.FindByEmailAsync(ApiFactory.AdminEmail);

        identity.Should().NotBeNull();
        identity!.RefreshToken.Should().NotBeNullOrWhiteSpace();
        identity.RefreshToken.Should().NotBe(login.RefreshToken);
        identity.RefreshToken.Should().Be(
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(login.RefreshToken))));
    }

    [Fact]
    public async Task Refresh_token_rotates_and_authorizes_the_new_access_token()
    {
        await using var factory = new ApiFactory();
        var login = await factory.LoginAsync();

        var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/authentication/refresh-token",
            new { refreshToken = login.RefreshToken });

        response.StatusCode.Should().Be(
            HttpStatusCode.OK,
            $"body={await response.Content.ReadAsStringAsync()}");

        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var value = payload.RootElement.GetProperty("value");
        var newAccessToken = value.GetProperty("token").GetString()!;
        var newRefreshToken = value.GetProperty("refreshToken").GetString()!;

        newAccessToken.Should().NotBeNullOrWhiteSpace();
        newRefreshToken.Should().NotBe(login.RefreshToken);

        // The freshly issued access token must be accepted by the pipeline.
        var authorized = factory.CreateClient();
        authorized.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", newAccessToken);

        var profile = await authorized.GetAsync("/api/profile");
        profile.StatusCode.Should().Be(HttpStatusCode.OK);

        // The presented token was rotated and can never be replayed.
        var replayed = await factory.CreateClient().PostAsJsonAsync(
            "/api/authentication/refresh-token",
            new { refreshToken = login.RefreshToken });

        replayed.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        replayed.Content.Headers.ContentType!.MediaType
            .Should().Be("application/problem+json");
    }

    [Fact]
    public async Task Logout_revokes_current_access_and_refresh_tokens()
    {
        await using var factory = new ApiFactory();
        var login = await factory.LoginAsync();

        var logout = await login.Client.PostAsync("/api/authentication/logout", content: null);
        logout.StatusCode.Should().Be(HttpStatusCode.OK);

        (await login.Client.GetAsync("/api/profile")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var refresh = await factory.CreateClient().PostAsJsonAsync(
            "/api/authentication/refresh-token",
            new { refreshToken = login.RefreshToken });
        refresh.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Admin_cannot_assign_the_reserved_super_admin_role()
    {
        await using var factory = new ApiFactory();
        var admin = await factory.LoginAsync();

        var response = await admin.Client.PutAsJsonAsync(
            $"/api/admin/users/{Guid.NewGuid()}/role",
            new { newRole = 3 });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest,
            await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Admin_cannot_grant_admin_or_modify_an_admin_account()
    {
        await using var factory = new ApiFactory();
        var admin = await factory.LoginAsync();
        var customer = await factory.LoginCustomerAsync();

        using var customerProfile = JsonDocument.Parse(await (await customer.Client.GetAsync("/api/profile"))
            .Content.ReadAsStringAsync());
        var customerId = customerProfile.RootElement.GetProperty("id").GetGuid();

        var promotion = await admin.Client.PutAsJsonAsync(
            $"/api/admin/users/{customerId}/role", new { newRole = 2 });
        promotion.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var adminProfile = JsonDocument.Parse(await (await admin.Client.GetAsync("/api/profile"))
            .Content.ReadAsStringAsync());
        var adminId = adminProfile.RootElement.GetProperty("id").GetGuid();

        var demotion = await admin.Client.PutAsJsonAsync(
            $"/api/admin/users/{adminId}/role", new { newRole = 1 });
        demotion.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Admin_cannot_change_lifecycle_or_unlock_another_admin_account()
    {
        await using var factory = new ApiFactory();
        var admin = await factory.LoginAsync();
        var otherAdmin = await factory.LoginOtherAdminAsync();

        using var targetProfile = JsonDocument.Parse(await (await otherAdmin.Client.GetAsync("/api/profile"))
            .Content.ReadAsStringAsync());
        var targetId = targetProfile.RootElement.GetProperty("id").GetGuid();

        (await admin.Client.PostAsJsonAsync($"/api/admin/users/{targetId}/deactivate", new { reason = "test" }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await admin.Client.PostAsJsonAsync($"/api/admin/users/{targetId}/reactivate", new { }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var delete = await admin.Client.SendAsync(new HttpRequestMessage(
            HttpMethod.Delete, $"/api/admin/users/{targetId}")
        {
            Content = JsonContent.Create(new { reason = "test" }),
        });
        delete.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await admin.Client.PostAsync($"/api/admin/users/{targetId}/unlock", content: null))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Role_change_invalidates_old_access_token_and_refresh_uses_current_role()
    {
        await using var factory = new ApiFactory();
        var admin = await factory.LoginAsync();
        var customer = await factory.LoginCustomerAsync();

        using var profile = JsonDocument.Parse(await (await customer.Client.GetAsync("/api/profile"))
            .Content.ReadAsStringAsync());
        var customerId = profile.RootElement.GetProperty("id").GetGuid();

        var changeRole = await admin.Client.PutAsJsonAsync(
            $"/api/admin/users/{customerId}/role", new { newRole = 1 });
        changeRole.StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await customer.Client.GetAsync("/api/dashboard/summary"))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var refreshed = await factory.CreateClient().PostAsJsonAsync(
            "/api/authentication/refresh-token", new { refreshToken = customer.RefreshToken });
        refreshed.StatusCode.Should().Be(HttpStatusCode.OK,
            await refreshed.Content.ReadAsStringAsync());
        using var refreshedBody = JsonDocument.Parse(await refreshed.Content.ReadAsStringAsync());
        var accessToken = refreshedBody.RootElement.GetProperty("value").GetProperty("token").GetString()!;
        var dispatcherClient = factory.CreateClient();
        dispatcherClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);
        (await dispatcherClient.GetAsync("/api/dashboard/summary")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Deactivation_invalidates_existing_access_and_refresh_tokens()
    {
        await using var factory = new ApiFactory();
        var admin = await factory.LoginAsync();
        var customer = await factory.LoginCustomerAsync();

        using var profile = JsonDocument.Parse(await (await customer.Client.GetAsync("/api/profile"))
            .Content.ReadAsStringAsync());
        var customerId = profile.RootElement.GetProperty("id").GetGuid();

        var deactivate = await admin.Client.PostAsJsonAsync(
            $"/api/admin/users/{customerId}/deactivate", new { reason = "integration test" });
        deactivate.StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await customer.Client.GetAsync("/api/profile")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var refresh = await factory.CreateClient().PostAsJsonAsync(
            "/api/authentication/refresh-token", new { refreshToken = customer.RefreshToken });
        refresh.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Concurrent_refresh_requests_only_rotate_a_token_once()
    {
        await using var factory = new ApiFactory();
        var login = await factory.LoginAsync();

        var responses = await Task.WhenAll(
            RefreshAsync(factory, login.RefreshToken),
            RefreshAsync(factory, login.RefreshToken));

        responses.Count(response => response.StatusCode == HttpStatusCode.OK).Should().Be(1);
        responses.Count(response => response.StatusCode == HttpStatusCode.Unauthorized).Should().Be(1);
        responses.Should().NotContain(response => response.StatusCode == HttpStatusCode.InternalServerError);
    }

    private static Task<HttpResponseMessage> RefreshAsync(ApiFactory factory, string refreshToken) =>
        factory.CreateClient().PostAsJsonAsync(
            "/api/authentication/refresh-token", new { refreshToken });

    [Fact]
    public async Task Shipment_list_returns_one_page_plus_metadata()
    {
        await using var factory = new ApiFactory();
        var login = await factory.LoginAsync();
        var client = login.Client;

        for (var index = 0; index < 5; index++)
            await CreateShipmentAsync(client, $"TRK-PAGE-{index:000}");

        var response = await client.GetAsync("/api/shipments?pageNumber=2&pageSize=2");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = payload.RootElement;

        root.GetProperty("items").GetArrayLength().Should().Be(2);
        root.GetProperty("pageNumber").GetInt32().Should().Be(2);
        root.GetProperty("pageSize").GetInt32().Should().Be(2);
        root.GetProperty("totalCount").GetInt32().Should().Be(5);
        root.GetProperty("totalPages").GetInt32().Should().Be(3);
        root.GetProperty("hasPreviousPage").GetBoolean().Should().BeTrue();
        root.GetProperty("hasNextPage").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Page_size_is_clamped_to_the_server_maximum()
    {
        await using var factory = new ApiFactory();
        var login = await factory.LoginAsync();

        var response = await login.Client
            .GetAsync("/api/shipments?pageNumber=1&pageSize=1000");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        payload.RootElement.GetProperty("pageSize").GetInt32().Should().Be(100);
    }

    [Fact]
    public async Task Creating_a_shipment_persists_its_domain_event_in_the_outbox()
    {
        await using var factory = new ApiFactory();
        var login = await factory.LoginAsync();

        await CreateShipmentAsync(login.Client, "TRK-OUTBOX-1");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var messages = await db.OutboxMessages.ToListAsync();
        messages.Should().NotBeEmpty();
        messages.Should().OnlyContain(message => message.ProcessedOnUtc == null);
        messages.Should().Contain(message => message.Type.Contains("Shipment"));
    }

    private static async Task<Guid> CreateShipmentAsync(HttpClient client, string trackingNumber)
    {
        var response = await client.PostAsJsonAsync("/api/shipments", new
        {
            senderId = "sender-1",
            street = "1 Test Street",
            city = "Cairo",
            state = "Cairo",
            zipCode = "11511",
            country = "Egypt",
            apartmentUnit = (string?)null,
            trackingNumber,
            priority = 0,
            recipientName = "Recipient",
            recipientPhone = "+201000000000",
            specialInstructions = (string?)null,
        });

        response.StatusCode.Should().Be(
            HttpStatusCode.Created,
            await response.Content.ReadAsStringAsync());

        return await response.Content.ReadFromJsonAsync<Guid>();
    }
}
