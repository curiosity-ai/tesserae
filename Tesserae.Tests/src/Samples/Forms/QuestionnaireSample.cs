using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Forms, Order = 20, Icon = UIcons.CommentQuestion, Description = "Inline questions and answer options for chats")]
    public class QuestionnaireSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public QuestionnaireSample()
        {
            _content = SectionStack().Secondary()
                .SampleTitle(typeof(QuestionnaireSample), UIcons.Comment, "Inline question + answer-options widget for AI chats")
                .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("Questionnaire renders a single question and a list of selectable answer options. Once the user picks an option (or one is set programmatically) the component switches to a \"response selected\" mode that disables further input and highlights the chosen answer.")
                    )).SetTitle("Overview")))
                .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleSubTitle("Unanswered"),
                        Questionnaire("Do you want to delete this file?", "Yes", "No", "Show me the diff first")
                            .OnAnswered(q => console.log("Answered: " + q.Answer)),

                        SampleSubTitle("A recommendation, and room for one's own words"),
                        Questionnaire("Where should a webhook go after five failed tries?", "Dead-letter table", "Drop and log")
                            .Recommended("Dead-letter table")
                            .AllowOwnAnswer("Or your own words")
                            .OnAnswered(q => Toast().Success(q.Answer)),

                        SampleSubTitle("With what each option means"),
                        Questionnaire("How should the migration run?")
                            .AddOption("Online", "Takes longer, and nobody notices")
                            .AddOption("In a window", "Ten minutes of downtime on Sunday night")
                            .AddOption("Not now", "Ask again next week")
                            .Recommended("Online")
                            .OnAnswered(q => Toast().Success(q.Answer)),

                        SampleSubTitle("Several answers"),
                        Questionnaire("Which environments should it reach?", "Development", "Staging", "Production")
                            .Multiple()
                            .OnAnswered(q => Toast().Success(q.Answer)),

                        SampleSubTitle("Pre-answered (response-selected mode)"),
                        Questionnaire("Which framework should we use?", "React", "Vue", "Svelte", "Solid")
                            .SetAnswer("Svelte")
                    )).SetTitle("Usage")))
                .SeeAlso(typeof(ChoiceGroupSample), typeof(CheckBoxSample), typeof(RatingSample), typeof(ValidatorSample), typeof(StepperSample));
        }

        public HTMLElement Render() => _content.Render();
    }
}
