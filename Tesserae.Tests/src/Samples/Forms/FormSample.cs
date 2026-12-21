using static Transpose.Core.dom;
using static Tesserae.Tests.Samples.SamplesHelper;
using static Tesserae.UI;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Forms, Order = 25, Icon = UIcons.SignInAlt, Description = "Enter submits, password managers notice")]
    public class FormSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public FormSample()
        {
            var validator = Validator();
            var email     = TextBox().Email().AutoComplete("username").Required().Validation(tb => tb.Text.Contains("@") ? null : "Enter your email", validator);
            var password  = TextBox().Password(canReveal: true).AutoComplete("current-password").Required().Validation(tb => tb.Text.Length == 0 ? "Enter your password" : null, validator);
            var terms     = CheckBox("I accept the terms").Validation(cb => cb.IsChecked ? null : "Accept the terms to continue", validator);
            var form      = Form();

            form.OnSubmit((_, __) =>
                 {
                     if (validator.Revalidate()) Toast().Success("Signed in");
                 })
                .Children(
                     VStack().WS().Gap(8.px()).Children(
                         Label("Email").SetContent(email),
                         Label("Password").SetContent(password),
                         terms,
                         Button("Sign in").Primary().OnClick(() => form.Submit())));

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(FormSample), UIcons.SignInAlt, "A real form element around inputs")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("A Form makes Enter submit, and tells the browser and password managers that a sign-in happened. Most screens need no Form: labels and a Validator are enough."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Say what each field holds with AutoComplete. Validate on submit rather than disabling the button."))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    SampleSubTitle("Sign in"),
                    VStack().WS().MaxWidth(360.px()).Children(form))).SetTitle("Usage")))
               .SeeAlso(typeof(ValidatorSample), typeof(TextBoxSample), typeof(PropertyGridSample), typeof(SaveButtonSample));
        }

        public HTMLElement Render() => _content.Render();
    }
}
