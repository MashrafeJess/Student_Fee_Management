using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Migrations
{
    /// <inheritdoc />
    public partial class LedgerFunctions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION fee_bd_date(p_at timestamptz)
RETURNS date
LANGUAGE sql
STABLE
AS $fn$
    SELECT (p_at AT TIME ZONE 'Asia/Dhaka')::date;
$fn$;");

            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION fee_next_receipt_no(p_branch_id bigint)
RETURNS char(10)
LANGUAGE plpgsql
AS $fn$
DECLARE
    v_code integer;
    v_seq  bigint;
BEGIN
    SELECT code INTO v_code FROM branches WHERE id = p_branch_id;

    IF v_code IS NULL THEN
        RAISE EXCEPTION 'Unknown branch %', p_branch_id
            USING ERRCODE = 'foreign_key_violation';
    END IF;

    UPDATE branch_receipt_sequences
       SET next_value = next_value + 1,
           updated_at = now()
     WHERE branch_id = p_branch_id
    RETURNING next_value - 1 INTO v_seq;

    IF v_seq IS NULL THEN
        INSERT INTO branch_receipt_sequences (branch_id, next_value)
        VALUES (p_branch_id, 2)
        ON CONFLICT (branch_id)
        DO UPDATE SET next_value = branch_receipt_sequences.next_value + 1,
                      updated_at = now()
        RETURNING next_value - 1 INTO v_seq;
    END IF;

    IF v_seq > 9999999 THEN
        RAISE EXCEPTION 'Receipt series exhausted for branch %', p_branch_id
            USING ERRCODE = 'check_violation';
    END IF;

    RETURN lpad(v_code::text, 3, '0') || lpad(v_seq::text, 7, '0');
END;
$fn$;");

            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION fee_branches_after_insert()
RETURNS trigger
LANGUAGE plpgsql
AS $fn$
BEGIN
    INSERT INTO branch_receipt_sequences (branch_id, next_value)
    VALUES (NEW.id, 1)
    ON CONFLICT (branch_id) DO NOTHING;
    RETURN NEW;
END;
$fn$;");

            migrationBuilder.Sql(@"
DROP TRIGGER IF EXISTS trg_branches_after_insert ON branches;
CREATE TRIGGER trg_branches_after_insert
    AFTER INSERT ON branches
    FOR EACH ROW
    EXECUTE FUNCTION fee_branches_after_insert();");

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

            migrationBuilder.Sql(@"
DROP TRIGGER IF EXISTS trg_payments_before_insert ON payments;
CREATE TRIGGER trg_payments_before_insert
    BEFORE INSERT ON payments
    FOR EACH ROW
    EXECUTE FUNCTION fee_payments_before_insert();");

            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION fee_payments_immutable()
RETURNS trigger
LANGUAGE plpgsql
AS $fn$
BEGIN
    IF TG_OP = 'DELETE' THEN
        RAISE EXCEPTION 'Payment % cannot be deleted; record a reversal instead', OLD.receipt_no
            USING ERRCODE = 'restrict_violation';
    END IF;

    IF NEW.id                  IS DISTINCT FROM OLD.id
    OR NEW.student_id          IS DISTINCT FROM OLD.student_id
    OR NEW.branch_id           IS DISTINCT FROM OLD.branch_id
    OR NEW.amount              IS DISTINCT FROM OLD.amount
    OR NEW.receipt_no          IS DISTINCT FROM OLD.receipt_no
    OR NEW.received_at         IS DISTINCT FROM OLD.received_at
    OR NEW.received_on_bd_date IS DISTINCT FROM OLD.received_on_bd_date
    THEN
        RAISE EXCEPTION 'Payment % is immutable; only a reversal may be recorded', OLD.receipt_no
            USING ERRCODE = 'restrict_violation';
    END IF;

    IF OLD.is_reversed AND NOT NEW.is_reversed THEN
        RAISE EXCEPTION 'Payment % cannot be un-reversed', OLD.receipt_no
            USING ERRCODE = 'restrict_violation';
    END IF;

    RETURN NEW;
END;
$fn$;");

            migrationBuilder.Sql(@"
DROP TRIGGER IF EXISTS trg_payments_immutable ON payments;
CREATE TRIGGER trg_payments_immutable
    BEFORE UPDATE OR DELETE ON payments
    FOR EACH ROW
    EXECUTE FUNCTION fee_payments_immutable();");

            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION fee_payment_reversals_before_insert()
RETURNS trigger
LANGUAGE plpgsql
AS $fn$
DECLARE
    p record;
BEGIN
    IF NEW.reversed_at > now() THEN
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

            migrationBuilder.Sql(@"
DROP TRIGGER IF EXISTS trg_payment_reversals_before_insert ON payment_reversals;
CREATE TRIGGER trg_payment_reversals_before_insert
    BEFORE INSERT ON payment_reversals
    FOR EACH ROW
    EXECUTE FUNCTION fee_payment_reversals_before_insert();");

            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION fee_payment_reversals_immutable()
RETURNS trigger
LANGUAGE plpgsql
AS $fn$
BEGIN
    RAISE EXCEPTION 'Reversals are append-only and cannot be changed or deleted'
        USING ERRCODE = 'restrict_violation';
END;
$fn$;");

            migrationBuilder.Sql(@"
DROP TRIGGER IF EXISTS trg_payment_reversals_immutable ON payment_reversals;
CREATE TRIGGER trg_payment_reversals_immutable
    BEFORE UPDATE OR DELETE ON payment_reversals
    FOR EACH ROW
    EXECUTE FUNCTION fee_payment_reversals_immutable();");

            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION fee_assert_student_totals(p_student_id bigint)
RETURNS void
LANGUAGE plpgsql
AS $fn$
DECLARE
    s          record;
    v_sum      bigint;
    v_courses  integer;
    v_discount bigint;
BEGIN
    SELECT * INTO s FROM students WHERE id = p_student_id;
    IF NOT FOUND THEN
        RETURN;
    END IF;

    SELECT COALESCE(sum(fee), 0), count(*)
      INTO v_sum, v_courses
      FROM student_courses
     WHERE student_id = p_student_id;

    IF v_courses = 0 THEN
        RAISE EXCEPTION 'Student % must be enrolled in at least one course', p_student_id
            USING ERRCODE = 'check_violation',
                  CONSTRAINT = 'ck_students_has_courses';
    END IF;

    IF s.total_fee <> v_sum THEN
        RAISE EXCEPTION 'Student % has total_fee % but its courses sum to %',
            p_student_id, s.total_fee, v_sum
            USING ERRCODE = 'check_violation',
                  CONSTRAINT = 'ck_students_total_fee_matches_courses';
    END IF;

    v_discount := floor(s.total_fee * s.discount_percent / 100.0 + 0.5)::bigint;

    IF s.discount_amount <> v_discount THEN
        RAISE EXCEPTION 'Student % discount_amount % does not match the rounded percentage %',
            p_student_id, s.discount_amount, v_discount
            USING ERRCODE = 'check_violation',
                  CONSTRAINT = 'ck_students_discount_rounding';
    END IF;
END;
$fn$;");

            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION fee_students_assert_totals()
RETURNS trigger
LANGUAGE plpgsql
AS $fn$
BEGIN
    PERFORM fee_assert_student_totals(NEW.id);
    RETURN NULL;
END;
$fn$;");

            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION fee_student_courses_assert_totals()
RETURNS trigger
LANGUAGE plpgsql
AS $fn$
BEGIN
    PERFORM fee_assert_student_totals(COALESCE(NEW.student_id, OLD.student_id));
    RETURN NULL;
END;
$fn$;");

            migrationBuilder.Sql(@"
DROP TRIGGER IF EXISTS trg_students_assert_totals ON students;
CREATE CONSTRAINT TRIGGER trg_students_assert_totals
    AFTER INSERT OR UPDATE OF total_fee, discount_percent, discount_amount, total_payable
    ON students
    DEFERRABLE INITIALLY DEFERRED
    FOR EACH ROW
    EXECUTE FUNCTION fee_students_assert_totals();");

            migrationBuilder.Sql(@"
DROP TRIGGER IF EXISTS trg_student_courses_assert_totals ON student_courses;
CREATE CONSTRAINT TRIGGER trg_student_courses_assert_totals
    AFTER INSERT OR UPDATE OR DELETE ON student_courses
    DEFERRABLE INITIALLY DEFERRED
    FOR EACH ROW
    EXECUTE FUNCTION fee_student_courses_assert_totals();");

            migrationBuilder.Sql(@"
INSERT INTO branch_receipt_sequences (branch_id, next_value)
SELECT b.id, 1 FROM branches b
ON CONFLICT (branch_id) DO NOTHING;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_student_courses_assert_totals ON student_courses;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_students_assert_totals ON students;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_payment_reversals_immutable ON payment_reversals;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_payment_reversals_before_insert ON payment_reversals;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_payments_immutable ON payments;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_payments_before_insert ON payments;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_branches_after_insert ON branches;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS fee_student_courses_assert_totals();");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS fee_students_assert_totals();");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS fee_assert_student_totals(bigint);");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS fee_payment_reversals_immutable();");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS fee_payment_reversals_before_insert();");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS fee_payments_immutable();");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS fee_payments_before_insert();");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS fee_branches_after_insert();");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS fee_next_receipt_no(bigint);");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS fee_bd_date(timestamptz);");
        }
    }
}
