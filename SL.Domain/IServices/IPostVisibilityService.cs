using SL.Domain.Entities;

namespace SL.Domain.IServices
{
    /// <summary>
    /// Single source of truth for evaluating whether a viewer can access a Post (fail-closed).
    /// </summary>
    public interface IPostVisibilityService
    {
        Task<bool> CanViewPostAsync(Post post, string? viewerUserId);
    }
}
