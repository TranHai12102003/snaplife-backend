using SL.Domain.Common.Constants;
using SL.Domain.Entities;
using SL.Domain.Enums;

namespace SL.Infrastructures.EntityFramework.SeedData
{
    /// <summary>
    /// Static seed data for dbo.Actions, dbo.Functions, and dbo.ActionInFunctions.
    /// Applied via EF Core HasData in SnapLifeContext.
    /// </summary>
    public static class PermissionSeedData
    {
        public static AppAction[] GetActions() =>
        [
            new AppAction { Id = (long)ActionType.View,         Name = "Xem",                  SortOrder = 1, IsActive = true },
            new AppAction { Id = (long)ActionType.Create,       Name = "Thêm mới",             SortOrder = 2, IsActive = true },
            new AppAction { Id = (long)ActionType.Edit,         Name = "Chỉnh sửa",            SortOrder = 3, IsActive = true },
            new AppAction { Id = (long)ActionType.Delete,       Name = "Xóa",                  SortOrder = 4, IsActive = true },
            new AppAction { Id = (long)ActionType.Activate,     Name = "Kích hoạt",            SortOrder = 5, IsActive = true },
            new AppAction { Id = (long)ActionType.AssignRevoke, Name = "Gán / Thu hồi quyền",  SortOrder = 6, IsActive = true },
            new AppAction { Id = (long)ActionType.Approve,      Name = "Duyệt / Xác nhận",     SortOrder = 7, IsActive = true },
            new AppAction { Id = (long)ActionType.ImportExport, Name = "Nhập / Xuất",          SortOrder = 8, IsActive = true },
            new AppAction { Id = (long)ActionType.Lock,         Name = "Khóa / Ghim",          SortOrder = 9, IsActive = true }
        ];

        public static AppFunction[] GetFunctions() =>
        [
            // System administration tree
            new AppFunction { Id = PermissionConstants.Functions.System,              Name = "Quản trị hệ thống",     Url = "/admin",           ParentId = null,                                SortOrder = 10, CssClass = "shield",       IsActive = true },
            new AppFunction { Id = PermissionConstants.Functions.Users,               Name = "Quản lý người dùng",    Url = "/admin/users",     ParentId = PermissionConstants.Functions.System, SortOrder = 11, CssClass = "users",        IsActive = true },
            new AppFunction { Id = PermissionConstants.Functions.Roles,               Name = "Quản lý vai trò",       Url = "/admin/roles",     ParentId = PermissionConstants.Functions.System, SortOrder = 12, CssClass = "key-round",    IsActive = true },
            new AppFunction { Id = PermissionConstants.Functions.FunctionsManagement, Name = "Quản lý chức năng",     Url = "/admin/functions", ParentId = PermissionConstants.Functions.System, SortOrder = 13, CssClass = "layout-grid",  IsActive = true },
            new AppFunction { Id = PermissionConstants.Functions.ActionsManagement,   Name = "Quản lý hành động",     Url = "/admin/actions",   ParentId = PermissionConstants.Functions.System, SortOrder = 14, CssClass = "sliders",      IsActive = true },

            // Application features tree
            new AppFunction { Id = PermissionConstants.Functions.App,                 Name = "Tính năng ứng dụng",    Url = "/app",             ParentId = null,                                SortOrder = 20, CssClass = "sparkles",     IsActive = true },
            new AppFunction { Id = PermissionConstants.Functions.Posts,               Name = "Khoảnh khắc & Bảng tin", Url = "/feed",           ParentId = PermissionConstants.Functions.App,    SortOrder = 21, CssClass = "camera",       IsActive = true },
            new AppFunction { Id = PermissionConstants.Functions.Expenses,            Name = "Chi tiêu thị giác",     Url = "/expenses",        ParentId = PermissionConstants.Functions.App,    SortOrder = 22, CssClass = "wallet",       IsActive = true },
            new AppFunction { Id = PermissionConstants.Functions.Friends,             Name = "Bạn bè & Hồ sơ",        Url = "/friends",         ParentId = PermissionConstants.Functions.App,    SortOrder = 23, CssClass = "user-check",   IsActive = true },
            new AppFunction { Id = PermissionConstants.Functions.Files,               Name = "Tệp & Hình ảnh",        Url = "/files",           ParentId = PermissionConstants.Functions.App,    SortOrder = 24, CssClass = "image",        IsActive = true },
            new AppFunction { Id = PermissionConstants.Functions.Squads,              Name = "Hội nhóm & Chia tiền",  Url = "/squads",          ParentId = PermissionConstants.Functions.App,    SortOrder = 25, CssClass = "receipt-text", IsActive = true },
            new AppFunction { Id = PermissionConstants.Functions.Chat,                Name = "Trò chuyện & Tin nhắn", Url = "/chat",            ParentId = PermissionConstants.Functions.App,    SortOrder = 26, CssClass = "message-circle", IsActive = true }
        ];

        public static ActionInFunction[] GetActionInFunctions()
        {
            var mappings = new (string FunctionId, ActionType[] Actions)[]
            {
                (PermissionConstants.Functions.System, [ActionType.View]),
                (PermissionConstants.Functions.Users, [ActionType.View, ActionType.Create, ActionType.Edit, ActionType.Delete, ActionType.Activate, ActionType.AssignRevoke, ActionType.Lock]),
                (PermissionConstants.Functions.Roles, [ActionType.View, ActionType.Create, ActionType.Edit, ActionType.Delete, ActionType.Activate, ActionType.AssignRevoke]),
                (PermissionConstants.Functions.FunctionsManagement, [ActionType.View, ActionType.Create, ActionType.Edit, ActionType.Delete, ActionType.Activate]),
                (PermissionConstants.Functions.ActionsManagement, [ActionType.View, ActionType.Create, ActionType.Edit, ActionType.Delete, ActionType.Activate]),

                (PermissionConstants.Functions.App, [ActionType.View]),
                (PermissionConstants.Functions.Posts, [ActionType.View, ActionType.Create, ActionType.Edit, ActionType.Delete, ActionType.Lock]),
                (PermissionConstants.Functions.Expenses, [ActionType.View, ActionType.Create, ActionType.Edit, ActionType.Delete, ActionType.ImportExport]),
                (PermissionConstants.Functions.Friends, [ActionType.View, ActionType.Create, ActionType.Edit, ActionType.Delete, ActionType.Lock]),
                (PermissionConstants.Functions.Files, [ActionType.View, ActionType.Create, ActionType.Delete]),
                (PermissionConstants.Functions.Squads, [ActionType.View, ActionType.Create, ActionType.Edit, ActionType.Delete, ActionType.Approve, ActionType.AssignRevoke]),
                (PermissionConstants.Functions.Chat, [ActionType.View, ActionType.Create, ActionType.Edit, ActionType.Delete])
            };

            var list = new List<ActionInFunction>();
            foreach (var (functionId, actions) in mappings)
            {
                foreach (var action in actions)
                {
                    list.Add(new ActionInFunction
                    {
                        FunctionId = functionId,
                        ActionId = (long)action
                    });
                }
            }

            return [.. list];
        }

        /// <summary>
        /// Default Role -> (FunctionCode -> PermissionMask) matrix seeded into AspNetRoleClaims.
        /// Ensures Administrator, Moderator, and Member have valid default permissions immediately.
        /// </summary>
        public static Dictionary<string, Dictionary<string, long>> GetDefaultRolePermissionMatrix()
        {
            static long Mask(params ActionType[] actions) =>
                actions.Aggregate(0L, (acc, act) => acc | (long)act);

            var memberAppPermissions = new Dictionary<string, long>
            {
                [PermissionConstants.Functions.App]      = Mask(ActionType.View),
                [PermissionConstants.Functions.Posts]    = Mask(ActionType.View, ActionType.Create, ActionType.Edit, ActionType.Delete, ActionType.Lock),
                [PermissionConstants.Functions.Expenses] = Mask(ActionType.View, ActionType.Create, ActionType.Edit, ActionType.Delete, ActionType.ImportExport),
                [PermissionConstants.Functions.Friends]  = Mask(ActionType.View, ActionType.Create, ActionType.Edit, ActionType.Delete, ActionType.Lock),
                [PermissionConstants.Functions.Files]    = Mask(ActionType.View, ActionType.Create, ActionType.Delete),
                [PermissionConstants.Functions.Squads]   = Mask(ActionType.View, ActionType.Create, ActionType.Edit, ActionType.Delete, ActionType.Approve, ActionType.AssignRevoke),
                [PermissionConstants.Functions.Chat]     = Mask(ActionType.View, ActionType.Create, ActionType.Edit, ActionType.Delete)
            };

            var moderatorPermissions = new Dictionary<string, long>(memberAppPermissions)
            {
                [PermissionConstants.Functions.System] = Mask(ActionType.View),
                [PermissionConstants.Functions.Users]  = Mask(ActionType.View, ActionType.Activate, ActionType.Lock)
            };

            var adminPermissions = new Dictionary<string, long>(memberAppPermissions)
            {
                [PermissionConstants.Functions.System]              = Mask(ActionType.View),
                [PermissionConstants.Functions.Users]               = Mask(ActionType.View, ActionType.Create, ActionType.Edit, ActionType.Delete, ActionType.Activate, ActionType.AssignRevoke, ActionType.Lock),
                [PermissionConstants.Functions.Roles]               = Mask(ActionType.View, ActionType.Create, ActionType.Edit, ActionType.Delete, ActionType.Activate, ActionType.AssignRevoke),
                [PermissionConstants.Functions.FunctionsManagement] = Mask(ActionType.View, ActionType.Create, ActionType.Edit, ActionType.Delete, ActionType.Activate),
                [PermissionConstants.Functions.ActionsManagement]   = Mask(ActionType.View, ActionType.Create, ActionType.Edit, ActionType.Delete, ActionType.Activate)
            };

            return new Dictionary<string, Dictionary<string, long>>(StringComparer.OrdinalIgnoreCase)
            {
                [PermissionConstants.Roles.Administrator] = adminPermissions,
                [PermissionConstants.Roles.Moderator]     = moderatorPermissions,
                [PermissionConstants.Roles.Member]        = memberAppPermissions
            };
        }
    }
}
