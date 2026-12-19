using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SL.Domain.Entities;

namespace SL.Infrastructures.EntityFramework.Configurations
{
    public sealed class AppFunctionConfiguration : IEntityTypeConfiguration<AppFunction>
    {
        public void Configure(EntityTypeBuilder<AppFunction> builder)
        {
            builder.ToTable("Functions");

            builder.HasKey(f => f.Id);

            builder.Property(f => f.Id)
                .HasMaxLength(50)
                .IsRequired();

            builder.Property(f => f.Name)
                .HasMaxLength(200)
                .IsRequired();

            builder.Property(f => f.Url)
                .HasMaxLength(250);

            builder.Property(f => f.ParentId)
                .HasMaxLength(50);

            builder.Property(f => f.CssClass)
                .HasMaxLength(100);

            builder.Property(f => f.SortOrder)
                .HasDefaultValue(0);

            builder.Property(f => f.IsActive)
                .HasDefaultValue(true);

            builder.HasOne(f => f.Parent)
                .WithMany(p => p.Children)
                .HasForeignKey(f => f.ParentId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(f => f.ParentId)
                .HasDatabaseName("IX_Functions_ParentId");
        }
    }
}
