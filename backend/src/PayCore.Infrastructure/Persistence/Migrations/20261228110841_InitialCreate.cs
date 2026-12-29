using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace PayCore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "paycore");

            migrationBuilder.CreateTable(
                name: "merchants",
                schema: "paycore",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_merchants", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "merchant_users",
                schema: "paycore",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    merchant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    supabase_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_merchant_users", x => x.id);
                    table.CheckConstraint("ck_merchant_users_role", "role in ('Owner', 'Admin', 'Viewer')");
                    table.ForeignKey(
                        name: "FK_merchant_users_merchants_merchant_id",
                        column: x => x.merchant_id,
                        principalSchema: "paycore",
                        principalTable: "merchants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "payments",
                schema: "paycore",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    capture_needs_reconciliation = table.Column<bool>(type: "boolean", nullable: false),
                    last_capture_event_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<long>(type: "bigint", nullable: false),
                    currency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    amount_authorized = table.Column<long>(type: "bigint", nullable: false),
                    amount_captured = table.Column<long>(type: "bigint", nullable: false),
                    amount_refunded = table.Column<long>(type: "bigint", nullable: false),
                    failure_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    release_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    release_failure_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    merchant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payments", x => x.id);
                    table.CheckConstraint("ck_payments_amount", "amount > 0");
                    table.CheckConstraint("ck_payments_authorized", "amount_authorized between 0 and amount");
                    table.CheckConstraint("ck_payments_captured", "amount_captured between 0 and amount_authorized");
                    table.CheckConstraint("ck_payments_refunded", "amount_refunded between 0 and amount_captured");
                    table.ForeignKey(
                        name: "FK_payments_merchants_merchant_id",
                        column: x => x.merchant_id,
                        principalSchema: "paycore",
                        principalTable: "merchants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "capture_attempts",
                schema: "paycore",
                columns: table => new
                {
                    reference = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<long>(type: "bigint", nullable: false),
                    issued_by_us = table.Column<bool>(type: "boolean", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    resolved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    contradicted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    refused_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    captured_amount = table.Column<long>(type: "bigint", nullable: false),
                    conflicting_amount = table.Column<long>(type: "bigint", nullable: true),
                    reversed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reversal_reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    conflicting_reversal_reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    sequence = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_capture_attempts", x => new { x.payment_id, x.reference });
                    table.ForeignKey(
                        name: "FK_capture_attempts_payments_payment_id",
                        column: x => x.payment_id,
                        principalSchema: "paycore",
                        principalTable: "payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "capture_lookups",
                schema: "paycore",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    lookup_reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    net_captured_amount = table.Column<long>(type: "bigint", nullable: false),
                    checked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_capture_lookups", x => x.id);
                    table.ForeignKey(
                        name: "FK_capture_lookups_payments_payment_id",
                        column: x => x.payment_id,
                        principalSchema: "paycore",
                        principalTable: "payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "release_attempts",
                schema: "paycore",
                columns: table => new
                {
                    reference = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    last_timed_out_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    resolved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    contradicted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    refused_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    sequence = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_release_attempts", x => new { x.payment_id, x.reference });
                    table.ForeignKey(
                        name: "FK_release_attempts_payments_payment_id",
                        column: x => x.payment_id,
                        principalSchema: "paycore",
                        principalTable: "payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_capture_lookups_payment_id",
                schema: "paycore",
                table: "capture_lookups",
                column: "payment_id");

            migrationBuilder.CreateIndex(
                name: "IX_merchant_users_merchant_id",
                schema: "paycore",
                table: "merchant_users",
                column: "merchant_id");

            migrationBuilder.CreateIndex(
                name: "IX_merchant_users_supabase_user_id",
                schema: "paycore",
                table: "merchant_users",
                column: "supabase_user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payments_merchant_id_created_at_id",
                schema: "paycore",
                table: "payments",
                columns: new[] { "merchant_id", "created_at", "id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_payments_merchant_id_status_created_at_id",
                schema: "paycore",
                table: "payments",
                columns: new[] { "merchant_id", "status", "created_at", "id" },
                descending: new[] { false, false, true, true });

            migrationBuilder.Sql(DatabaseSecurity.LockDown);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "capture_attempts",
                schema: "paycore");

            migrationBuilder.DropTable(
                name: "capture_lookups",
                schema: "paycore");

            migrationBuilder.DropTable(
                name: "merchant_users",
                schema: "paycore");

            migrationBuilder.DropTable(
                name: "release_attempts",
                schema: "paycore");

            migrationBuilder.DropTable(
                name: "payments",
                schema: "paycore");

            migrationBuilder.DropTable(
                name: "merchants",
                schema: "paycore");
        }
    }
}
