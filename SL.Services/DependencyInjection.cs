using Microsoft.Extensions.DependencyInjection;
using SL.Domain.IServices;
using SL.Domain.IServices.ISysServices;
using SL.Services.Services;
using SL.Services.Services.SysServices;

namespace SL.Services
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddApplicationServices(this IServiceCollection services)
        {
            services.AddScoped<IAuthService, AuthService>();
            services.AddScoped<IFileService, FileService>();
            services.AddScoped<IUserService, UserService>();
            services.AddScoped<IRelationshipService, RelationshipService>();
            services.AddScoped<IPostService, PostService>();
            services.AddScoped<IReactionService, ReactionService>();
            services.AddScoped<IExpenseService, ExpenseService>();

            return services;
        }
    }
}
