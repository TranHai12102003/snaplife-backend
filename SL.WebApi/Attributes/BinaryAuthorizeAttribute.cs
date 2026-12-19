using Microsoft.AspNetCore.Mvc;
using SL.Domain.Enums;
using SL.Domain.Security;
using SL.WebApi.Filters;

namespace SL.WebApi.Attributes
{
    /// <summary>
    /// Declarative binary permission attribute inheriting TypeFilterAttribute.
    /// Delegates 9-step fail-closed bitwise evaluation to BinaryAuthorizationFilter.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
    public sealed class BinaryAuthorizeAttribute : TypeFilterAttribute
    {
        private string? _roleName;

        public string FunctionCode { get; }
        public long ActionValue { get; }
        public ActionType Action => (ActionType)ActionValue;

        public string? RoleName
        {
            get => _roleName;
            set
            {
                _roleName = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
                SyncFilterArguments();
            }
        }

        public BinaryAuthorizeAttribute(string functionCode, ActionType action)
            : this(functionCode, (long)action)
        {
        }

        public BinaryAuthorizeAttribute(string functionCode, long actionValue)
            : base(typeof(BinaryAuthorizationFilter))
        {
            var requirement = new BinaryPermissionRequirement(functionCode, actionValue);
            FunctionCode = requirement.FunctionCode;
            ActionValue = requirement.ActionValue;
            Arguments = [requirement];
        }

        private void SyncFilterArguments()
        {
            Arguments = [new BinaryPermissionRequirement(FunctionCode, ActionValue, _roleName)];
        }
    }
}
