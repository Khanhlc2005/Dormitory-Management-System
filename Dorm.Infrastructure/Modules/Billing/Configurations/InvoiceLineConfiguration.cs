using Dorm.Infrastructure.Modules.Billing.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dorm.Infrastructure.Modules.Billing.Configurations;

public class InvoiceLineConfiguration : IEntityTypeConfiguration<InvoiceLine>
{
    public void Configure(EntityTypeBuilder<InvoiceLine> b)
    {
        b.ToTable("InvoiceLines", t =>
        {
            t.HasCheckConstraint("ck_invoice_line_amount", "\"Amount\" >= 0 AND \"Quantity\" >= 0 AND \"UnitPrice\" >= 0");
            // Dong Rent khong gan reading; dong dien/nuoc phai gan reading
            t.HasCheckConstraint("ck_invoice_line_reading",
                "(\"LineType\" = 'Rent' AND \"ReadingId\" IS NULL) OR (\"LineType\" <> 'Rent' AND \"ReadingId\" IS NOT NULL)");
        });
        b.Property(x => x.LineType).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.Quantity).HasColumnType("numeric(12,4)");
        b.Property(x => x.UnitPrice).HasColumnType("numeric(18,0)");
        b.Property(x => x.Amount).HasColumnType("numeric(18,0)");
        b.HasOne(x => x.Invoice).WithMany(x => x.Lines).HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Reading).WithMany().HasForeignKey(x => x.ReadingId).OnDelete(DeleteBehavior.Restrict);
    }
}
