using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ebadanie.Features.MindColors;

[DbContext(typeof(ReportStorageContext))]
[Migration("20261201000000_CreateReportStorage")]
public sealed class CreateReportStorage : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Reports",
            columns: table => new
            {
                Id = table.Column<Guid>(nullable: false),
                AccessHash = table.Column<string>(maxLength: 64, nullable: false),
                ExpiresTicks = table.Column<long>(nullable: false),
                Payload = table.Column<byte[]>(nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_Reports", x => x.Id));
        migrationBuilder.CreateIndex("IX_Reports_AccessHash", "Reports", "AccessHash", unique: true);
        migrationBuilder.CreateIndex("IX_Reports_ExpiresTicks", "Reports", "ExpiresTicks");
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable("Reports");
}
