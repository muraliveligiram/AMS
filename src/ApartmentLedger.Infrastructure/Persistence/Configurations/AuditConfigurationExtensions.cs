using ApartmentLedger.Domain.Common;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApartmentLedger.Infrastructure.Persistence.Configurations;

internal static class AuditConfigurationExtensions
{
    public static void ConfigureBase<T>(this EntityTypeBuilder<T> b) where T : BaseEntity
    {
        b.HasKey(e => e.Id);
        b.Property(e => e.CreatedBy).HasMaxLength(256);
        b.Property(e => e.UpdatedBy).HasMaxLength(256);
        b.Property(e => e.DeletedBy).HasMaxLength(256);
    }
}
