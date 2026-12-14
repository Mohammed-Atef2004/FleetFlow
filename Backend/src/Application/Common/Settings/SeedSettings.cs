namespace Application.Common.Settings;

/// <summary>
/// Opt-in startup seeding. Disabled by default so a normal deployment never
/// creates accounts on its own; docker-compose enables it for demo runs and
/// supplies the SuperAdmin password through an environment variable.
/// </summary>
public sealed class SeedSettings
{
    public const string SectionName = "Seed";

    public bool Enabled { get; set; }

    public SuperAdminSeedSettings SuperAdmin { get; set; } = new();

    public DemoUserSeedSettings DemoCustomer { get; set; } = new();
    public DemoUserSeedSettings DemoDispatcher { get; set; } = new();
    public DemoUserSeedSettings DemoAdmin { get; set; } = new();
    public DemoUserSeedSettings DemoSuperAdmin { get; set; } = new();

    public DemoDataSeedSettings DemoData { get; set; } = new();
}

public sealed class DemoUserSeedSettings
{
    public string Email { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
}

public sealed class SuperAdminSeedSettings
{
    public string Email { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FirstName { get; set; } = "System";
    public string LastName { get; set; } = "Administrator";
}

/// <summary>
/// Opt-in demo business data (fleet, warehouses, inventory, shipments,
/// invoices, payments and claims). It only runs when the business tables are
/// empty, so enabling it on a database that already has data is a no-op.
/// </summary>
public sealed class DemoDataSeedSettings
{
    public bool Enabled { get; set; }
}
