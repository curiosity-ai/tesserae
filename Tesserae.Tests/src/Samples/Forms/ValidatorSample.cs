using Tesserae.Tests;
using static Transpose.Core.dom;
using static Tesserae.Tests.Samples.SamplesHelper;
using static Tesserae.UI;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Forms, Order = 30, Icon = UIcons.Check, Description = "Validation rules across a whole form")]
    public class ValidatorSample : IComponent, ISample
    {
        private readonly IComponent content;
        public ValidatorSample()
        {
            var looksValidSoFar = TextBlock("?");
            var validator       = Validator().OnValidation(validity => looksValidSoFar.Text = validity == ValidationState.Invalid ? "Something is not ok ❌" : "Everything is fine so far ✔");

            // Note: The "Required()" calls on these components only marks them visually as being required - if they must have values then that must be accounted for in their Validation(..) logic
            var textBoxThatMustBeNonEmpty        = TextBox("").Required();
            var textBoxThatMustBePositiveInteger = TextBox("").Required();
            textBoxThatMustBeNonEmpty.Validation(tb => tb.Text.Length == 0 ? "must enter a value" : textBoxThatMustBeNonEmpty.Text == textBoxThatMustBePositiveInteger.Text ? "duplicated values" : null, validator);
            textBoxThatMustBePositiveInteger.Validation(tb => Validation.NonZeroPositiveInteger(tb) ?? (textBoxThatMustBeNonEmpty.Text == textBoxThatMustBePositiveInteger.Text ? "duplicated values" : null), validator);


            var dropdown = Dropdown().Items(DropdownItem(""), DropdownItem("Item 1"), DropdownItem("Item 2")).Required().Validation(dd => string.IsNullOrWhiteSpace(dd.SelectedText) ? "must select an item" : null, validator);

            content = SectionStack().Secondary()
               .SampleTitle(typeof(ValidatorSample), UIcons.Check, "A utility to validate inputs")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Validator is a utility component that aggregates the validation state of multiple UI components. It provides a centralized way to monitor whether a form or a set of inputs is valid, making it easy to provide real-time feedback to users and prevent the submission of incorrect data."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Register all related input components with a single Validator. Use clear and descriptive validation messages that help users correct errors. Avoid showing validation errors immediately on form load; instead, allow users to interact with the fields first. Use the Validator's state to enable or disable primary actions like 'Submit' or 'Save' to ensure only valid data is processed."))).SetTitle("Best Practices")))
               .FlatSection(
                    Stack().Children(
                        Card(VStack().WS().Children(
                        TextBlock("Basic TextBox").Medium(),
                        Stack().WS().MaxWidth(480.px()).Padding(8.px()).Children(
                            Label("Non-empty").SetContent(textBoxThatMustBeNonEmpty),
                            Label("Integer > 0 (must not match the value above)").SetContent(textBoxThatMustBePositiveInteger),
                            Label("Pre-filled Integer > 0 (initially valid)").SetContent(TextBox("123").Required().Validation(Validation.NonZeroPositiveInteger, validator)),
                            Label("Pre-filled Integer > 0 (initially invalid)").SetContent(TextBox("xyz").Required().Validation(Validation.NonZeroPositiveInteger, validator)),
                            Label("Not empty with forced instant validation").SetContent(TextBox("").Required().Validation(tb => string.IsNullOrWhiteSpace(tb.Text) ? "Can't be empty" : null, validator, forceInitialValidation: true)),
                            Label("Please select something").SetContent(dropdown)
                        ),
                        TextBlock("Results Summary").Medium(),
                        Stack().WS().MaxWidth(480.px()).Padding(8.px()).Children(
                            Label("Validity (this only checks fields that User has interacted with so far)").Inline().SetContent(looksValidSoFar),
                            Label("Test revalidation (will fail if repeated)").SetContent(Button("Validate").OnClick((s, b) => validator.Revalidate()))
                        )
                    )).SetTitle("Usage"))
                )
               .FlatSection(
                    Stack().Children(
                        Card(EveryInput()).SetTitle("Every input"))
                )
               .SeeAlso(typeof(FormSample), typeof(TextBoxSample), typeof(PropertyGridSample), typeof(QuestionnaireSample), typeof(SaveButtonSample), typeof(BindingSample));

            // 2020-09-16 DWR: The form here follows the pattern of not disabling the submit button (the "Validate" button in this case), so they can enter as much or as little of it as they want and then try to submit and if they
            // have left required fields unfilled (or not corrected any pre-filled invalid values) then they will THEN be informed of it. But if we wanted to disable the form submit button until the form was known to be in a valid
            // state then the "AreCurrentValuesAllValid" method can be called after the form is rendered and the button enabled state set accordingly and then updated after each ValidationOccured event.
            console.log("Is form initially in a valid state: " + validator.AreCurrentValuesAllValid());
        }

        // The inputs that are not a text field: they take the same rules, show the same message and are disabled the same way.
        private static IComponent EveryInput()
        {
            var validator = Validator();

            var terms     = CheckBox("I accept the terms").Validation(c => c.IsChecked ? null : "Accept the terms", validator);
            var alerts    = Toggle("Alerts").Validation(t => t.IsChecked ? null : "Turn alerts on", validator);
            var plan      = ChoiceGroup("Plan").Horizontal().Choices(Choice("Free"), Choice("Team"), Choice("Company")).Required().Validation(g => g.SelectedOption is null ? "Choose a plan" : null, validator);
            var rating    = Rating(5).Validation(r => r.Value == 0 ? "Rate it" : null, validator);
            var seats     = Slider(val: 0, min: 0, max: 50).Validation(s => s.Value == 0 ? "At least one seat" : null, validator);
            var size      = StepsSlider("Small", "Medium", "Large").Validation(s => s.Value == "Small" ? "Medium or larger" : null, validator);
            var tags      = TagsInput().Validation(t => t.Tags.Count == 0 ? "Add a tag" : null, validator);
            var trip      = DateRangePicker().Validation(r => r.From is null || r.To is null ? "Choose both dates" : null, validator);
            var file      = FileSelector().Validation(f => f.SelectedFile is null ? "Choose a file" : null, validator);
            var title     = EditableLabel("Untitled").Validation(l => l.Text == "Untitled" ? "Give it a name" : null, validator);
            var view      = IconToggle(IconToggleItem(UIcons.List, "List", "list"), IconToggleItem(UIcons.Apps, "Grid", "grid")).Validation(v => v.SelectedItem == "list" ? "Choose the grid" : null, validator);
            var schedule  = CronEditor().Validation(c => c.Value.enabled ? null : "Turn the schedule on", validator);

            void Disable(bool value)
            {
                terms.Disabled(value);
                alerts.Disabled(value);
                plan.Disabled(value);
                rating.Disabled(value);
                seats.Disabled(value);
                size.Disabled(value);
                tags.Disabled(value);
                trip.Disabled(value);
                file.Disabled(value);
                title.Disabled(value);
                view.Disabled(value);
                schedule.Disabled(value);
            }

            return VStack().WS().Gap(16.px()).Children(
                HStack().Gap(8.px()).AlignItemsCenter().Children(
                    Button("Validate").Primary().OnClick(() => validator.Revalidate()),
                    Button("Reset").OnClick(() => validator.ResetState()),
                    Toggle("Disabled").OnChange((t, _) => Disable(t.IsChecked))),
                Grid(new[] { new UnitSize("repeat(auto-fill, minmax(min(100%, 280px), 1fr))") }).WS().Gap(24.px()).RowGap(8.px()).Children(
                    terms,
                    alerts,
                    Label("Rating").SetContent(rating),
                    Label("View").SetContent(view),
                    plan,
                    Label("Seats").SetContent(seats),
                    Label("Size").SetContent(size),
                    Label("Tags").SetContent(tags),
                    Label("Trip").SetContent(trip),
                    Label("File").SetContent(file),
                    Label("Title").SetContent(title),
                    Label("Schedule").SetContent(schedule)));
        }

        public HTMLElement Render() => content.Render();
    }
}