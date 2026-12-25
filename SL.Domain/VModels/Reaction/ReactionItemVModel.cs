using SL.Domain.VModels.User;
using SL.Domain.Enums;

namespace SL.Domain.VModels.Reaction
{
    public class ReactionItemVModel
    {
        public long Id { get; set; }
        public ReactionType Type { get; set; }
        public string Emoji { get; set; } = string.Empty;
        public DateTime? CreatedDate { get; set; }
        public UserSummaryVModel User { get; set; } = null!;
    }
}

