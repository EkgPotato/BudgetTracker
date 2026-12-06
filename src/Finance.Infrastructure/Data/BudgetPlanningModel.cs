using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Data;

internal static class BudgetPlanningModel
{
    public static void ConfigureBudgetPlanning(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CategoryLimit>(entity =>
        {
            entity.HasKey(limit => new { limit.BudgetSpaceId, limit.Month, limit.CategoryId });
            entity.Property(limit => limit.Planned).HasPrecision(19, 4);
            entity.Property(limit => limit.Description).HasMaxLength(500);
            entity.Property(limit => limit.Version).IsConcurrencyToken();
            entity.HasOne<BudgetSpace>().WithMany().HasForeignKey(limit => limit.BudgetSpaceId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(limit => limit.Category).WithMany().HasForeignKey(limit => limit.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(table => table.HasCheckConstraint("CK_CategoryLimits_Planned", "[Planned] > 0"));
        });

        modelBuilder.Entity<RecurringBill>(entity =>
        {
            entity.Property(bill => bill.Version).IsConcurrencyToken();
            entity.HasOne<BudgetSpace>().WithMany().HasForeignKey(bill => bill.BudgetSpaceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RecurringBillRevision>(entity =>
        {
            entity.Property(revision => revision.Name).HasMaxLength(100).IsRequired();
            entity.Property(revision => revision.Amount).HasPrecision(19, 4);
            entity.HasIndex(revision => new { revision.BillId, revision.EffectiveFrom });
            entity.HasIndex(revision => revision.BillId).IsUnique().HasFilter("[EffectiveUntil] IS NULL");
            entity.HasOne(revision => revision.Bill).WithMany().HasForeignKey(revision => revision.BillId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(revision => revision.Account).WithMany().HasForeignKey(revision => revision.AccountId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(revision => revision.Category).WithMany().HasForeignKey(revision => revision.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_RecurringBillRevisions_Amount", "[Amount] > 0");
                table.HasCheckConstraint("CK_RecurringBillRevisions_Frequency", "[Frequency] IN (1, 2, 3)");
                table.HasCheckConstraint("CK_RecurringBillRevisions_EffectiveUntil",
                    "[EffectiveUntil] IS NULL OR [EffectiveUntil] >= [EffectiveFrom]");
            });
        });

        modelBuilder.Entity<RecurringBillOccurrence>(entity =>
        {
            entity.HasKey(occurrence => new { occurrence.BillId, occurrence.DueOn });
            entity.Property(occurrence => occurrence.Version).IsConcurrencyToken();
            entity.HasOne(occurrence => occurrence.Revision).WithMany().HasForeignKey(occurrence => occurrence.RevisionId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<FinancialTransaction>().WithMany().HasForeignKey(occurrence => occurrence.TransactionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(occurrence => occurrence.TransactionId).IsUnique().HasFilter("[TransactionId] IS NOT NULL");
            entity.ToTable(table => table.HasCheckConstraint("CK_RecurringBillOccurrences_Status",
                "([Status] = 1 AND [TransactionId] IS NOT NULL) OR ([Status] IN (0, 2) AND [TransactionId] IS NULL)"));
        });
    }
}
