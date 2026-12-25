using SL.Domain.Enums;

namespace SL.Domain.VModels.Reaction
{
    public class ReactionActionResponse
    {
        public bool IsSuccess { get; set; }
        public string? Message { get; set; }
        public bool IsReacted { get; set; }
        public ReactionType? CurrentReaction { get; set; }
        public string? CurrentReactionEmoji { get; set; }
        public int TotalReactions { get; set; }
        public List<ReactionType> TopReactions { get; set; } = new();
        public List<string> TopReactionEmojis { get; set; } = new();
    }
}

