using Tesserae;
using Tesserae.Tests;
using Tesserae.Signals;
using Transpose.Signals;
using static Transpose.Core.dom;
using static Tesserae.Tests.Samples.SamplesHelper;
using static Tesserae.UI;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Overlays, Order = 20, Icon = UIcons.WindowRestore, Description = "A modal window over the whole page")]
    public class ModalSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public ModalSample()
        {
            var container = Raw();
            var answer    = new State<string>("Open a dialog from here");

            Modal("Sample Modal")
               .Var(out var modal)
               .LightDismiss()
               .Width(60.vw())
               .Height(60.vh())
               .SetFooter(TextBlock("This is a footer note").SemiBold())
               .Content(Stack().Children(
                    TextBlock("Modals provide a focused environment for users to complete a task or view important information. They can be configured with various options like dark overlays, non-blocking behavior, and draggable headers."),
                    Label("Light Dismiss").Inline().AutoWidth().SetContent(Toggle().OnChange((s,            e) => modal.CanLightDismiss     = s.IsChecked).Checked(modal.CanLightDismiss)),
                    Label("Is draggable").Inline().AutoWidth().SetContent(Toggle().OnChange((s,             e) => modal.IsDraggable         = s.IsChecked).Checked(modal.IsDraggable)),
                    Label("Is dark overlay").Inline().AutoWidth().SetContent(Toggle().OnChange((s,          e) => modal.IsDark              = s.IsChecked).Checked(modal.IsDark)),
                    Label("Is non-blocking").Inline().AutoWidth().SetContent(Toggle().OnChange((s,          e) => modal.IsNonBlocking       = s.IsChecked).Checked(modal.IsNonBlocking)),
                    Label("Hide close button").Inline().AutoWidth().SetContent(Toggle().OnChange((s,        e) => modal.WillShowCloseButton = !s.IsChecked).Checked(!modal.WillShowCloseButton)),
                    Label("Open a dialog from here").Bind(() => answer.Value, (l, t) => l.Text = t).KeepAlive().SetContent(Button("Open").OnClick((s, e) => Dialog("Dialog over Modal").Content(TextBlock("Hello World!")).YesNo(() => answer.Value = "Yes", () => answer.Value = "No")))));

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(ModalSample), UIcons.WindowMaximize, "A modal dialog component")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Modals are large overlays used for tasks that require a separate context, such as creating or editing complex entities, or for displaying rich content that shouldn't clutter the main interface. They provide more space than Dialogs and can host a variety of components."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Use Modals for multi-step tasks or content-heavy interactions. Ensure that the Modal has a clear title and provide multiple ways to dismiss it (e.g., Close button, clicking outside, or the Escape key). Use 'LightDismiss' for non-critical information and blocking behavior only when user input is essential. Always maintain a clear typographic hierarchy within the Modal content."))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    Button("Open Modal").OnClick((s,                   e) => modal.Show()),
                    Button("Open Modal from top right").OnClick((s,    e) => modal.ShowAt(fromRight: 16.px(), fromTop: 16.px())),
                    Button("Open Modal with content to the border").OnClick((s, e) => Modal("No content padding").NoContentPadding().LightDismiss().Width(400.px()).Height(240.px()).Content(TextBlock("The content runs to the border").Padding(16.px()).Background(Theme.Secondary.Background).S()).Show()),
                    Button("Open Modal with minimum size").OnClick((s, e) => Modal().CenterContent().LightDismiss().Dark().Content(TextBlock("small content").Tiny()).MinHeight(50.vh()).MinWidth(50.vw()).Show()))).SetTitle("Usage"),
                    Card(VStack().WS().Children(
                    Button("Open Modal Below").OnClick((s, e) => container.Content(Modal("Embedded Modal").CenterContent().LightDismiss().Dark().Content(TextBlock("hosted small content").Tiny()).MinHeight(30.vh()).MinWidth(50.vw()).ShowEmbedded())),
                    container
                )).SetTitle("Embedded Modal")))
               .SeeAlso(typeof(DialogSample), typeof(PanelSample), typeof(TabbedModalSample), typeof(TutorialModalSample), typeof(ProgressModalSample), typeof(LayerSample));
        }

        public HTMLElement Render()
        {
            return _content.Render();
        }
    }
}