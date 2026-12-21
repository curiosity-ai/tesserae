using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// Predefined size presets used by the <see cref="Avatar"/> component.
    /// </summary>
    public enum AvatarSize
    {
        XSmall,
        Small,
        Medium,
        Large,
        XLarge
    }

    public enum AvatarPresence
    {
        None,
        Online,
        Away,
        Busy,
        Offline
    }

    [Transpose.Name("tss.Avatar")]
    public sealed class Avatar : ComponentBase<Avatar, HTMLElement>
    {
        private const string EmptyImage = "data:image/gif;base64,R0lGODlhAQABAAAAACH5BAEKAAEALAAAAAABAAEAAAICTAEAOw==";
        private readonly HTMLImageElement _image;
        private readonly HTMLSpanElement  _initials;
        private readonly HTMLSpanElement  _presence;
        private          AvatarSize       _size;
        private          AvatarPresence   _presenceState;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public Avatar(string image = null, string initials = null)
        {
            _image    = new HTMLImageElement();
            _image.className = "tss-avatar-image";
            _image.alt       = string.Empty; // Decorative beside a name, which is where an avatar usually sits; see Alt

            _image.onerror += (e) =>
            {
                _image.src = EmptyImage;
                UpdateImageState();
            };

            _initials = Span(Att("tss-avatar-initials", text: initials ?? string.Empty));
            _presence = Span(Att("tss-avatar-presence", role: "img"));

            InnerElement = Div(Att("tss-avatar"), _image, _initials, _presence);

            SetImage(image);
            SetInitials(initials);
            Size(AvatarSize.Small);
            Presence(AvatarPresence.None);
        }

        /// <summary>
        /// Gets or sets the image url.
        /// </summary>
        public string ImageUrl
        {
            get => _image.src;
            set => SetImage(value);
        }

        /// <summary>
        /// Gets or sets the initials.
        /// </summary>
        public string Initials
        {
            get => _initials.innerText;
            set => SetInitials(value);
        }

        /// <summary>
        /// Gets or sets the size value.
        /// </summary>
        public AvatarSize SizeValue
        {
            get => _size;
            set => Size(value);
        }

        /// <summary>
        /// Gets or sets the presence state.
        /// </summary>
        public AvatarPresence PresenceState
        {
            get => _presenceState;
            set => Presence(value);
        }

        /// <summary>
        /// Sets the image of the component.
        /// </summary>
        public Avatar SetImage(string url)
        {
            _image.src = url ?? string.Empty;
            UpdateImageState();
            return this;
        }

        /// <summary>
        /// Names the person the picture shows, for an avatar that stands alone (a stack of participants, an account
        /// button). Leave it out next to the name itself, which would then be read twice.
        /// </summary>
        public Avatar Alt(string name)
        {
            _image.alt = name ?? string.Empty;

            if (string.IsNullOrEmpty(name))
            {
                _initials.removeAttribute("role");
                _initials.removeAttribute("aria-label");
            }
            else
            {
                _initials.setAttribute("role",       "img");
                _initials.setAttribute("aria-label", name);
            }

            return this;
        }

        /// <summary>
        /// Sets the initials of the component.
        /// </summary>
        public Avatar SetInitials(string initials)
        {
            _initials.innerText = initials ?? string.Empty;
            InnerElement.style.background = ""; // clear so we recalculate gradient
            UpdateImageState();
            return this;
        }

        /// <summary>
        /// Gets or sets the size of the component.
        /// </summary>
        public Avatar Size(AvatarSize size)
        {
            _size = size;
            InnerElement.classList.remove("tss-avatar-xs", "tss-avatar-sm", "tss-avatar-md", "tss-avatar-lg", "tss-avatar-xl");

            switch (size)
            {
                case AvatarSize.XSmall:
                    InnerElement.classList.add("tss-avatar-xs");
                    break;
                case AvatarSize.Small:
                    InnerElement.classList.add("tss-avatar-sm");
                    break;
                case AvatarSize.Medium:
                    InnerElement.classList.add("tss-avatar-md");
                    break;
                case AvatarSize.Large:
                    InnerElement.classList.add("tss-avatar-lg");
                    break;
                case AvatarSize.XLarge:
                    InnerElement.classList.add("tss-avatar-xl");
                    break;
            }

            return this;
        }

        /// <summary>
        /// Gets a value indicating whether the avatar is drawn as a compact bubble (see <see cref="Compact(bool)"/>).
        /// </summary>
        public bool IsCompact => InnerElement.classList.contains("tss-avatar-compact");

        /// <summary>
        /// Draws the avatar as a compact bubble - 20px, initials to match, a presence dot in proportion - for an
        /// avatar that sits inside a line of text, a list row or a chip rather than next to it. While it is on it
        /// takes precedence over <see cref="Size(AvatarSize)"/>; turning it off brings that size back.
        /// </summary>
        public Avatar Compact(bool value = true)
        {
            InnerElement.UpdateClassIf(value, "tss-avatar-compact");
            return this;
        }

        /// <summary>
        /// The initials an avatar shows for <paramref name="name"/>: the first letter of its first and last words,
        /// upper-cased ("Ada Lovelace" is "AL", "grace" is "G"). An e-mail address is read up to its "@".
        /// Empty for a null or blank name.
        /// </summary>
        public static string InitialsFor(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return string.Empty;

            var at = name.IndexOf('@');

            if (at > 0) name = name.Substring(0, at);

            var words = name.Split(new[] { ' ', '.', '_', '-' }, System.StringSplitOptions.RemoveEmptyEntries);

            if (words.Length == 0) return string.Empty;

            var first = words[0].Substring(0, 1);

            return (words.Length == 1 ? first : first + words[words.Length - 1].Substring(0, 1)).ToUpperInvariant();
        }

        /// <summary>
        /// Shows a coloured dot on the avatar, with the state as its accessible name. <see cref="AvatarPresence.None"/>, the
        /// default, hides it.
        /// </summary>
        public Avatar Presence(AvatarPresence presence)
        {
            _presenceState = presence;

            _presence.classList.remove(
                "tss-presence-online",
                "tss-presence-away",
                "tss-presence-busy",
                "tss-presence-offline");

            if (presence == AvatarPresence.None)
            {
                _presence.style.display = "none";
                _presence.removeAttribute("aria-label");
            }
            else
            {
                _presence.style.display = "block";
                _presence.setAttribute("aria-label", PresenceName(presence)); // The dot says it in colour alone

                switch (presence)
                {
                    case AvatarPresence.Online:
                        _presence.classList.add("tss-presence-online");
                        break;
                    case AvatarPresence.Away:
                        _presence.classList.add("tss-presence-away");
                        break;
                    case AvatarPresence.Busy:
                        _presence.classList.add("tss-presence-busy");
                        break;
                    case AvatarPresence.Offline:
                        _presence.classList.add("tss-presence-offline");
                        break;
                }
            }

            return this;
        }

        /// <summary>
        /// Gets or sets the CSS background of the component.
        /// </summary>
        public Avatar Background(string color)
        {
            InnerElement.style.backgroundColor = color;
            return this;
        }

        /// <summary>
        /// Gets or sets the CSS color (foreground) of the component.
        /// </summary>
        public Avatar Foreground(string color)
        {
            _initials.style.color = color;
            return this;
        }

        /// <summary>
        /// Builds the two-stop gradient an avatar is filled with, from a hue in degrees. Shared so
        /// that anything else standing in for an avatar - a <see cref="PixelAvatarBadge"/>, say -
        /// looks like it came out of the same set.
        /// </summary>
        public static string GradientForHue(int hue)
        {
            var h1 = ((hue % 360) + 360) % 360;
            var h2 = (h1 + 40) % 360;

            return $"linear-gradient(135deg, hsl({h1}, 60%, 50%), hsl({h2}, 80%, 40%))";
        }

        /// <summary>
        /// Builds the gradient for a color, using its hue. See <see cref="GradientForHue"/>.
        /// </summary>
        public static string GradientForColor(Color color)
        {
            if (color == null) return "";
            return GradientForHue((int)System.Math.Round(color.GetHue()));
        }

        private static int HueForInitials(string initials)
        {
            int hash = 0;
            for (int i = 0; i < initials.Length; i++)
            {
                hash = initials[i] + ((hash << 5) - hash);
            }

            return System.Math.Abs(hash) % 360;
        }

        private static string PresenceName(AvatarPresence presence)
        {
            switch (presence)
            {
                case AvatarPresence.Online: return "Online".t();
                case AvatarPresence.Away:   return "Away".t();
                case AvatarPresence.Busy:   return "Busy".t();
                default:                    return "Offline".t();
            }
        }

        private void UpdateImageState()
        {
            var hasImage = !string.IsNullOrWhiteSpace(_image.src) && _image.src != EmptyImage;
            InnerElement.UpdateClassIf(hasImage, "tss-avatar-has-image");
            _image.style.display    = hasImage ? "block" : "none";
            _initials.style.display = hasImage ? "none" : "flex";

            // An avatar with only initials is filled from a hue derived from them. The fill itself is drawn by
            // .tss-avatar-generated in tss.avatar.css (the GradientForHue gradient) from --tss-avatar-hue, rather
            // than written inline, so a stylesheet or a custom theme can restyle it. A background the app set
            // itself (Background(...) or an inline style) is left alone.
            var generated = !hasImage
                         && !string.IsNullOrWhiteSpace(Initials)
                         && string.IsNullOrEmpty(InnerElement.style.background)
                         && string.IsNullOrEmpty(InnerElement.style.backgroundColor);

            if (generated) InnerElement.style.setProperty("--tss-avatar-hue", HueForInitials(Initials).ToString());
            InnerElement.UpdateClassIf(generated, "tss-avatar-generated");
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render()
        {
            return InnerElement;
        }
    }

    [Transpose.Name("tss.Persona")]
    public sealed class Persona : ComponentBase<Persona, HTMLElement>
    {
        private          Avatar          _avatar;
        private readonly HTMLSpanElement _name;
        private readonly HTMLSpanElement _secondary;
        private readonly HTMLSpanElement _tertiary;
        private readonly HTMLElement     _textContainer;
        private readonly HTMLElement     _avatarContainer;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public Persona(string name = null, string secondaryText = null, string tertiaryText = null, Avatar avatar = null)
        {
            _avatar = avatar ?? new Avatar(initials: string.Empty).Size(AvatarSize.Medium);
            _name = Span(Att("tss-persona-name", text: name ?? string.Empty));
            _secondary = Span(Att("tss-persona-secondary", text: secondaryText ?? string.Empty));
            _tertiary = Span(Att("tss-persona-tertiary", text: tertiaryText ?? string.Empty));

            _textContainer = Div(Att("tss-persona-text"), _name, _secondary, _tertiary);
            _avatarContainer = Div(Att("tss-persona-avatar"), _avatar.Render());
            InnerElement = Div(Att("tss-persona"), _avatarContainer, _textContainer);

            UpdateOptionalText();
        }

        /// <summary>
        /// Sets the avatar of the component.
        /// </summary>
        public Persona SetAvatar(Avatar avatar)
        {
            if (avatar == null)
            {
                return this;
            }

            _avatar = avatar;
            ClearChildren(_avatarContainer);
            _avatarContainer.appendChild(_avatar.Render());
            return this;
        }

        /// <summary>
        /// Sets the name of the component.
        /// </summary>
        public Persona SetName(string name)
        {
            _name.innerText = name ?? string.Empty;
            return this;
        }

        /// <summary>
        /// Sets the secondary text of the component.
        /// </summary>
        public Persona SetSecondaryText(string text)
        {
            _secondary.innerText = text ?? string.Empty;
            UpdateOptionalText();
            return this;
        }

        /// <summary>
        /// Sets the tertiary text of the component.
        /// </summary>
        public Persona SetTertiaryText(string text)
        {
            _tertiary.innerText = text ?? string.Empty;
            UpdateOptionalText();
            return this;
        }

        /// <summary>
        /// Renders the component in a compact form.
        /// </summary>
        public Persona Compact(bool value = true)
        {
            InnerElement.UpdateClassIf(value, "tss-persona-compact");
            return this;
        }

        private void UpdateOptionalText()
        {
            _secondary.style.display = string.IsNullOrEmpty(_secondary.innerText) ? "none" : "block";
            _tertiary.style.display = string.IsNullOrEmpty(_tertiary.innerText) ? "none" : "block";
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render()
        {
            return InnerElement;
        }
    }
}
