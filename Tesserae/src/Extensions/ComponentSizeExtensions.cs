namespace Tesserae
{
    /// <summary>
    /// <c>.Size(ComponentSize)</c> for the components that have preset sizes, each through the enum it already has.
    /// </summary>
    /// <remarks>Extension methods for the reason given on <see cref="ComponentToneExtensions"/>.</remarks>
    [Transpose.Name("tss.sizeX")]
    public static class ComponentSizeExtensions
    {
        /// <summary>Draws the avatar at the given size.</summary>
        public static Avatar Size(this Avatar avatar, ComponentSize size) => avatar.Size(ToAvatarSize(size));

        /// <summary>Draws the badge at the given size, the same steps an <see cref="Avatar"/> has.</summary>
        public static PixelAvatarBadge Size(this PixelAvatarBadge badge, ComponentSize size) => badge.Size(ToAvatarSize(size));

        /// <summary>Draws the spinner at the given size. Its largest is <see cref="ComponentSize.Large"/>.</summary>
        public static Spinner Size(this Spinner spinner, ComponentSize size)
        {
            switch (size)
            {
                case ComponentSize.XSmall: return spinner.XSmall();
                case ComponentSize.Small:  return spinner.Small();
                case ComponentSize.Medium: return spinner.Medium();
                default:                   return spinner.Large();
            }
        }

        /// <summary>
        /// Opens the panel at the given width. Its smallest is <see cref="ComponentSize.Small"/>; its fixed and full widths are
        /// only in <see cref="Panel.PanelSize"/>.
        /// </summary>
        public static Panel Size(this Panel panel, ComponentSize size)
        {
            switch (size)
            {
                case ComponentSize.XSmall:
                case ComponentSize.Small:  panel.Size = Panel.PanelSize.Small;      break;
                case ComponentSize.Medium: panel.Size = Panel.PanelSize.Medium;     break;
                case ComponentSize.Large:  panel.Size = Panel.PanelSize.Large;      break;
                default:                   panel.Size = Panel.PanelSize.ExtraLarge; break;
            }

            return panel;
        }

        private static AvatarSize ToAvatarSize(ComponentSize size)
        {
            switch (size)
            {
                case ComponentSize.XSmall: return AvatarSize.XSmall;
                case ComponentSize.Small:  return AvatarSize.Small;
                case ComponentSize.Medium: return AvatarSize.Medium;
                case ComponentSize.Large:  return AvatarSize.Large;
                default:                   return AvatarSize.XLarge;
            }
        }
    }
}
