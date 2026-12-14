using Domain.Claims;
using Domain.Drivers;
using Domain.Inventory;
using Domain.Invoices;
using Domain.Payments;
using Domain.SharedKernel;
using Domain.Shifts;
using Domain.Shipments;
using Domain.Users;
using Domain.Vehicles;
using Domain.Warehouse;
using Infrastructure.Payments;
using Infrastructure.Identity;
using Infrastructure.Persistence.Entities;
using Infrastructure.Persistence.Outbox;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Infrastructure.Persistence.Data
{
    // Identity stores ApplicationUser/AspNetRoles in this same context. The
    // ASP.NET Identity stores registered in Program.cs resolve their sets from
    // this model; without IdentityDbContext, every UserManager call throws
    // "Cannot create a DbSet for 'ApplicationUser' because this type is not
    // included in the model for the context."
    public class AppDbContext : IdentityDbContext<ApplicationUser>
    {
        public DbSet<Vehicle> Vehicles { get; set; }
        public DbSet<VehicleFuelReading> VehicleFuelReadings { get; set; }
        public DbSet<Driver> Drivers { get; set; }
        public DbSet<Shift> Shifts { get; set; }
        public DbSet<Shipment> Shipments { get; set; }
        public DbSet<InventoryItem> InventoryItems { get; set; }
        public DbSet<InventoryMovement> InventoryMovements { get; set; }
        public DbSet<Warehouse> Warehouse { get; set; }
        public DbSet<InsuranceClaim> InsuranceClaims { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }
        public DbSet<Payment> Payments { get; set; }
        // Named DomainUsers to avoid colliding with IdentityDbContext.Users
        // (DbSet<ApplicationUser>).
        public DbSet<User> DomainUsers { get; set; }
        public DbSet<Invoice> Invoices { get; set; }
        public DbSet<OutboxMessage> OutboxMessages { get; set; }
        public DbSet<StripeWebhookReceipt> StripeWebhookReceipts { get; set; }
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Ignore<DomainEvent>();

            // Apply all configurations automatically
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

            ApplyOptimisticConcurrencyTokens(modelBuilder);
        }

        /// <summary>
        /// Maps the inherited <see cref="Entity{TId}.RowVersion"/> as a real
        /// database-generated rowversion token for every aggregate/entity table.
        ///
        /// Owned entity types (for example <c>MaintenanceSchedule</c>, which is
        /// persisted through <c>Vehicle</c>) share their owner's rowversion, so
        /// the inherited property is ignored there instead of duplicating a
        /// column that nobody reads.
        /// </summary>
        private static void ApplyOptimisticConcurrencyTokens(ModelBuilder modelBuilder)
        {
            const string propertyName = nameof(Entity<object>.RowVersion);

            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                if (!IsEntityType(entityType.ClrType))
                    continue;

                // Owned types are configured through their owner; mapping a
                // rowversion here would require a non-owned builder. The owner
                // ignores the inherited property explicitly.
                if (entityType.IsOwned())
                    continue;

                modelBuilder.Entity(entityType.ClrType)
                    .Property(propertyName)
                    .IsRowVersion();
            }
        }

        private static bool IsEntityType(Type clrType)
        {
            for (var current = clrType; current is not null; current = current.BaseType)
            {
                if (current.IsGenericType &&
                    current.GetGenericTypeDefinition() == typeof(Entity<>))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
