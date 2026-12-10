using Dorm.Infrastructure.Modules.Billing.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dorm.Infrastructure.Modules.Billing.Configurations;

public class TariffConfiguration : IEntityTypeConfiguration<Tariff>
{
    public void Configure(EntityTypeBuilder<Tariff> b)
    {
        b.ToTable("Tariffs", t =>
        {
            t.HasCheckConstraint("ck_tariff_unit_price", "\"UnitPrice\" > 0");
            t.HasCheckConstraint("ck_tariff_dates", "\"EffectiveTo\" IS NULL OR \"EffectiveTo\" >= \"EffectiveFrom\"");
        });
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.UtilityType).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.UnitPrice).HasColumnType("numeric(18,0)");
        b.Property(x => x.EffectiveFrom).HasColumnType("date");
        b.Property(x => x.EffectiveTo).HasColumnType("date");
        b.HasIndex(x => x.Code).IsUnique();
        // Moi loai chi 1 tariff hien hanh; chan ca truong hop 2 request tao cung luc.
        b.HasIndex(x => x.UtilityType).IsUnique().HasFilter("\"EffectiveTo\" IS NULL")
            .HasDatabaseName("ux_tariff_current_per_type");
    }
}
