using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DieselManagement.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class DurableNotificationDispatch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "RealtimeSentAt",
                table: "notifications",
                type: "datetime(6)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RealtimeSentAt",
                table: "notifications");
        }
    }
}
