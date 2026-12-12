using System;
using Evidentia.Modules.Evidences.Domain.Evidences;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Evidentia.Modules.Evidences.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "evidences");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:Enum:evidences.evidence_status", "failed,processed,processing,uploaded")
                .Annotation("Npgsql:Enum:evidences.evidence_type", "document,image,pdf,receipt,whatsapp");

            migrationBuilder.CreateTable(
                name: "evidences",
                schema: "evidences",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    case_id = table.Column<Guid>(type: "uuid", nullable: false),
                    uploaded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<EvidenceType>(type: "evidences.evidence_type", nullable: false),
                    file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    storage_path = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    status = table.Column<EvidenceStatus>(type: "evidences.evidence_status", nullable: false),
                    failure_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_evidences", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "evidence_pages",
                schema: "evidences",
                columns: table => new
                {
                    number = table.Column<int>(type: "integer", nullable: false),
                    evidence_id = table.Column<Guid>(type: "uuid", nullable: false),
                    text = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_evidence_pages", x => new { x.evidence_id, x.number });
                    table.ForeignKey(
                        name: "fk_evidence_pages_evidences_evidence_id",
                        column: x => x.evidence_id,
                        principalSchema: "evidences",
                        principalTable: "evidences",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_evidences_case_id_sha256",
                schema: "evidences",
                table: "evidences",
                columns: new[] { "case_id", "sha256" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "evidence_pages",
                schema: "evidences");

            migrationBuilder.DropTable(
                name: "evidences",
                schema: "evidences");
        }
    }
}
