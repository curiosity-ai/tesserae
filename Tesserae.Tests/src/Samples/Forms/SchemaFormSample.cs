using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Forms, Order = 15, Icon = UIcons.Form, Description = "A validated form built from a JSON Schema")]
    public class SchemaFormSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public SchemaFormSample()
        {
            _content = SectionStack().Secondary()
               .SampleTitle(typeof(SchemaFormSample), UIcons.Form, "A validated form built from a JSON Schema")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Gap(12.px()).Children(
                        TextBlock("For fields only known at run time: an agent's questions, a tool's arguments, a plugin's settings. For a C# type, use PropertyGrid."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Gap(12.px()).Children(
                        SchemaForm(SCHEMA).SubmitText("Create project").OnSubmit(json => Toast().Success("Submitted", json)).MaxWidth(520.px()))).SetTitle("Usage")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Gap(12.px()).Children(
                        SchemaForm("{\"type\":\"object\",\"properties\":{\"address\":{\"type\":\"object\",\"title\":\"Address\"}},\"required\":[\"address\"]}"))).SetTitle("Unreadable fields")))
               .SeeAlso(typeof(PropertyGridSample), typeof(QuestionnaireSample), typeof(ValidatorSample), typeof(FormSample));
        }

        private const string SCHEMA = @"{
            ""type"": ""object"",
            ""title"": ""New project"",
            ""required"": [""name"", ""region"", ""seats""],
            ""properties"": {
                ""name"":     { ""type"": ""string"", ""title"": ""Name"", ""minLength"": 3, ""maxLength"": 40 },
                ""owner"":    { ""type"": ""string"", ""title"": ""Owner"", ""format"": ""email"", ""description"": ""Gets the billing mail"" },
                ""seats"":    { ""type"": ""integer"", ""title"": ""Seats"", ""minimum"": 1, ""maximum"": 500, ""default"": 5 },
                ""region"":   { ""type"": ""string"", ""title"": ""Region"", ""oneOf"": [
                                 { ""const"": ""eu"", ""title"": ""Europe"", ""description"": ""Data stays in the EU"" },
                                 { ""const"": ""us"", ""title"": ""United States"" } ] },
                ""language"": { ""type"": ""string"", ""title"": ""Language"", ""enum"": [""English"", ""German"", ""French"", ""Spanish"", ""Italian"", ""Portuguese""], ""default"": ""English"" },
                ""channels"": { ""type"": ""array"", ""title"": ""Notify by"", ""maxItems"": 2, ""items"": { ""type"": ""string"", ""enum"": [""Mail"", ""Chat"", ""Phone""] }, ""default"": [""Mail""] },
                ""start"":    { ""type"": ""string"", ""title"": ""Starts on"", ""format"": ""date"" },
                ""notes"":    { ""type"": ""string"", ""title"": ""Notes"", ""maxLength"": 500 },
                ""private"":  { ""type"": ""boolean"", ""title"": ""Private"", ""description"": ""Only members can see it"", ""default"": true }
            }
        }";

        public HTMLElement Render() => _content.Render();
    }
}
