using Dorm.Infrastructure.Modules.Billing.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dorm.Infrastructure.Modules.Billing.Configurations;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> b)
    {
        b.ToTable("Payments", t =>
        {
            t.HasCheckConstraint("ck_payment_amount", "\"Amount\" > 0");
            // BR-34: chuyen khoan bat buoc co ma tham chieu
            t.HasCheckConstraint("ck_payment_reference",
                "\"Method\" <> 'BankTransfer' OR (\"ReferenceNo\" IS NOT NULL AND btrim(\"ReferenceNo\") <> '')");
        });
        b.Property(x => x.Amount).HasColumnType("numeric(18,0)");
        b.Property(x => x.Method).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.ReferenceNo).HasMaxLength(50);
        b.HasIndex(x => x.PaidAt);
        b.HasOne(x => x.Invoice).WithMany(x => x.Payments).HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Recorder).WithMany().HasForeignKey(x => x.RecordedBy).OnDelete(DeleteBehavior.Restrict);
    }
}
