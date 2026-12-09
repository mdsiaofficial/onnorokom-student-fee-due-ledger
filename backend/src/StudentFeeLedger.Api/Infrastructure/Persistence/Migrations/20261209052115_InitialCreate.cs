using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentFeeLedger.Api.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "branches",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                code = table.Column<short>(type: "smallint", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_branches", x => x.id);
                table.CheckConstraint("ck_branches_code_range", "code BETWEEN 1 AND 999");
            });

        migrationBuilder.CreateTable(
            name: "programs",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_programs", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "branch_receipt_counters",
            columns: table => new
            {
                branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                last_seq = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_branch_receipt_counters", x => x.branch_id);
                table.ForeignKey(
                    name: "fk_branch_receipt_counters_branches_branch_id",
                    column: x => x.branch_id,
                    principalTable: "branches",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "courses",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                program_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                current_fee = table.Column<long>(type: "bigint", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_courses", x => x.id);
                table.CheckConstraint("ck_courses_current_fee_positive", "current_fee > 0");
                table.ForeignKey(
                    name: "fk_courses_programs_program_id",
                    column: x => x.program_id,
                    principalTable: "programs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "students",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                program_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                mobile = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                discount_percent = table.Column<decimal>(type: "numeric(5,2)", nullable: false),
                total_fee = table.Column<long>(type: "bigint", nullable: false),
                discount_amount = table.Column<long>(type: "bigint", nullable: false),
                total_payable = table.Column<long>(type: "bigint", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_students", x => x.id);
                table.CheckConstraint("ck_students_amounts_consistent", "total_fee >= 0 AND discount_amount >= 0 AND total_payable = total_fee - discount_amount AND total_payable >= 0");
                table.CheckConstraint("ck_students_discount_percent_range", "discount_percent BETWEEN 0 AND 100");
                table.ForeignKey(
                    name: "fk_students_branches_branch_id",
                    column: x => x.branch_id,
                    principalTable: "branches",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_students_programs_program_id",
                    column: x => x.program_id,
                    principalTable: "programs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "payments",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                student_id = table.Column<Guid>(type: "uuid", nullable: false),
                branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                receipt_no = table.Column<string>(type: "character(10)", fixedLength: true, maxLength: 10, nullable: false),
                receipt_seq = table.Column<long>(type: "bigint", nullable: false),
                amount = table.Column<long>(type: "bigint", nullable: false),
                received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                idempotency_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_payments", x => x.id);
                table.CheckConstraint("ck_payments_amount_positive", "amount > 0");
                table.ForeignKey(
                    name: "fk_payments_branches_branch_id",
                    column: x => x.branch_id,
                    principalTable: "branches",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_payments_students_student_id",
                    column: x => x.student_id,
                    principalTable: "students",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "student_courses",
            columns: table => new
            {
                student_id = table.Column<Guid>(type: "uuid", nullable: false),
                course_id = table.Column<Guid>(type: "uuid", nullable: false),
                fee_at_admission = table.Column<long>(type: "bigint", nullable: false),
                discount_share = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_student_courses", x => new { x.student_id, x.course_id });
                table.CheckConstraint("ck_student_courses_amounts", "fee_at_admission >= 0 AND discount_share >= 0 AND discount_share <= fee_at_admission");
                table.ForeignKey(
                    name: "fk_student_courses_courses_course_id",
                    column: x => x.course_id,
                    principalTable: "courses",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_student_courses_students_student_id",
                    column: x => x.student_id,
                    principalTable: "students",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "payment_reversals",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                reversed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_payment_reversals", x => x.id);
                table.ForeignKey(
                    name: "fk_payment_reversals_branches_branch_id",
                    column: x => x.branch_id,
                    principalTable: "branches",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_payment_reversals_payments_payment_id",
                    column: x => x.payment_id,
                    principalTable: "payments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_branches_code",
            table: "branches",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_branches_name",
            table: "branches",
            column: "name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_courses_program_id_name",
            table: "courses",
            columns: new[] { "program_id", "name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_payment_reversals_branch_id_reversed_at",
            table: "payment_reversals",
            columns: new[] { "branch_id", "reversed_at" });

        migrationBuilder.CreateIndex(
            name: "ix_payment_reversals_payment_id",
            table: "payment_reversals",
            column: "payment_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_payments_branch_id_receipt_seq",
            table: "payments",
            columns: new[] { "branch_id", "receipt_seq" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_payments_branch_id_received_at",
            table: "payments",
            columns: new[] { "branch_id", "received_at" });

        migrationBuilder.CreateIndex(
            name: "ix_payments_idempotency_key",
            table: "payments",
            column: "idempotency_key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_payments_receipt_no",
            table: "payments",
            column: "receipt_no",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_payments_student_id",
            table: "payments",
            column: "student_id");

        migrationBuilder.CreateIndex(
            name: "ix_student_courses_course_id",
            table: "student_courses",
            column: "course_id");

        migrationBuilder.CreateIndex(
            name: "ix_students_branch_id",
            table: "students",
            column: "branch_id");

        migrationBuilder.CreateIndex(
            name: "ix_students_created_at",
            table: "students",
            column: "created_at");

        migrationBuilder.CreateIndex(
            name: "ix_students_mobile",
            table: "students",
            column: "mobile");

        migrationBuilder.CreateIndex(
            name: "ix_students_name",
            table: "students",
            column: "name");

        migrationBuilder.CreateIndex(
            name: "ix_students_program_id",
            table: "students",
            column: "program_id");

        // The ledger is append-only: payments and reversals can never be updated or deleted.
        migrationBuilder.Sql(@"
CREATE FUNCTION prevent_ledger_mutation() RETURNS trigger AS $$
BEGIN
    RAISE EXCEPTION '% on % is not allowed: the ledger is append-only', TG_OP, TG_TABLE_NAME USING ERRCODE = 'restrict_violation';
END;
$$ LANGUAGE plpgsql;");
        migrationBuilder.Sql("CREATE TRIGGER trg_payments_append_only BEFORE UPDATE OR DELETE ON payments FOR EACH ROW EXECUTE FUNCTION prevent_ledger_mutation();");
        migrationBuilder.Sql("CREATE TRIGGER trg_payment_reversals_append_only BEFORE UPDATE OR DELETE ON payment_reversals FOR EACH ROW EXECUTE FUNCTION prevent_ledger_mutation();");
        migrationBuilder.Sql(@"
CREATE FUNCTION prevent_ledger_truncate() RETURNS trigger AS $$
BEGIN
    RAISE EXCEPTION 'TRUNCATE on % is not allowed: the ledger is append-only', TG_TABLE_NAME USING ERRCODE = 'restrict_violation';
END;
$$ LANGUAGE plpgsql;");
        migrationBuilder.Sql("CREATE TRIGGER trg_payments_no_truncate BEFORE TRUNCATE ON payments FOR EACH STATEMENT EXECUTE FUNCTION prevent_ledger_truncate();");
        migrationBuilder.Sql("CREATE TRIGGER trg_payment_reversals_no_truncate BEFORE TRUNCATE ON payment_reversals FOR EACH STATEMENT EXECUTE FUNCTION prevent_ledger_truncate();");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_payment_reversals_no_truncate ON payment_reversals;");
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_payments_no_truncate ON payments;");
        migrationBuilder.Sql("DROP FUNCTION IF EXISTS prevent_ledger_truncate();");
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_payment_reversals_append_only ON payment_reversals;");
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_payments_append_only ON payments;");
        migrationBuilder.Sql("DROP FUNCTION IF EXISTS prevent_ledger_mutation();");
        migrationBuilder.DropTable(
            name: "branch_receipt_counters");

        migrationBuilder.DropTable(
            name: "payment_reversals");

        migrationBuilder.DropTable(
            name: "student_courses");

        migrationBuilder.DropTable(
            name: "payments");

        migrationBuilder.DropTable(
            name: "courses");

        migrationBuilder.DropTable(
            name: "students");

        migrationBuilder.DropTable(
            name: "branches");

        migrationBuilder.DropTable(
            name: "programs");
    }
}
