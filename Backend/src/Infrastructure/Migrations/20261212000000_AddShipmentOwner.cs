using Infrastructure.Persistence.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Infrastructure.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261212000000_AddShipmentOwner")]
public sealed class AddShipmentOwner : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "OwnerUserId",
            table: "Shipments",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>("PickupApartmentUnit", "Shipments", "nvarchar(50)", maxLength: 50, nullable: true);
        migrationBuilder.AddColumn<string>("PickupCity", "Shipments", "nvarchar(100)", maxLength: 100, nullable: true);
        migrationBuilder.AddColumn<string>("PickupCountry", "Shipments", "nvarchar(100)", maxLength: 100, nullable: true);
        migrationBuilder.AddColumn<string>("PickupState", "Shipments", "nvarchar(100)", maxLength: 100, nullable: true);
        migrationBuilder.AddColumn<string>("PickupStreet", "Shipments", "nvarchar(200)", maxLength: 200, nullable: true);
        migrationBuilder.AddColumn<string>("PickupZipCode", "Shipments", "nvarchar(20)", maxLength: 20, nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Shipments_OwnerUserId",
            table: "Shipments",
            column: "OwnerUserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Shipments_OwnerUserId",
            table: "Shipments");

        migrationBuilder.DropColumn(
            name: "OwnerUserId",
            table: "Shipments");

        migrationBuilder.DropColumn("PickupApartmentUnit", "Shipments");
        migrationBuilder.DropColumn("PickupCity", "Shipments");
        migrationBuilder.DropColumn("PickupCountry", "Shipments");
        migrationBuilder.DropColumn("PickupState", "Shipments");
        migrationBuilder.DropColumn("PickupStreet", "Shipments");
        migrationBuilder.DropColumn("PickupZipCode", "Shipments");
    }
}
