using Tesserae.Tests;
using Tesserae.Signals;
using Transpose.Signals;
using static Transpose.Core.dom;
using static Tesserae.Tests.Samples.SamplesHelper;
using static Tesserae.UI;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Inputs, Order = 170, Icon = UIcons.Upload, Description = "File picking and drag-and-drop uploads")]
    public class FileSelectorAndDropAreaSample : IComponent, ISample
    {
        private readonly IComponent _content;

        private sealed class DroppedFile
        {
            public readonly int    Id;
            public readonly string Name;

            public DroppedFile(int id, string name)
            {
                Id   = id;
                Name = name;
            }
        }

        public FileSelectorAndDropAreaSample()
        {
            var size         = new State<string>("");
            var dropReports  = new State<int>(0);
            var lastDrop     = new State<int>(0);
            var droppedFiles = new StateList<DroppedFile>();
            var nextId       = 0;

            void Dropped(File[] files)
            {
                //One call for the whole drop, whatever it held: a drop of three files is one report of three, not three of one.
                dropReports.Value++;
                lastDrop.Value = files.Length;

                foreach (var file in files)
                {
                    droppedFiles.Add(new DroppedFile(nextId++, file.name));
                }
            }

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(FileSelectorAndDropAreaSample), UIcons.FileUpload, "A control to select and drop files")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("FileSelector and FileDropArea provide two different ways for users to upload files. FileSelector uses a standard button that opens the system file dialog, while FileDropArea provides a larger target area for users to drag and drop files directly into the application."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Use FileSelector for simple, single-file selections in forms. Use FileDropArea when users are likely to be uploading multiple files or when a more prominent upload target is desired. Always specify the allowed file types using the 'Accepts' property. Provide immediate feedback after files are selected or dropped, such as displaying the file names or sizes."))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    SampleSubTitle("File Selector"),
                    Label("Selected file size: ").Inline().SetContent(TextBlock(size)),
                    FileSelector().OnFileSelected((fs,                                                                            e) => size.Value = fs.SelectedFile.size.ToString() + " bytes"),
                    FileSelector().SetPlaceholder("You must select a zip file").Required().SetAccepts(".zip").OnFileSelected((fs, e) => size.Value = fs.SelectedFile.size.ToString() + " bytes"),
                    FileSelector().SetPlaceholder("Please select any image").SetAccepts("image/*").OnFileSelected((fs,            e) => size.Value = fs.SelectedFile.size.ToString() + " bytes"),
                    SampleSubTitle("File Drop Area"),
                    Label("Dropped Files: ").SetContent(ForEach(droppedFiles, f => f.Id, f => TextBlock(f.Name).Small())),
                    Label("Drops reported: ").Inline().SetContent(TextBlock(() => dropReports.Value == 0 ? "0" : dropReports.Value + " (" + lastDrop.Value + " files in the last)").Id("file-drop-area-reports")),
                    FileDropArea().OnFilesDropped((s, e) => Dropped(e)).Multiple(),
                    SampleSubTitle("File Drop Area wrapping your own content"),
                    TextBlock("Clicking anywhere opens the file dialog, except on the button below, which keeps its own click.").Small(),
                    FileDropArea(VStack().WS().AlignItemsCenter().P(16).Children(
                        TextBlock("Drag and drop a file here").SemiBold().PB(4),
                        TextBlock("or click to browse").Small(),
                        Button("I have my own click").PT(12).OnClick(() => droppedFiles.Add(new DroppedFile(nextId++, "button clicked")))
                    )).OnFilesDropped((s, e) => Dropped(e)).Multiple().WS()
                )).SetTitle("Usage")))
               .SeeAlso(typeof(OmniBoxSample), typeof(ChatSample), typeof(ContextCardSample), typeof(ValidatorSample));
        }

        public HTMLElement Render() => _content.Render();
    }
}