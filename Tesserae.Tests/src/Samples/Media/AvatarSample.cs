using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;
using static Transpose.Core.dom;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Media, Order = 10, Icon = UIcons.User, Description = "A user, as initials, an image or presence")]
    public class AvatarSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public AvatarSample()
        {
            _content = SectionStack().Secondary()
               .SampleTitle(typeof(AvatarSample), UIcons.User, "A component that represents a user")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Avatars are used to represent users, teams, or entities in the system. They can display images, initials, and presence indicators."),
                    TextBlock("The Persona component builds upon Avatar by adding textual information like name, role, and status, making it ideal for profile cards or contact lists."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Use avatars to provide visual recognition for users. Always provide initials as a fallback for when images fail to load or aren't available. Use the appropriate size for the context—smaller for lists or chat, larger for profiles. Presence indicators should be used when real-time availability information is relevant to the user's task."))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    SampleSubTitle("Avatar Sizes and Presence"),
                    TextBlock("Avatars support various sizes from XSmall to XLarge and optional presence states."),
                    HStack().Children(
                        Avatar(initials: "JD", image: "https://cataas.com/cat").Size(AvatarSize.XSmall),
                        Avatar(initials: "JD", image: "https://cataas.com/cat").Size(AvatarSize.Small).Presence(AvatarPresence.Online),
                        Avatar(initials: "JD", image: "https://cataas.com/cat").Size(AvatarSize.Medium).Presence(AvatarPresence.Away),
                        Avatar(initials: "JD", image: "https://cataas.com/cat").Size(AvatarSize.Large).Presence(AvatarPresence.Busy),
                        Avatar(initials: "JD", image: "https://cataas.com/cat").Size(AvatarSize.XLarge).Presence(AvatarPresence.Offline)),
                    SampleSubTitle("Initials Fallback"),
                    TextBlock("When no image is provided, initials are displayed with a generated background color. The background color is a deterministic hash-based gradient generated from the initials."),
                    HStack().Children(
                        Avatar(initials: "JD").Size(AvatarSize.Small).Presence(AvatarPresence.Online),
                        Avatar(initials: "AS").Size(AvatarSize.Medium).Presence(AvatarPresence.Away),
                        Avatar(initials: "KL").Size(AvatarSize.Large).Presence(AvatarPresence.Busy),
                        Avatar(initials: "MW").Size(AvatarSize.XLarge).Presence(AvatarPresence.Offline)),
                    SampleSubTitle("Compact"),
                    TextBlock("Compact() draws a 20px bubble with a presence dot in proportion, for an avatar inside a line of text, a list row or a chip. It wins over Size() while it is on. Avatar.InitialsFor(name) derives the initials from a name."),
                    HStack().Gap(16.px()).Wrap().Children(
                        HStack().AlignItemsCenter().Gap(6.px()).Children(
                            Avatar(initials: Avatar.InitialsFor("Jordan Diaz")).Compact().Presence(AvatarPresence.Online),
                            TextBlock("Jordan Diaz").Small()),
                        HStack().AlignItemsCenter().Gap(6.px()).Children(
                            Avatar(initials: Avatar.InitialsFor("alex.smith@example.com")).Compact().Presence(AvatarPresence.Busy),
                            TextBlock("alex.smith@example.com").Small()),
                        HStack().AlignItemsCenter().Gap(6.px()).Children(
                            Avatar(initials: "KL", image: "https://cataas.com/cat").Size(AvatarSize.XLarge).Compact(),
                            TextBlock("Kelly Lee (an XLarge avatar made compact)").Small())),
                    SampleSubTitle("Persona Component"),
                    TextBlock("Personas combine an avatar with descriptive text."),
                    VStack().Children(
                        Persona("Jordan Diaz", "Product Designer", "Available for collaboration", Avatar(initials: "JD").Presence(AvatarPresence.Online)),
                        Persona("Alex Smith", "Software Engineer", "Focusing...", Avatar(initials: "AS").Presence(AvatarPresence.Busy)),
                        Persona("Kelly Lee", "Project Manager", "Away", Avatar(initials: "KL").Presence(AvatarPresence.Away))
                    )
                )).SetTitle("Usage")))
               .SeeAlso(typeof(PixelAvatarSample), typeof(ChatSample), typeof(ListItemTextSample), typeof(BadgeSample));
        }

        public HTMLElement Render() => _content.Render();
    }
}
