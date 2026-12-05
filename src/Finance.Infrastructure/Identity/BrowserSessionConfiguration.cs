using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finance.Infrastructure.Identity;

public sealed class BrowserSessionConfiguration : IEntityTypeConfiguration<BrowserSession>
{
    public void Configure(EntityTypeBuilder<BrowserSession> entity)
    {
        entity.ToTable("BrowserSessions");
        entity.HasKey(session => session.KeyHash);
        entity.Property(session => session.KeyHash).HasMaxLength(64).IsUnicode(false);
        entity.Property(session => session.UserId).HasMaxLength(450);
        entity.HasIndex(session => session.ExpiresAtUtc);
        entity.HasIndex(session => session.UserId);
        entity.HasOne<FinanceUser>().WithMany().HasForeignKey(session => session.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
