using Application.Common.Settings;
using Domain.Users;
using Domain.Users.ValueObjects;
using Infrastructure.Persistence.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.Identity;

/// <summary>
/// Idempotent startup seeding for the identity/authorization layer.
///
/// The API only lets an existing Admin/SuperAdmin grant roles, and
/// <see cref="UserRole.SuperAdmin"/> is deliberately not assignable through
/// the public endpoints. Without this seeder a fresh database has no path to
/// its first administrator. It is opt-in (<c>Seed:Enabled</c>) and reads the
/// account details from configuration so no default credentials are baked
/// into the repository.
/// </summary>
public sealed class IdentitySeeder
{
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _dbContext;
    private readonly SeedSettings _settings;
    private readonly ILogger<IdentitySeeder> _logger;

    public IdentitySeeder(
        RoleManager<IdentityRole> roleManager,
        UserManager<ApplicationUser> userManager,
        AppDbContext dbContext,
        IOptions<SeedSettings> settings,
        ILogger<IdentitySeeder> logger)
    {
        _roleManager = roleManager;
        _userManager = userManager;
        _dbContext = dbContext;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (!_settings.Enabled)
        {
            _logger.LogDebug("Startup seeding is disabled (Seed:Enabled = false).");
            return;
        }

        await EnsureIdentityRolesAsync(ct);
        await EnsureSuperAdminAsync(ct);
        await EnsureDemoUserAsync(_settings.DemoCustomer, UserRole.Customer, ct);
        await EnsureDemoUserAsync(_settings.DemoDispatcher, UserRole.Dispatcher, ct);
        await EnsureDemoUserAsync(_settings.DemoAdmin, UserRole.Admin, ct);
        await EnsureDemoUserAsync(_settings.DemoSuperAdmin, UserRole.SuperAdmin, ct);
    }

    private async Task EnsureDemoUserAsync(DemoUserSeedSettings options, UserRole role, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(options.Email) || string.IsNullOrWhiteSpace(options.Username) || string.IsNullOrWhiteSpace(options.Password))
            return;

        var emailResult = Email.Create(options.Email);
        var usernameResult = Username.Create(options.Username);
        if (emailResult.IsFailure || usernameResult.IsFailure)
        {
            _logger.LogError("{Role} seed skipped because the configured email or username is invalid.", role);
            return;
        }

        var email = emailResult.Value;
        var username = usernameResult.Value;
        var identityUser = await _userManager.FindByEmailAsync(email.Value);
        if (identityUser is null)
        {
            identityUser = new ApplicationUser
            {
                UserName = username.Value,
                Email = email.Value,
                EmailConfirmed = true
            };
            var createResult = await _userManager.CreateAsync(identityUser, options.Password);
            if (!createResult.Succeeded)
            {
                _logger.LogError("{Role} seed failed: {Errors}", role, string.Join("; ", createResult.Errors.Select(e => e.Description)));
                return;
            }
        }

        var roleName = role.ToString();
        if (!await _userManager.IsInRoleAsync(identityUser, roleName))
        {
            var roleResult = await _userManager.AddToRoleAsync(identityUser, roleName);
            if (!roleResult.Succeeded)
            {
                _logger.LogError("Could not assign {Role} to seeded user: {Errors}", role, string.Join("; ", roleResult.Errors.Select(e => e.Description)));
                return;
            }
        }

        if (await _dbContext.DomainUsers.AnyAsync(user => user.Email == email, ct))
            return;

        var domainUserResult = User.Create(identityUser.Id, email, username,
            options.FirstName, options.LastName, false, false, role);
        if (domainUserResult.IsFailure)
        {
            _logger.LogError("{Role} domain-user seed failed: {Error}", role, domainUserResult.Error.Message);
            return;
        }

        var domainUser = domainUserResult.Value;
        var confirmResult = domainUser.ConfirmEmail();
        if (confirmResult.IsFailure)
            _logger.LogWarning("Could not confirm seeded {Role} user {Email}: {Error}", role, email.Value, confirmResult.Error.Message);

        _dbContext.DomainUsers.Add(domainUser);
        await _dbContext.SaveChangesAsync(ct);
        _logger.LogInformation("Seeded demo {Role} user {Email}.", role, email.Value);
    }

    /// <summary>Create every application role so role checks never fail on a fresh DB.</summary>
    private async Task EnsureIdentityRolesAsync(CancellationToken ct)
    {
        foreach (var role in Enum.GetValues<UserRole>())
        {
            var roleName = role.ToString();
            if (await _roleManager.RoleExistsAsync(roleName))
                continue;

            var result = await _roleManager.CreateAsync(new IdentityRole(roleName));
            if (result.Succeeded)
            {
                _logger.LogInformation("Created identity role {Role}.", roleName);
            }
            else
            {
                _logger.LogError(
                    "Could not create identity role {Role}: {Errors}",
                    roleName,
                    string.Join("; ", result.Errors.Select(e => e.Description)));
            }
        }
    }

    private async Task EnsureSuperAdminAsync(CancellationToken ct)
    {
        var options = _settings.SuperAdmin;
        if (string.IsNullOrWhiteSpace(options.Email)
            || string.IsNullOrWhiteSpace(options.Username)
            || string.IsNullOrWhiteSpace(options.Password))
        {
            _logger.LogWarning(
                "Seed:Enabled is true but Seed:SuperAdmin Email/Username/Password is incomplete; " +
                "skipping SuperAdmin seeding. Provide Seed__SuperAdmin__Email, " +
                "Seed__SuperAdmin__Username and Seed__SuperAdmin__Password.");
            return;
        }

        var emailResult = Email.Create(options.Email);
        if (emailResult.IsFailure)
        {
            _logger.LogError("SuperAdmin seed skipped: invalid email. {Error}", emailResult.Error.Message);
            return;
        }

        var usernameResult = Username.Create(options.Username);
        if (usernameResult.IsFailure)
        {
            _logger.LogError("SuperAdmin seed skipped: invalid username. {Error}", usernameResult.Error.Message);
            return;
        }

        var email = emailResult.Value;
        var username = usernameResult.Value;

        // Idempotent: a second startup (or a re-run) must not create duplicates.
        var existingDomainUser = await _dbContext.DomainUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email == email, ct);
        if (existingDomainUser is not null)
        {
            _logger.LogInformation(
                "SuperAdmin seed skipped: a domain user with email {Email} already exists.",
                email.Value);
            return;
        }

        var identityUser = await _userManager.FindByEmailAsync(email.Value);
        if (identityUser is null)
        {
            identityUser = new ApplicationUser
            {
                UserName = username.Value,
                Email = email.Value,
                // Seeded system accounts are trusted and must be able to sign
                // in immediately; there is no mailbox to confirm.
                EmailConfirmed = true
            };

            var createResult = await _userManager.CreateAsync(identityUser, options.Password);
            if (!createResult.Succeeded)
            {
                _logger.LogError(
                    "SuperAdmin seed failed while creating the identity user {Email}: {Errors}",
                    email.Value,
                    string.Join("; ", createResult.Errors.Select(e => e.Description)));
                return;
            }
        }
        else if (!identityUser.EmailConfirmed)
        {
            identityUser.EmailConfirmed = true;
            var updateResult = await _userManager.UpdateAsync(identityUser);
            if (!updateResult.Succeeded)
            {
                _logger.LogError(
                    "SuperAdmin seed failed while confirming the identity user {Email}: {Errors}",
                    email.Value,
                    string.Join("; ", updateResult.Errors.Select(e => e.Description)));
                return;
            }
        }

        var roleName = UserRole.SuperAdmin.ToString();
        if (!await _userManager.IsInRoleAsync(identityUser, roleName))
        {
            var roleResult = await _userManager.AddToRoleAsync(identityUser, roleName);
            if (!roleResult.Succeeded)
            {
                _logger.LogError(
                    "SuperAdmin seed failed while assigning the {Role} role: {Errors}",
                    roleName,
                    string.Join("; ", roleResult.Errors.Select(e => e.Description)));
                return;
            }
        }

        var userResult = User.Create(
            identityUser.Id,
            email,
            username,
            options.FirstName,
            options.LastName,
            isEmailTaken: false,
            isUsernameTaken: false,
            UserRole.SuperAdmin);

        if (userResult.IsFailure)
        {
            _logger.LogError(
                "SuperAdmin seed failed while creating the domain user {Email}: {Error}",
                email.Value,
                userResult.Error.Message);
            return;
        }

        var domainUser = userResult.Value;
        var confirmResult = domainUser.ConfirmEmail();
        if (confirmResult.IsFailure)
        {
            _logger.LogWarning(
                "Seeded SuperAdmin {Email} could not be marked as confirmed: {Error}",
                email.Value,
                confirmResult.Error.Message);
        }

        _dbContext.DomainUsers.Add(domainUser);
        await _dbContext.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Seeded SuperAdmin {Email} with username {Username}. Change the password after first sign-in.",
            email.Value,
            username.Value);
    }
}
