using Nepenthes.Domain.Auditing;
using Nepenthes.Domain.Identity;
using Nepenthes.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Nepenthes.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.Property(user => user.FullName).HasMaxLength(User.FullNameMaxLength).IsRequired();
        builder.Property(user => user.Username).HasMaxLength(User.UsernameMaxLength).IsRequired();
        builder.Property(user => user.PasswordHash).HasMaxLength(User.PasswordHashMaxLength).IsUnicode(false).IsRequired();
        builder.Property(user => user.Role).HasConversion<string>().HasMaxLength(20);

        builder.HasIndex(user => user.Username).IsUnique();
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens");

        builder.Property(token => token.TokenHash).HasMaxLength(RefreshToken.TokenHashLength).IsFixedLength().IsUnicode(false).IsRequired();

        builder.HasOne(token => token.User).WithMany().HasForeignKey(token => token.UserId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(token => token.TokenHash).IsUnique();
        builder.HasIndex(token => new { token.UserId, token.RevokedAt });
    }
}

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");

        builder.Property(log => log.Action).HasConversion<string>().HasMaxLength(40);
        builder.Property(log => log.EntityType).HasMaxLength(AuditLog.EntityTypeMaxLength).IsRequired();
        builder.Property(log => log.EntityId).HasMaxLength(AuditLog.EntityIdMaxLength).IsRequired();
        builder.Property(log => log.Reason).HasMaxLength(AuditLog.ReasonMaxLength);
        builder.Property(log => log.IpAddress).HasMaxLength(AuditLog.IpAddressMaxLength).IsUnicode(false);

        builder.HasOne(log => log.User).WithMany().HasForeignKey(log => log.UserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(log => log.OccurredAt);
        builder.HasIndex(log => new { log.EntityType, log.EntityId });
        builder.HasIndex(log => new { log.Action, log.OccurredAt });
    }
}

internal sealed class BusinessSettingsConfiguration : IEntityTypeConfiguration<BusinessSettings>
{
    public void Configure(EntityTypeBuilder<BusinessSettings> builder)
    {
        builder.ToTable("BusinessSettings", table => table.HasCheckConstraint("CK_BusinessSettings_Singleton", $"[Id] = {BusinessSettings.SingletonId}"));

        builder.Property(settings => settings.Id).ValueGeneratedNever();
        builder.Property(settings => settings.BusinessName).HasMaxLength(BusinessSettings.BusinessNameMaxLength).IsRequired();
        builder.Property(settings => settings.TaxId).HasMaxLength(BusinessSettings.TaxIdMaxLength);
        builder.Property(settings => settings.Address).HasMaxLength(BusinessSettings.AddressMaxLength);
        builder.Property(settings => settings.Phone).HasMaxLength(BusinessSettings.PhoneMaxLength);
        builder.Property(settings => settings.CurrencyCode).HasMaxLength(3).IsFixedLength().IsUnicode(false).IsRequired();
        builder.Property(settings => settings.TimeZoneId).HasMaxLength(BusinessSettings.TimeZoneIdMaxLength).IsRequired();
        builder.Property(settings => settings.TicketFooter).HasMaxLength(BusinessSettings.TicketFooterMaxLength);
    }
}
