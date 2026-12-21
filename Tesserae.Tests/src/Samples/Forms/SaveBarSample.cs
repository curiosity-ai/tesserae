using System.Threading.Tasks;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Forms, Order = 45, Icon = UIcons.FloppyDisks, Description = "Unsaved changes at the foot of a settings page")]
    public class SaveBarSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public SaveBarSample()
        {
            var savedName   = "Northwind";
            var savedPublic = false;

            var name     = TextBox(savedName).WS();
            var isPublic = Toggle("Visible to everyone");

            SaveBar bar = null;

            void Count() => bar.Changes((name.Text != savedName ? 1 : 0) + (isPublic.IsChecked != savedPublic ? 1 : 0));

            bar = SaveBar("Workspace", async () =>
            {
                await Task.Delay(800);

                if (string.IsNullOrWhiteSpace(name.Text))
                {
                    Toast().Error("Name is empty");
                    return false;
                }

                savedName   = name.Text;
                savedPublic = isPublic.IsChecked;
                return true;
            },
            () =>
            {
                name.Text          = savedName;
                isPublic.IsChecked = savedPublic;
            });

            name.OnInput((_, __) => Count());
            isPublic.OnChange((_, __) => Count());

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(SaveBarSample), UIcons.FloppyDisks, "Unsaved changes at the foot of a settings page")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("A SaveBar is the one place a page of settings is saved from. It says how many changes are waiting and stays at the bottom edge while the page scrolls. Its place is kept while there is nothing to save, so nothing moves when it appears.").WS().BreakSpaces())).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Use it where several settings are saved together, and compare with what was saved rather than counting edits, so undoing one by hand counts too. Leaving the page with changes asks first, once UnsavedChangesGuard is wired into the Router.").WS().BreakSpaces())).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Gap(16.px()).Children(
                        Label("Name").SetContent(name),
                        isPublic,
                        bar)).SetTitle("Usage")))
               .SeeAlso(typeof(SettingRowSample), typeof(SaveButtonSample), typeof(UnsavedChangesGuardSample));
        }

        public HTMLElement Render() => _content.Render();
    }
}
