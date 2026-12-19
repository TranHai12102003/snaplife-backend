namespace SL.Domain.Interfaces.Services
{
    public interface ICurrentUserService
    {
        string? UserId { get; }
        string? Email { get; }
        string? UserName { get; }
        bool IsAuthenticated { get; }
        IReadOnlyList<string> Roles { get; }
        string? Jti { get; }
        DateTime? TokenExpiresAtUtc { get; }
        bool IsInRole(string roleName);
    }
}
