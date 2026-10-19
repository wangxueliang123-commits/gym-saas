using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FrontDeskConsume : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "OrderId",
                table: "RevenueRecognitions",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "MemberCouponId",
                table: "Orders",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Remark",
                table: "Orders",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OrderId",
                table: "RevenueRecognitions");

            migrationBuilder.DropColumn(
                name: "MemberCouponId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "Remark",
                table: "Orders");
        }
    }
}
