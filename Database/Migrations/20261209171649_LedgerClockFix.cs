using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Migrations
{
    /// <inheritdoc />
    public partial class LedgerClockFix : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // now() is the transaction start time, so a timestamp taken by the application after
            // the transaction opened always looks like the future. clock_timestamp() is the real
            // current instant, which is what "cannot be in the future" actually means.
            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION fee_payments_before_insert()
RETURNS trigger
LANGUAGE plpgsql
AS $fn$
BEGIN
    IF NEW.received_at > clock_timestamp() THEN
        RAISE EXCEPTION 'A payment cannot be received in the future (%)', NEW.received_at
            USING ERRCODE = 'check_violation',
                  CONSTRAINT = 'ck_payments_received_at_not_future';
    END IF;

    NEW.received_on_bd_date := fee_bd_date(NEW.received_at);
    RETURN NEW;
END;
$fn$;");

            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION fee_payment_reversals_before_insert()
RETURNS trigger
LANGUAGE plpgsql
AS $fn$
DECLARE
    p record;
BEGIN
    IF NEW.reversed_at > clock_timestamp() THEN
        RAISE EXCEPTION 'A reversal cannot happen in the future (%)', NEW.reversed_at
            USING ERRCODE = 'check_violation',
                  CONSTRAINT = 'ck_payment_reversals_reversed_at_not_future';
    END IF;

    SELECT student_id, branch_id, amount, receipt_no
      INTO p
      FROM payments
     WHERE id = NEW.payment_id
     FOR UPDATE;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Payment % does not exist', NEW.payment_id
            USING ERRCODE = 'foreign_key_violation';
    END IF;

    IF NEW.student_id IS DISTINCT FROM p.student_id
    OR NEW.branch_id  IS DISTINCT FROM p.branch_id
    OR NEW.amount     IS DISTINCT FROM p.amount
    THEN
        RAISE EXCEPTION 'Reversal of receipt % must mirror the payment', p.receipt_no
            USING ERRCODE = 'check_violation',
                  CONSTRAINT = 'ck_payment_reversals_mirrors_payment';
    END IF;

    NEW.reversed_on_bd_date := fee_bd_date(NEW.reversed_at);
    RETURN NEW;
END;
$fn$;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION fee_payments_before_insert()
RETURNS trigger
LANGUAGE plpgsql
AS $fn$
BEGIN
    IF NEW.received_at > now() THEN
        RAISE EXCEPTION 'A payment cannot be received in the future (%)', NEW.received_at
            USING ERRCODE = 'check_violation',
                  CONSTRAINT = 'ck_payments_received_at_not_future';
    END IF;

    NEW.received_on_bd_date := fee_bd_date(NEW.received_at);
    RETURN NEW;
END;
$fn$;");
        }
    }
}
