using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentFeeLedger.Api.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261210072729_AddReversalReceiptNo : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "receipt_no",
            table: "payment_reversals",
            type: "character(10)",
            fixedLength: true,
            maxLength: 10,
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "receipt_seq",
            table: "payment_reversals",
            type: "bigint",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_payment_reversals_branch_id_receipt_seq",
            table: "payment_reversals",
            columns: new[] { "branch_id", "receipt_seq" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_payment_reversals_receipt_no",
            table: "payment_reversals",
            column: "receipt_no",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_payment_reversals_branch_id_receipt_seq",
            table: "payment_reversals");

        migrationBuilder.DropIndex(
            name: "ix_payment_reversals_receipt_no",
            table: "payment_reversals");

        migrationBuilder.DropColumn(
            name: "receipt_no",
            table: "payment_reversals");

        migrationBuilder.DropColumn(
            name: "receipt_seq",
            table: "payment_reversals");
    }
}
