using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Tesserae;
using static Transpose.Core.dom;
using static Tesserae.Tests.Samples.SamplesHelper;
using static Tesserae.UI;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Lists, Order = 20, Icon = UIcons.TableRows, Description = "A sortable, groupable table of records")]
    public class DetailsListSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public DetailsListSample()
        {
            var query = Router.GetQueryParameters();
            int page  = query.ContainsKey("page") && query.TryGetValue("page", out var queryPageStr) && int.TryParse(queryPageStr, out var queryPage) ? queryPage : 2;

            _content = SectionStack().Secondary()
                   .SampleTitle(typeof(DetailsListSample), UIcons.List, "A list that displays details")
                   .FlatSection(Stack().Children(
                        Card(VStack().WS().Children(
                        TextBlock("DetailsList is a robust way to display an information-rich collection of items. It supports sorting, grouping, filtering, and pagination."),
                        TextBlock("It is classically used for file explorers, database record views, or any scenario where information density is critical."))).SetTitle("Overview")))
                   .FlatSection(Stack().Children(
                        Card(VStack().WS().Children(
                        TextBlock("Use DetailsList when users need to compare items across multiple metadata fields. Display columns in order of importance from left to right. Provide ample default width for each column to avoid unnecessary truncation. Use compact mode when vertical space is limited or when displaying very large datasets. Always provide a clear empty state message if the list contains no items."))).SetTitle("Best Practices")))
                   .FlatSection(Stack().Children(
                        Card(VStack().WS().Children(
                        SampleSubTitle("Standard File List"),
                        TextBlock("A list with textual rows, supporting sorting and custom column widths."),
                        DetailsList<DetailsListSampleFileItem>(
                                IconColumn(Icon(UIcons.File), width: 32.px(), title: "Type"),
                                DetailsListColumn(title: "File Name", width: 350.px(), enableColumnSorting: true, sortingKey: "FileName", isRowHeader: true),
                                DetailsListColumn(title: "Date Modified", width: 170.px(), enableColumnSorting: true, sortingKey: "DateModified"),
                                DetailsListColumn(title: "Modified By", width: 150.px(), enableColumnSorting: true, sortingKey: "ModifiedBy"),
                                DetailsListColumn(title: "File Size", width: 120.px(), enableColumnSorting: true, sortingKey: "FileSize"))
                           .Height(400.px())
                           .WithListItems(GetDetailsListItems())
                           .SortedBy("FileName")
                           .MB(32),
                        SampleSubTitle("Selecting Rows"),
                        TextBlock("Selected rows bring up their actions where the toolbar was. Shift takes a range."),
                        SelectableFiles().MB(32),
                        SampleSubTitle("Responsive Widths"),
                        TextBlock("Percentage-based widths with max-width constraints. Drag the edge of a header to change a column, double-click it to fit."),
                        DetailsList<DetailsListSampleFileItem>(
                                IconColumn(Icon(UIcons.File), width: 64.px(), title: "Type"),
                                DetailsListColumn(title: "File Name", width: 40.percent(), enableColumnSorting: true, sortingKey: "FileName", isRowHeader: true),
                                DetailsListColumn(title: "Date Modified", width: 30.percent(), maxWidth: 150.px(), enableColumnSorting: true, sortingKey: "DateModified"),
                                DetailsListColumn(title: "Modified By", width: 30.percent(), maxWidth: 150.px(), enableColumnSorting: true, sortingKey: "ModifiedBy"),
                                DetailsListColumn(title: "File Size", width: 10.percent(), maxWidth: 150.px(), enableColumnSorting: true, sortingKey: "FileSize"))
                           .ResizableColumns()
                           .Height(400.px())
                           .WidthStretch()
                           .WithListItems(GetDetailsListItems())
                           .MB(32),
                        SampleSubTitle("Interactive Components in Rows"),
                        TextBlock("DetailsList can host any Tesserae component within its cells."),
                        DetailsList<DetailsListSampleItemWithComponents>(
                                IconColumn(Icon(UIcons.AppleWhole), width: 32.px(), title: "Type"),
                                DetailsListColumn(title: "Status", width: 120.px()),
                                DetailsListColumn(title: "Name", width: 250.px(), isRowHeader: true),
                                DetailsListColumn(title: "Action", width: 150.px()),
                                DetailsListColumn(title: "Rating", width: 400.px()))
                           .Compact()
                           .Height(400.px())
                           .WithListItems(GetComponentDetailsListItems())
                           .MB(32),
                        SampleSubTitle("Sized to Its Rows"),
                        TextBlock("MaxHeight caps the list; below the cap it is as tall as its rows."),
                        HStack().WS().Gap(16.px()).AlignItems(ItemAlign.Start).Children(
                            DetailsList<DetailsListSampleFileItem>(
                                    IconColumn(Icon(UIcons.File), width: 32.px(), title: "Type"),
                                    DetailsListColumn(title: "File Name", width: 180.px(), isRowHeader: true),
                                    DetailsListColumn(title: "Date Modified", width: 120.px()),
                                    DetailsListColumn(title: "Modified By", width: 100.px()),
                                    DetailsListColumn(title: "File Size", width: 100.px()))
                               .MaxHeight(300.px())
                               .WithListItems(GetDetailsListItems(1, 3))
                               .Grow(),
                            DetailsList<DetailsListSampleFileItem>(
                                    IconColumn(Icon(UIcons.File), width: 32.px(), title: "Type"),
                                    DetailsListColumn(title: "File Name", width: 180.px(), isRowHeader: true),
                                    DetailsListColumn(title: "Date Modified", width: 120.px()),
                                    DetailsListColumn(title: "Modified By", width: 100.px()),
                                    DetailsListColumn(title: "File Size", width: 100.px()))
                               .MaxHeight(300.px())
                               .WithListItems(GetDetailsListItems(1, 100))
                               .Grow())
                           .MB(32),
                        SampleSubTitle("Paginated and Empty States"),
                        SplitView().Resizable().SplitInMiddle().Left(
                            VStack().WS().Children(
                                TextBlock("Infinite scrolling").SemiBold(),
                                DetailsList<DetailsListSampleFileItem>(
                                        IconColumn(Icon(UIcons.File), width: 64.px(), title: "Type"),
                                        DetailsListColumn(title: "File Name", width: 40.percent(), enableColumnSorting: true, sortingKey: "FileName", isRowHeader: true),
                                        DetailsListColumn(title: "Date Modified", width: 30.percent(), maxWidth: 150.px(), enableColumnSorting: true, sortingKey: "DateModified"),
                                        DetailsListColumn(title: "Modified By", width: 30.percent(), maxWidth: 150.px(), enableColumnSorting: true, sortingKey: "ModifiedBy"),
                                        DetailsListColumn(title: "File Size", width: 10.percent(), maxWidth: 150.px(), enableColumnSorting: true, sortingKey: "FileSize"))
                                   .Selectable()
                                   .Height(300.px())
                                   .WithListItems(GetDetailsListItems(0, page))
                                   .WithPaginatedItems(async () =>
                                    {
                                        page++;
                                        Router.ReplaceQueryParameters(p => p.With("page", page.ToString()));
                                        return await GetDetailsListItemsAsync(page, 5);
                                    })
                            )).Right(
                            VStack().WS().Children(
                                TextBlock("Empty State").SemiBold(),
                                DetailsList<DetailsListSampleFileItem>(
                                        IconColumn(Icon(UIcons.File), width: 64.px(), title: "Type"),
                                        DetailsListColumn(title: "File Name", width: 40.percent(), enableColumnSorting: true, sortingKey: "FileName", isRowHeader: true),
                                        DetailsListColumn(title: "Date Modified", width: 30.percent(), maxWidth: 150.px(), enableColumnSorting: true, sortingKey: "DateModified"),
                                        DetailsListColumn(title: "Modified By", width: 30.percent(), maxWidth: 150.px(), enableColumnSorting: true, sortingKey: "ModifiedBy"),
                                        DetailsListColumn(title: "File Size", width: 10.percent(), maxWidth: 150.px(), enableColumnSorting: true, sortingKey: "FileSize"))
                                   .WithEmptyMessage(() => EmptyState("No files", UIcons.FolderOpen).Action("Upload", () => Toast().Information("Upload")))
                                   .Height(300.px())
                                   .WithListItems(new DetailsListSampleFileItem[0])
                            )
                        )
                    )).SetTitle("Usage")))
                   .SeeAlso(typeof(VirtualizedListSample), typeof(ItemsListSample), typeof(SearchableListSample), typeof(PropertyGridSample), typeof(PaginationSample));
        }

        private IComponent SelectableFiles()
        {
            var files = GetDetailsListItems(1, 30).ToList();

            DetailsList<DetailsListSampleFileItem> list = null;

            void Show(string search) => list.WithListItems(files.Where(f => f.FileName.ToLower().Contains(search.ToLower())).ToArray());

            var search = SearchBox("Search files").SearchAsYouType().OnSearch((_, text) => Show(text)).W(240);

            list = DetailsList<DetailsListSampleFileItem>(
                        IconColumn(Icon(UIcons.File), width: 40.px(), title: "Type"),
                        DetailsListColumn(title: "File Name",     width: 2.fr(), enableColumnSorting: true, sortingKey: "FileName", isRowHeader: true),
                        DetailsListColumn(title: "Date Modified", width: 1.fr(), enableColumnSorting: true, sortingKey: "DateModified"),
                        DetailsListColumn(title: "Modified By",   width: 1.fr(), enableColumnSorting: true, sortingKey: "ModifiedBy"),
                        DetailsListColumn(title: "File Size",     width: 1.fr(), enableColumnSorting: true, sortingKey: "FileSize"))
               .Selectable(RowSelectionMode.Multiple, rowKey: f => f.FileName)
               .SelectionBar(
                    selected => new IComponent[]
                    {
                        Button("Download").SetIcon(UIcons.Download).OnClick(() => Toast().Information($"Downloading {selected.Count} files")),
                        Button("Delete").Danger().SetIcon(UIcons.Trash).OnClick(() =>
                        {
                            files.RemoveAll(f => selected.Contains(f));
                            Show(search.Text ?? "");
                        })
                    },
                    toolbar: HStack().WS().AlignItemsCenter().Children(search, Raw(Div(Att())).Grow(), Button("Upload").Primary().SetIcon(UIcons.Upload).OnClick(() => Toast().Information("Upload"))))
               .ResizableColumns()
               .WithEmptyMessage(() => EmptyState("No files", UIcons.FolderOpen))
               .WithListItems(files.ToArray())
               .SortedBy("FileName");

            return list.Height(400.px()).WS();
        }

        private async Task<DetailsListSampleFileItem[]> GetDetailsListItemsAsync(int start = 1, int count = 100)
        {
            await Task.Delay(1000);
            return GetDetailsListItems(start, count);
        }

        private DetailsListSampleFileItem[] GetDetailsListItems(int start = 1, int count = 100)
        {
            return Enumerable.Range(start, count).Select(n => new DetailsListSampleFileItem(UIcons.FileWord, $"Document_{n}.docx", DateTime.Today.AddDays(-n), "System", n * 1.5)).ToArray();
        }

        private DetailsListSampleItemWithComponents[] GetComponentDetailsListItems()
        {
            return Enumerable.Range(1, 20).Select(n => new DetailsListSampleItemWithComponents()
                       .WithIcon(UIcons.Database)
                       .WithCheckBox(CheckBox("Active").Checked())
                       .WithName($"Record {n}")
                       .WithButton(Button("Edit").Primary().OnClick((s, e) => Toast().Information($"Editing {n}")))
                       .WithChoiceGroup(ChoiceGroup().Horizontal().Choices(Choice("A"), Choice("B"), Choice("C")))
                ).ToArray();
        }

        public HTMLElement Render() => _content.Render();
    }

    public class DetailsListSampleFileItem : Tesserae.IDetailsListItem<DetailsListSampleFileItem>
    {
        public DetailsListSampleFileItem(UIcons icon, string name, DateTime modified, string by, double size) { FileIcon = icon; FileName = name; DateModified = modified; ModifiedBy = by; FileSize = size; }
        public UIcons FileIcon { get; }
        public string FileName { get; }
        public DateTime DateModified { get; }
        public string ModifiedBy { get; }
        public double FileSize { get; }
        public bool EnableOnListItemClickEvent => true;
        public void OnListItemClick(int index) => Toast().Information($"Clicked: {FileName}");
        public int CompareTo(DetailsListSampleFileItem other, string key)
        {
            switch (key)
            {
                case "FileName":     return string.Compare(FileName, other.FileName, StringComparison.OrdinalIgnoreCase);
                case "DateModified": return DateModified.CompareTo(other.DateModified);
                case "ModifiedBy":   return string.Compare(ModifiedBy, other.ModifiedBy, StringComparison.OrdinalIgnoreCase);
                case "FileSize":     return FileSize.CompareTo(other.FileSize);
                default:             return 0;
            }
        }
        public IEnumerable<IComponent> Render(IList<IDetailsListColumn> columns, Func<IDetailsListColumn, Func<IComponent>, IComponent> cell)
        {
            yield return cell(columns[0], () => Icon(FileIcon));
            yield return cell(columns[1], () => TextBlock(FileName));
            yield return cell(columns[2], () => TextBlock(DateModified.ToShortDateString()));
            yield return cell(columns[3], () => TextBlock(ModifiedBy));
            yield return cell(columns[4], () => TextBlock(FileSize.ToString("N1") + " KB"));
        }
    }

    public class DetailsListSampleItemWithComponents : IDetailsListItem<DetailsListSampleItemWithComponents>
    {
        public UIcons Icon { get; private set; }
        public CheckBox CheckBox { get; private set; }
        public string Name { get; private set; }
        public Button Button { get; private set; }
        public ChoiceGroup ChoiceGroup { get; private set; }
        public bool EnableOnListItemClickEvent => false;
        public void OnListItemClick(int index) {}
        public int CompareTo(DetailsListSampleItemWithComponents other, string key) => 0;
        public DetailsListSampleItemWithComponents WithIcon(UIcons icon) { Icon = icon; return this; }
        public DetailsListSampleItemWithComponents WithCheckBox(CheckBox cb) { CheckBox = cb; return this; }
        public DetailsListSampleItemWithComponents WithName(string name) { Name = name; return this; }
        public DetailsListSampleItemWithComponents WithButton(Button btn) { Button = btn; return this; }
        public DetailsListSampleItemWithComponents WithChoiceGroup(ChoiceGroup cg) { ChoiceGroup = cg; return this; }
        public IEnumerable<IComponent> Render(IList<IDetailsListColumn> columns, Func<IDetailsListColumn, Func<IComponent>, IComponent> cell)
        {
            yield return cell(columns[0], () => Icon(Icon));
            yield return cell(columns[1], () => CheckBox);
            yield return cell(columns[2], () => TextBlock(Name));
            yield return cell(columns[3], () => Button);
            yield return cell(columns[4], () => ChoiceGroup);
        }
    }
}
