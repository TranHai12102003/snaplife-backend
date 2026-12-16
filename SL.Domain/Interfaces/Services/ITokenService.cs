namespace SL.Domain.Interfaces.Services
{
    public interface ITokenService
    {
        string GenerateAccessToken(string userId, string? email, string? userName, IList<string>? roles = null);
    }
}
