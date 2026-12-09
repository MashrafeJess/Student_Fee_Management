using Database.Entities;
using Microsoft.EntityFrameworkCore;

namespace Database.Context;

public class FeeLedgerDbContext : DbContext
{
    public const string BranchCodeSequence = "branch_code_seq";

    public FeeLedgerDbContext(DbContextOptions<FeeLedgerDbContext> options) : base(options)
    {
    }

    public DbSet<Branch> Branches => Set<Branch>();

    public DbSet<BranchReceiptSequence> BranchReceiptSequences => Set<BranchReceiptSequence>();

    public DbSet<TrainingProgram> Programs => Set<TrainingProgram>();

    public DbSet<Course> Courses => Set<Course>();

    public DbSet<Student> Students => Set<Student>();

    public DbSet<StudentCourse> StudentCourses => Set<StudentCourse>();

    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<PaymentReversal> PaymentReversals => Set<PaymentReversal>();

    /// <summary>
    /// Next gapless receipt number for a branch. Only valid inside a LINQ query, and only inside the
    /// payment transaction: a rolled back payment must give its number back.
    /// </summary>
    public static string NextReceiptNo(long branchId) =>
        throw new NotSupportedException("Only usable inside a LINQ query.");

    /// <summary>
    /// Takes the transaction-scoped lock on one student's ledger. Only valid inside a LINQ query.
    /// </summary>
    public static bool LockStudentLedger(long studentId) =>
        throw new NotSupportedException("Only usable inside a LINQ query.");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasPostgresExtension("pg_trgm");

        modelBuilder.HasSequence<int>(BranchCodeSequence)
            .StartsAt(1)
            .IncrementsBy(1)
            .HasMin(1)
            .HasMax(999);

        modelBuilder.HasDbFunction(() => NextReceiptNo(default)).HasName("fee_next_receipt_no");
        modelBuilder.HasDbFunction(() => LockStudentLedger(default)).HasName("fee_lock_student");

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FeeLedgerDbContext).Assembly);
    }
}
