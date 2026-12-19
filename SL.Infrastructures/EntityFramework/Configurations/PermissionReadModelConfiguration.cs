using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SL.Domain.Entities;

namespace SL.Infrastructures.EntityFramework.Configurations
{
    public sealed class PermissionReadModelConfiguration : IEntityTypeConfiguration<PermissionReadModel>
    {
        public void Configure(EntityTypeBuilder<PermissionReadModel> builder)
        {
            // Mapped to SQL Read-Model View dbo.Permissions (FunctionId, ActionId, RoleId)
            builder.HasNoKey();
            builder.ToView("Permissions", "dbo");
        }
    }
}
