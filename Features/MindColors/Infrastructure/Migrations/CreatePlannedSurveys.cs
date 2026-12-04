using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ebadanie.Features.MindColors;

[DbContext(typeof(ReportStorageContext))]
[Migration("20261204070000_CreatePlannedSurveys")]
public sealed class CreatePlannedSurveys : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
            throw new NotSupportedException($"Unsupported database provider: {ActiveProvider}");

        migrationBuilder.CreateTable(
            name: "PlannedSurveys", schema: "MindColors",
            columns: table => new
            {
                Id = table.Column<Guid>(nullable: false),
                AdministratorId = table.Column<string>(maxLength: 128, nullable: false),
                AdministratorName = table.Column<string>(maxLength: 256, nullable: false),
                Project = table.Column<string>(maxLength: 256, nullable: false),
                Email = table.Column<string>(maxLength: 254, nullable: false),
                CreatedTicks = table.Column<long>(nullable: false),
                TokenHash = table.Column<string>(maxLength: 64, nullable: true),
                ProtectedToken = table.Column<string>(nullable: true),
                TokenExpiresTicks = table.Column<long>(nullable: true),
                CompletedTicks = table.Column<long>(nullable: true),
                ReportId = table.Column<Guid>(nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlannedSurveys", x => x.Id);
                table.ForeignKey("FK_PlannedSurveys_Reports_ReportId", x => x.ReportId,
                    principalSchema: "MindColors", principalTable: "Reports", principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });
        migrationBuilder.CreateIndex("IX_PlannedSurveys_TokenHash", "PlannedSurveys", "TokenHash",
            schema: "MindColors", unique: true, filter: "[TokenHash] IS NOT NULL");
        migrationBuilder.CreateIndex("IX_PlannedSurveys_ReportId", "PlannedSurveys", "ReportId",
            schema: "MindColors", unique: true, filter: "[ReportId] IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable(name: "PlannedSurveys", schema: "MindColors");
}
