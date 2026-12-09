using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Database.Migrations
{
    /// <inheritdoc />
    public partial class StudentLockFunction : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // pg_advisory_xact_lock returns void, which EF cannot map as a scalar function.
            // Wrapping it in a boolean-returning function lets the lock be taken from LINQ.
            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION fee_lock_student(p_student_id bigint)
RETURNS boolean
LANGUAGE plpgsql
AS $fn$
BEGIN
    PERFORM pg_advisory_xact_lock(p_student_id);
    RETURN true;
END;
$fn$;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS fee_lock_student(bigint);");
        }
    }
}
