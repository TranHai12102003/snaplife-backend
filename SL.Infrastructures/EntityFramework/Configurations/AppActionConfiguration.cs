using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SL.Domain.Entities;

namespace SL.Infrastructures.EntityFramework.Configurations
{
    public sealed class AppActionConfiguration : IEntityTypeConfiguration<AppAction>
    {
        public void Configure(EntityTypeBuilder<AppAction> builder)
        {
            builder.ToTable("Actions", t =>
            {
                t.HasCheckConstraint(
                    "CK_Actions_Id_PowerOfTwo",
                    "[Id] > 0 AND ([Id] & ([Id] - 1)) = 0");
            });

            builder.HasKey(a => a.Id);

            builder.Property(a => a.Id)
                .ValueGeneratedNever();

            builder.Property(a => a.Name)
                .HasMaxLength(100)
                .IsRequired();

            builder.Property(a => a.SortOrder)
                .HasDefaultValue(0);

            builder.Property(a => a.IsActive)
                .HasDefaultValue(true);
        }
    }
}
