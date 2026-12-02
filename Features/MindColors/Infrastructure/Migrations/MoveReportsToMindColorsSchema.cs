using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ebadanie.Features.MindColors;

[DbContext(typeof(ReportStorageContext))]
[Migration("20261201180000_MoveReportsToMindColorsSchema")]
public sealed class MoveReportsToMindColorsSchema : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
        {
            throw new NotSupportedException($"Unsupported database provider: {ActiveProvider}");
        }

        migrationBuilder.EnsureSchema("MindColors");
        migrationBuilder.RenameTable(name: "Reports", schema: "dbo", newSchema: "MindColors");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
        {
            throw new NotSupportedException($"Unsupported database provider: {ActiveProvider}");
        }

        migrationBuilder.RenameTable(name: "Reports", schema: "MindColors", newSchema: "dbo");
    }
}
