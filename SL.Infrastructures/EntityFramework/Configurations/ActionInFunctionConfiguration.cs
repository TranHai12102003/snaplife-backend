using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SL.Domain.Entities;

namespace SL.Infrastructures.EntityFramework.Configurations
{
    public sealed class ActionInFunctionConfiguration : IEntityTypeConfiguration<ActionInFunction>
    {
        public void Configure(EntityTypeBuilder<ActionInFunction> builder)
        {
            builder.ToTable("ActionInFunctions");

            builder.HasKey(aif => new { aif.FunctionId, aif.ActionId });

            builder.Property(aif => aif.FunctionId)
                .HasMaxLength(50)
                .IsRequired();

            builder.HasOne(aif => aif.Function)
                .WithMany(f => f.ActionInFunctions)
                .HasForeignKey(aif => aif.FunctionId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(aif => aif.Action)
                .WithMany(a => a.ActionInFunctions)
                .HasForeignKey(aif => aif.ActionId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
