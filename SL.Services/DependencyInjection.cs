using Microsoft.Extensions.DependencyInjection;
using SL.Domain.IServices;
using SL.Domain.IServices.ISysServices;
using SL.Domain.IServices.Permission;
using SL.Services.Services;
using SL.Services.Services.Permission;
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
            services.AddScoped<IPostVisibilityService, PostVisibilityService>();
            services.AddScoped<IPostService, PostService>();
            services.AddScoped<IReactionService, ReactionService>();
            services.AddScoped<IExpenseService, ExpenseService>();
            services.AddScoped<IChatService, ChatService>();

            // Binary Permission Services (Phase BP-2)
            services.AddScoped<IFunctionService, FunctionService>();
            services.AddScoped<IActionService, ActionService>();
            services.AddScoped<IRoleService, RoleService>();
            services.AddScoped<IRolePermissionService, RolePermissionService>();
            services.AddScoped<IUserPermissionService, UserPermissionService>();

            return services;
        }
    }
}
