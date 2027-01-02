using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace PayCore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ledger_transactions",
                schema: "paycore",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    merchant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attempt_reference = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    amount = table.Column<long>(type: "bigint", nullable: false),
                    currency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ledger_transactions", x => x.id);
                    table.CheckConstraint("ck_ledger_transactions_amount", "amount > 0");
                    table.ForeignKey(
                        name: "FK_ledger_transactions_capture_attempts_payment_id_attempt_ref~",
                        columns: x => new { x.payment_id, x.attempt_reference },
                        principalSchema: "paycore",
                        principalTable: "capture_attempts",
                        principalColumns: new[] { "payment_id", "reference" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ledger_transactions_merchants_merchant_id",
                        column: x => x.merchant_id,
                        principalSchema: "paycore",
                        principalTable: "merchants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ledger_entries",
                schema: "paycore",
                columns: table => new
                {
                    transaction_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_number = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    account = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    direction = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    amount = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ledger_entries", x => new { x.transaction_id, x.line_number });
                    table.CheckConstraint("ck_ledger_entries_amount", "amount > 0");
                    table.ForeignKey(
                        name: "FK_ledger_entries_ledger_transactions_transaction_id",
                        column: x => x.transaction_id,
                        principalSchema: "paycore",
                        principalTable: "ledger_transactions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ledger_transactions_merchant_id",
                schema: "paycore",
                table: "ledger_transactions",
                column: "merchant_id");

            migrationBuilder.CreateIndex(
                name: "IX_ledger_transactions_payment_id_attempt_reference",
                schema: "paycore",
                table: "ledger_transactions",
                columns: new[] { "payment_id", "attempt_reference" });

            migrationBuilder.CreateIndex(
                name: "ux_ledger_transactions_payment_kind",
                schema: "paycore",
                table: "ledger_transactions",
                columns: new[] { "payment_id", "kind" },
                unique: true);

            migrationBuilder.Sql("""
                ALTER TABLE paycore.ledger_transactions ENABLE ROW LEVEL SECURITY;
                ALTER TABLE paycore.ledger_entries ENABLE ROW LEVEL SECURITY;

                -- Checked at commit, when every line has been written. A CHECK constraint
                -- cannot add up several rows.
                CREATE FUNCTION paycore.check_ledger_posting() RETURNS trigger LANGUAGE plpgsql AS $$
                DECLARE
                    target uuid;
                    total bigint;
                BEGIN
                    IF TG_TABLE_NAME = 'ledger_entries' THEN
                        target := NEW.transaction_id;
                    ELSE
                        target := NEW.id;
                    END IF;

                    SELECT t.amount INTO total
                    FROM paycore.ledger_transactions t
                    JOIN paycore.payments p ON p.id = t.payment_id
                    WHERE t.id = target AND p.merchant_id = t.merchant_id
                      AND p.currency = t.currency AND p.amount_captured = t.amount;
                    IF total IS NULL THEN
                        RAISE EXCEPTION 'Ledger posting % does not match its payment', target
                            USING ERRCODE = 'check_violation';
                    END IF;

                    -- Both sides must equal the header, so lines added later are refused too.
                    IF (SELECT coalesce(sum(amount) FILTER (WHERE direction = 'Debit'), 0) <> total
                            OR coalesce(sum(amount) FILTER (WHERE direction = 'Credit'), 0) <> total
                        FROM paycore.ledger_entries WHERE transaction_id = target) THEN
                        RAISE EXCEPTION 'Ledger posting % does not balance', target
                            USING ERRCODE = 'check_violation';
                    END IF;

                    RETURN NULL;
                END $$;

                CREATE CONSTRAINT TRIGGER ledger_transaction_balances
                    AFTER INSERT ON paycore.ledger_transactions
                    DEFERRABLE INITIALLY DEFERRED
                    FOR EACH ROW EXECUTE FUNCTION paycore.check_ledger_posting();
                CREATE CONSTRAINT TRIGGER ledger_entry_balances
                    AFTER INSERT ON paycore.ledger_entries
                    DEFERRABLE INITIALLY DEFERRED
                    FOR EACH ROW EXECUTE FUNCTION paycore.check_ledger_posting();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ledger_entries",
                schema: "paycore");

            migrationBuilder.DropTable(
                name: "ledger_transactions",
                schema: "paycore");

            migrationBuilder.Sql("DROP FUNCTION paycore.check_ledger_posting();");
        }
    }
}
