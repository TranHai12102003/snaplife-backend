using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SL.Domain.Configurations;
using SL.Domain.Engine;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.Security;
using SL.Infrastructures.EntityFramework;
using SL.Infrastructures.Identity;
using SL.Infrastructures.Persistence;
using SL.Infrastructures.Persistence.Repositories;
using SL.Infrastructures.Security;
using SL.Infrastructures.Storage;

namespace SL.Infrastructures
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
        {
            // Database Context (resilient SQL Server retry for remote hosts such as Somee)
            services.AddDbContext<SnapLifeContext>(opt =>
                opt.UseSqlServer(
                    configuration.GetConnectionString("SnapLifeDatabase"),
                    sqlOptions =>
                    {
                        sqlOptions.EnableRetryOnFailure(
                            maxRetryCount: 3,
                            maxRetryDelay: TimeSpan.FromSeconds(5),
                            errorNumbersToAdd: null);
                        sqlOptions.CommandTimeout(30);
                    }));

            // ASP.NET Core Identity
            services.AddIdentityCore<AspNetUsers>(options =>
            {
                options.Password.RequireDigit = false;
                options.Password.RequiredLength = 6;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireLowercase = false;
                options.User.RequireUniqueEmail = true;
            })
            .AddRoles<AspNetRoles>()
            .AddEntityFrameworkStores<SnapLifeContext>();

            // Settings
            services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
            services.Configure<BinaryPermissionOptions>(configuration.GetSection(BinaryPermissionOptions.SectionName));
            services.Configure<CloudinarySettings>(configuration.GetSection(CloudinarySettings.SectionName));

            // Http Context & Security Adapters
            services.AddHttpContextAccessor();
            services.AddSingleton<IPermissionMaskEngine, PermissionMaskEngine>();
            services.AddSingleton<IPermissionCacheService, MemoryPermissionCacheService>();
            services.AddScoped<IBinaryPermissionRuntimeResolver, BinaryPermissionRuntimeResolver>();
            services.AddScoped<ICurrentUserService, CurrentUserService>();
            services.AddSingleton<ITokenService, JwtTokenService>();
            services.AddScoped<IIdentityService, IdentityService>();
            services.AddScoped<LocalFileStorageService>();

            var cloudinarySettings = configuration
                .GetSection(CloudinarySettings.SectionName)
                .Get<CloudinarySettings>();
            if (cloudinarySettings?.IsConfigured == true)
            {
                services.AddScoped<IFileStorageService, CloudinaryFileStorageService>();
            }
            else
            {
                services.AddScoped<IFileStorageService>(sp => sp.GetRequiredService<LocalFileStorageService>());
            }
            services.AddScoped<IChatRealtimeNotifier, NoOpChatRealtimeNotifier>();
            services.AddScoped<IReactionRealtimeNotifier, NoOpReactionRealtimeNotifier>();

            // Persistence (UnitOfWork & Repositories)
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddScoped<IPostRepository, PostRepository>();
            services.AddScoped<IExpenseRepository, ExpenseRepository>();
            services.AddScoped<IReactionRepository, ReactionRepository>();
            services.AddScoped<IRelationshipRepository, RelationshipRepository>();
            services.AddScoped<IUserQueryRepository, UserQueryRepository>();
            services.AddScoped<IFileRepository, FileRepository>();
            services.AddScoped<INotificationRepository, NotificationRepository>();
            services.AddScoped<IFunctionRepository, FunctionRepository>();
            services.AddScoped<IActionRepository, ActionRepository>();
            services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
            services.AddScoped<IUserSettingsRepository, UserSettingsRepository>();
            services.AddScoped<IChatRepository, ChatRepository>();

            return services;
        }
    }
}
