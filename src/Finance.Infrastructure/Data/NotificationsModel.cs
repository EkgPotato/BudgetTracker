using Finance.Domain.Entities;
using Finance.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Data;

internal static class NotificationsModel
{
    public static void ConfigureNotifications(this ModelBuilder builder)
    {
        builder.Entity<NotificationPreference>(entity =>
        {
            entity.HasKey(item => item.UserId);
            entity.Property(item => item.Language).HasMaxLength(2);
            entity.HasOne<FinanceUser>().WithMany().HasForeignKey(item => item.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<BillNotificationRule>(entity =>
        {
            entity.HasKey(item => new { item.UserId, item.BillId });
            entity.HasOne<FinanceUser>().WithMany().HasForeignKey(item => item.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<RecurringBill>().WithMany().HasForeignKey(item => item.BillId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PersonalReminder>(entity =>
        {
            entity.Property(item => item.Name).HasMaxLength(100);
            entity.HasIndex(item => new { item.UserId, item.DueOn });
            entity.HasIndex(item => item.DueOn);
            entity.HasOne<FinanceUser>().WithMany().HasForeignKey(item => item.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<NotificationDevice>(entity =>
        {
            entity.Property(item => item.Label).HasMaxLength(80);
            entity.Property(item => item.EndpointHash).HasMaxLength(64).IsUnicode(false);
            entity.Property(item => item.Endpoint).HasMaxLength(2048);
            entity.Property(item => item.PublicKey).HasMaxLength(100).IsUnicode(false);
            entity.Property(item => item.Auth).HasMaxLength(32).IsUnicode(false);
            entity.HasIndex(item => item.EndpointHash).IsUnique();
            entity.HasOne<FinanceUser>().WithMany().HasForeignKey(item => item.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<NotificationDelivery>(entity =>
        {
            entity.Property(item => item.Id).HasMaxLength(64).IsUnicode(false);
            entity.Property(item => item.Version).IsConcurrencyToken();
            entity.HasIndex(item => item.SendOn);
        });
    }
}
