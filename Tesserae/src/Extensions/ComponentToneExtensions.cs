namespace Tesserae
{
    /// <summary>
    /// <c>.Tone(ComponentTone)</c> for the components that are drawn in a tone, each through the enum or the methods it already has.
    /// </summary>
    /// <remarks>
    /// These are extension methods rather than overloads on the components so that existing calls keep binding to the method they
    /// always did: <c>badge.Tone(default)</c> or <c>rows.ForEach(row.Tone)</c> would be ambiguous between two instance overloads.
    /// </remarks>
    [Transpose.Name("tss.toneX")]
    public static class ComponentToneExtensions
    {
        /// <summary>Draws the badge, tag or chip in the given tone.</summary>
        public static T Tone<T>(this T token, ComponentTone tone) where T : TokenBase<T> => token.Tone(ToBadgeTone(tone));

        /// <summary>Draws the event's icon in the given tone.</summary>
        public static ConversationEvent Tone(this ConversationEvent conversationEvent, ComponentTone tone) => conversationEvent.Tone(ToBadgeTone(tone));

        /// <summary>Washes the row in the given tone. <see cref="ComponentTone.Neutral"/> removes the wash.</summary>
        public static StatefulItemRow Tone(this StatefulItemRow row, ComponentTone tone)
        {
            switch (tone)
            {
                case ComponentTone.Primary:
                case ComponentTone.Info:    return row.Tone(RowTone.Primary);
                case ComponentTone.Success: return row.Tone(RowTone.Success);
                case ComponentTone.Warning: return row.Tone(RowTone.Warning);
                case ComponentTone.Danger:  return row.Tone(RowTone.Danger);
                default:                    return row.Tone(RowTone.None);
            }
        }

        /// <summary>Draws the message in the given tone.</summary>
        public static Message Tone(this Message message, ComponentTone tone)
        {
            switch (tone)
            {
                case ComponentTone.Primary:
                case ComponentTone.Info:    return message.Variant(MessageVariant.Info);
                case ComponentTone.Success: return message.Variant(MessageVariant.Success);
                case ComponentTone.Warning: return message.Variant(MessageVariant.Warning);
                case ComponentTone.Danger:  return message.Variant(MessageVariant.Error);
                default:                    return message.Variant(MessageVariant.Default);
            }
        }

        /// <summary>Draws the banner in the given tone, with that tone's icon unless it was given one.</summary>
        public static Banner Tone(this Banner banner, ComponentTone tone)
        {
            switch (tone)
            {
                case ComponentTone.Primary:
                case ComponentTone.Info:    return banner.Style(BannerStyle.Primary);
                case ComponentTone.Success: return banner.Style(BannerStyle.Success);
                case ComponentTone.Warning: return banner.Style(BannerStyle.Warning);
                case ComponentTone.Danger:  return banner.Style(BannerStyle.Danger);
                default:                    return banner.Style(BannerStyle.Secondary);
            }
        }

        /// <summary>Draws the button in the given tone. <see cref="ComponentTone.Neutral"/> is the plain button.</summary>
        public static Button Tone(this Button button, ComponentTone tone)
        {
            switch (tone)
            {
                case ComponentTone.Primary:
                case ComponentTone.Info:    return button.Primary();
                case ComponentTone.Success: return button.Success();
                case ComponentTone.Warning: return button.Warning();
                case ComponentTone.Danger:  return button.Danger();
                default:
                    button.IsPrimary = false;
                    return button;
            }
        }

        /// <summary>Draws the spinner in the given tone. Its plain colour is the primary one.</summary>
        public static Spinner Tone(this Spinner spinner, ComponentTone tone)
        {
            switch (tone)
            {
                case ComponentTone.Success: return spinner.Success();
                case ComponentTone.Warning: return spinner.Warning();
                case ComponentTone.Danger:  return spinner.Danger();
                default:                    return spinner.Primary();
            }
        }

        /// <summary>Draws the card's status dot in the given tone. It has no accent colour, so that tone is drawn neutral.</summary>
        public static SidebarStatusCard Tone(this SidebarStatusCard card, ComponentTone tone)
        {
            switch (tone)
            {
                case ComponentTone.Success: return card.Success();
                case ComponentTone.Warning: return card.Warning();
                case ComponentTone.Danger:  return card.Danger();
                default:                    return card.Neutral();
            }
        }

        /// <summary>Puts a small badge after the application's name, in the given tone. Null or empty text removes it.</summary>
        public static SidebarBrand SetBadge(this SidebarBrand brand, string text, ComponentTone tone) => brand.SetBadge(text, ToBadgeTone(tone));

        /// <summary>Sets the tone of the notification's dot. It has no neutral dot, so that tone is drawn as information.</summary>
        public static NotificationCenter.NotificationItem SetTone(this NotificationCenter.NotificationItem item, ComponentTone tone)
        {
            switch (tone)
            {
                case ComponentTone.Success: item.Tone = NotificationCenter.NotificationTone.Success; break;
                case ComponentTone.Warning: item.Tone = NotificationCenter.NotificationTone.Warning; break;
                case ComponentTone.Danger:  item.Tone = NotificationCenter.NotificationTone.Danger;  break;
                default:                    item.Tone = NotificationCenter.NotificationTone.Info;    break;
            }

            return item;
        }

        private static BadgeTone ToBadgeTone(ComponentTone tone)
        {
            switch (tone)
            {
                case ComponentTone.Primary: return BadgeTone.Primary;
                case ComponentTone.Info:    return BadgeTone.Info;
                case ComponentTone.Success: return BadgeTone.Success;
                case ComponentTone.Warning: return BadgeTone.Warning;
                case ComponentTone.Danger:  return BadgeTone.Danger;
                default:                    return BadgeTone.Neutral;
            }
        }
    }
}
