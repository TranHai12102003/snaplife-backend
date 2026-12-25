using SL.Domain.Enums;

namespace SL.Domain.VModels.Reaction
{
    public class ReactionRequest
    {
        public ReactionType Type { get; set; } = ReactionType.Love;
        public string? Emoji { get; set; }
    }
}

