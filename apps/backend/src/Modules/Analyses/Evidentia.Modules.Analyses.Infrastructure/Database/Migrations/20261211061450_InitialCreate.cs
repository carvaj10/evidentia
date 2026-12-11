using System;
using Evidentia.Modules.Analyses.Domain.Analyses;
using Evidentia.Modules.Analyses.Domain.AnalysisRuns;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Evidentia.Modules.Analyses.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "analyses");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:Enum:analyses.analysis_agent", "auditor,contractual,investigator,negotiator,reporter,verifier")
                .Annotation("Npgsql:Enum:analyses.analysis_run_status", "completed,failed,queued,running")
                .Annotation("Npgsql:Enum:analyses.analysis_run_step", "case,documents")
                .Annotation("Npgsql:Enum:analyses.analysis_scope", "case,document");

            migrationBuilder.CreateTable(
                name: "analyses",
                schema: "analyses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    case_id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scope = table.Column<AnalysisScope>(type: "analyses.analysis_scope", nullable: false),
                    evidence_id = table.Column<Guid>(type: "uuid", nullable: true),
                    agent = table.Column<AnalysisAgent>(type: "analyses.analysis_agent", nullable: false),
                    summary = table.Column<string>(type: "text", nullable: true),
                    confidence = table.Column<double>(type: "double precision", nullable: true),
                    findings = table.Column<string>(type: "jsonb", nullable: false),
                    contradictions = table.Column<string>(type: "jsonb", nullable: false),
                    timeline = table.Column<string>(type: "jsonb", nullable: false),
                    gaps = table.Column<string>(type: "jsonb", nullable: false),
                    stale = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_analyses", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "analysis_runs",
                schema: "analyses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    case_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_by = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<AnalysisRunStatus>(type: "analyses.analysis_run_status", nullable: false),
                    failure_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    step = table.Column<AnalysisRunStep>(type: "analyses.analysis_run_step", nullable: false),
                    documents_analyzed = table.Column<int>(type: "integer", nullable: false),
                    documents_total = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_analysis_runs", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_analyses_case_id_scope",
                schema: "analyses",
                table: "analyses",
                columns: new[] { "case_id", "scope" });

            migrationBuilder.CreateIndex(
                name: "ix_analyses_evidence_id",
                schema: "analyses",
                table: "analyses",
                column: "evidence_id",
                unique: true,
                filter: "scope = 'document'");

            migrationBuilder.CreateIndex(
                name: "ix_analyses_run_id_agent",
                schema: "analyses",
                table: "analyses",
                columns: new[] { "run_id", "agent" },
                unique: true,
                filter: "scope = 'case'");

            migrationBuilder.CreateIndex(
                name: "ix_analysis_runs_case_id",
                schema: "analyses",
                table: "analysis_runs",
                column: "case_id",
                unique: true,
                filter: "status IN ('queued', 'running')");

            migrationBuilder.CreateIndex(
                name: "ix_analysis_runs_case_id_created_at",
                schema: "analyses",
                table: "analysis_runs",
                columns: new[] { "case_id", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "analyses",
                schema: "analyses");

            migrationBuilder.DropTable(
                name: "analysis_runs",
                schema: "analyses");
        }
    }
}
