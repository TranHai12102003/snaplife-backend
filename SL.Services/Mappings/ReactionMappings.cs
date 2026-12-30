using SL.Domain.Common.Helpers;
using SL.Domain.Entities;
using SL.Domain.VModels.Reaction;
using SL.Domain.VModels.User;

namespace SL.Services.Mappings
{
    public static class ReactionMappings
    {
        public static ReactionItemVModel EntityToItemVModel(Reaction r, AppUser? user)
        {
            return new ReactionItemVModel
            {
                Id = r.Id,
                Type = r.Type,
                Emoji = ReactionEmojiHelper.ResolveEmoji(r.Type, r.Emoji),
                CreatedDate = r.CreatedDate,
                User = user != null ? UserMappings.EntityToSummary(user) : new UserSummaryVModel()
            };
        }
    }
}
