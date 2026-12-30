using SL.Domain.Enums;

namespace SL.Domain.Common.Helpers
{
    public static class ReactionEmojiHelper
    {
        // Pure ASCII Unicode escape sequences prevent file-encoding corruption across Windows/Git tools
        public const string EmojiHeart = "\u2764\uFE0F";       // Red Heart
        public const string EmojiDrooling = "\U0001F924";      // Drooling Face
        public const string EmojiJoy = "\U0001F602";           // Face with Tears of Joy
        public const string EmojiFire = "\U0001F525";          // Fire
        public const string EmojiSurprised = "\U0001F62E";     // Face with Open Mouth
        public const string EmojiCry = "\U0001F622";           // Crying Face

        private const string VariationSelector16 = "\uFE0F";
        private const string BareHeart = "\u2764";

        public static string ToDefaultEmoji(ReactionType type) => type switch
        {
            ReactionType.Like => EmojiHeart,
            ReactionType.Love => EmojiDrooling,
            ReactionType.Haha => EmojiJoy,
            ReactionType.Wow => EmojiFire,
            ReactionType.Sad => EmojiSurprised,
            ReactionType.Angry => EmojiCry,
            _ => EmojiHeart
        };

        public static string CanonicalizeDisplay(string emoji)
        {
            var trimmed = emoji.Trim();
            // Ensure bare U+2764 renders as red emoji heart rather than monochrome text glyph
            return trimmed == BareHeart ? EmojiHeart : trimmed;
        }

        /// <summary>
        /// Comparison/grouping key that strips optional Variation Selector-16 (U+FE0F)
        /// so variants like "\u2764" and "\u2764\uFE0F" always match and aggregate together.
        /// </summary>
        public static string CanonicalKey(string emoji)
        {
            return CanonicalizeDisplay(emoji).Replace(VariationSelector16, string.Empty, StringComparison.Ordinal);
        }

        public static bool AreSameEmoji(string? left, string? right)
        {
            if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right))
            {
                return false;
            }
            return string.Equals(CanonicalKey(left), CanonicalKey(right), StringComparison.Ordinal);
        }

        public static string ResolveEmoji(ReactionType type, string? emoji)
        {
            return string.IsNullOrWhiteSpace(emoji)
                ? ToDefaultEmoji(type)
                : CanonicalizeDisplay(emoji);
        }

        public static ReactionType InferReactionType(string emoji, ReactionType fallback = ReactionType.Like)
        {
            var key = CanonicalKey(emoji);
            if (key == CanonicalKey(EmojiHeart)) return ReactionType.Like;
            if (key == CanonicalKey(EmojiDrooling)) return ReactionType.Love;
            if (key == CanonicalKey(EmojiJoy)) return ReactionType.Haha;
            if (key == CanonicalKey(EmojiFire)) return ReactionType.Wow;
            if (key == CanonicalKey(EmojiSurprised)) return ReactionType.Sad;
            if (key == CanonicalKey(EmojiCry)) return ReactionType.Angry;
            return Enum.IsDefined(typeof(ReactionType), fallback) ? fallback : ReactionType.Like;
        }

        public static bool TryNormalizeEmoji(string? raw, out string normalized)
        {
            normalized = string.Empty;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            var trimmed = CanonicalizeDisplay(raw);
            // Allows multi-codepoint ZWJ / skin-tone / keycap emojis while rejecting text payloads
            if (trimmed.Length == 0 || trimmed.Length > 16)
            {
                return false;
            }

            // Keycap emoji sequence: [0-9#*] + optional U+FE0F + U+20E3 (e.g. 1️⃣, #️⃣)
            const char combiningEnclosingKeycap = '\u20E3';
            var isKeycapSequence = trimmed.Contains(combiningEnclosingKeycap)
                && trimmed.Length <= 3
                && (trimmed[0] is (>= '0' and <= '9') or '#' or '*');

            if (isKeycapSequence)
            {
                if (trimmed.Length == 2 && trimmed[1] == combiningEnclosingKeycap)
                {
                    normalized = trimmed;
                    return true;
                }
                if (trimmed.Length == 3 && trimmed[1] == '\uFE0F' && trimmed[2] == combiningEnclosingKeycap)
                {
                    normalized = trimmed;
                    return true;
                }
                return false;
            }

            bool hasEmojiCodePoint = false;
            foreach (var rune in trimmed.EnumerateRunes())
            {
                if (System.Text.Rune.IsControl(rune) || System.Text.Rune.IsWhiteSpace(rune) || System.Text.Rune.IsLetterOrDigit(rune))
                {
                    return false;
                }

                // Reject plain ASCII punctuation like "!!!", "...", "---"
                if (rune.Value < 0x80)
                {
                    return false;
                }

                // Non-ASCII emoji/symbol ranges (Dingbats/Misc Symbols/SMP Emoji/Regional Indicators/©/®)
                if (rune.Value >= 0x2000 || rune.Value == 0x00A9 || rune.Value == 0x00AE)
                {
                    hasEmojiCodePoint = true;
                }
            }

            if (!hasEmojiCodePoint)
            {
                return false;
            }

            normalized = trimmed;
            return true;
        }
    }
}
