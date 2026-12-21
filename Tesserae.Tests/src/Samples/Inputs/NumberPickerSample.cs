using System;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Inputs, Order = 110, Icon = UIcons.InputNumeric, Description = "A number input with steppers and bounds")]
    public class NumberPickerSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public NumberPickerSample()
        {
            _content = SectionStack().Secondary()
               .SampleTitle(typeof(NumberPickerSample), UIcons.SortAmountUp, "A control to pick a number")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("The NumberPicker provides an input field specifically for numeric values, leveraging the browser's native number input widget."),
                    TextBlock("It supports constraints like minimum and maximum values, as well as step increments for easier value adjustment."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Use the NumberPicker whenever a precise numeric input is required. Set appropriate 'min', 'max', and 'step' values to guide the user. If the range of numbers is small and discrete, consider using a Slider or ChoiceGroup instead. Use validation to ensure the entered number meets specific criteria (e.g., must be even or positive)."))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    SampleSubTitle("Basic NumberPickers"),
                    VStack().Children(
                        Label("Standard").SetContent(NumberPicker()),
                        Label("Initial value (42)").SetContent(NumberPicker(42)),
                        Label("Disabled").Disabled().SetContent(NumberPicker().Disabled())
                    ),
                    SampleSubTitle("Constraints"),
                    VStack().Children(
                        Label("Between 0 and 100").SetContent(NumberPicker().SetMin(0).SetMax(100)),
                        Label("Step increment of 5").SetContent(NumberPicker().SetStep(5))
                    ),
                    SampleSubTitle("Validation"),
                    VStack().Children(
                        Label("Must be an even number").SetContent(NumberPicker().Validation(np => np.Value % 2 == 0 ? null : "Please choose an even value")),
                        Label("Required field").SetContent(NumberPicker().Required())
                    ),
                    SampleSubTitle("Event Handling"),
                    Label("Quantity").SetContent(NumberPicker().OnChange((s, e) => Toast().Information($"Value changed to: {s.Value}")))
                )).SetTitle("Usage")))
               .SeeAlso(typeof(SliderSample), typeof(StepsSliderSample), typeof(TextBoxSample), typeof(RatingSample));
        }

        public HTMLElement Render() => _content.Render();
    }
}
