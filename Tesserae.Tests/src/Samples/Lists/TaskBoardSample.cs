using System;
using static Tesserae.UI;
using Tesserae.Signals;
using Transpose.Signals;
using static Tesserae.Tests.Samples.SamplesHelper;
using static Transpose.Core.dom;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Lists, Order = 90, Icon = UIcons.Dashboard, Description = "Kanban columns with draggable cards")]
    public class TaskBoardSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public TaskBoardSample()
        {
            var todo       = TaskBoardColumn("To Do");
            var inProgress = TaskBoardColumn("In Progress");

            var board = TaskBoard()
                .OnColumnDrop(e => console.log($"Column dropped: oldIndex={e.oldIndex}, newIndex={e.newIndex}"))
                .OnColumnUpdate(e => console.log($"Column updated: oldIndex={e.oldIndex}, newIndex={e.newIndex}"))
                .Columns(
                    todo
                        .OnCardAdd(e => console.log("Card added to To Do"))
                        .OnCardRemove(e => console.log("Card removed from To Do"))
                        .OnCardDrop(e => console.log("Card dropped in To Do"))
                        .OnCardUpdate(e => console.log("Card updated in To Do"))
                        .Cards(
                            TaskBoardCard(TextBlock("Research user needs and identify key personas for the upcoming sprint."))
                                .Header(HStack().JustifyContent(ItemJustify.Between).Width(100.percent()).Children(
                                    Badge("Design").Primary(),
                                    TextBlock("T-101").Small().Secondary()
                                ))
                                .Footer(HStack().JustifyContent(ItemJustify.Between).Width(100.percent()).Children(
                                    Icon(UIcons.Comment).Small().Class("tss-text-secondary").Tooltip("3 Comments"),
                                    Avatar(initials: "JD").Size(AvatarSize.XSmall)
                                )),
                            TaskBoardCard(TextBlock("Draft UI mockups")),
                            TaskBoardCard(TextBlock("Setup project repo"))
                                .Footer(HStack().JustifyContent(ItemJustify.End).Width(100.percent()).Children(
                                    Avatar(initials: "KL").Size(AvatarSize.XSmall)
                                ))
                        ),
                    inProgress
                        .OnCardAdd(e => console.log("Card added to In Progress"))
                        .OnCardRemove(e => console.log("Card removed from In Progress"))
                        .OnCardDrop(e => console.log("Card dropped in In Progress"))
                        .OnCardUpdate(e => console.log("Card updated in In Progress"))
                        .Cards(
                            TaskBoardCard(TextBlock("Implement TaskBoard component").SemiBold())
                                .Header(HStack().JustifyContent(ItemJustify.Between).Width(100.percent()).Children(
                                    Badge("Feature").Danger(),
                                    TextBlock("T-102").Small().Secondary()
                                ))
                                .Footer(HStack().JustifyContent(ItemJustify.Between).Width(100.percent()).Children(
                                    HStack().Children(Icon(UIcons.PaperclipVertical).Small().Class("tss-text-secondary").Tooltip("2 Attachments")),
                                    Avatar(initials: "MW").Size(AvatarSize.XSmall)
                                )),
                            TaskBoardCard(TextBlock("Add Playwright tests"))
                                .Header(Badge("Testing").Success()),
                            TaskBoardCard(TextBlock("Migrate the build agents - locked, it stays where it is"))
                                .Header(Badge("Locked").Warning())
                                .Locked()
                        ),
                    TaskBoardColumn("Done")
                        .HeaderCommands(Badge("no drops"))
                        .AcceptDrops(false)
                        .OnCardAdd(e => console.log("Card added to Done"))
                        .OnCardRemove(e => console.log("Card removed from Done"))
                        .OnCardDrop(e => console.log("Card dropped in Done"))
                        .OnCardUpdate(e => console.log("Card updated in Done"))
                        .Cards(
                            TaskBoardCard(TextBlock("Create project plan"))
                                .Footer(HStack().JustifyContent(ItemJustify.Between).Width(100.percent()).Children(
                                    TextBlock("Approved").Small().Success(),
                                    Avatar(initials: "AS").Size(AvatarSize.XSmall).Presence(AvatarPresence.Online)
                                )),
                            TaskBoardCard(TextBlock("Initial meeting"))
                        )
                );

            var rowMode = new State<bool>(false);
            var toggle = IconToggle(
                IconToggleItem(UIcons.TableColumns, "Column Mode", false),
                IconToggleItem(UIcons.TableRows, "Row Mode", true)
            ).Bind(rowMode);
            board.Bind(() => rowMode.Value, (b, isRowMode) => b.RowMode(isRowMode));

            var readOnly       = new State<bool>(false);
            var stretch        = new State<bool>(false);
            var readOnlyToggle = Toggle("Read Only").Bind(readOnly);
            var stretchToggle  = Toggle("Stretch Columns").Bind(stretch);
            board.Bind(() => readOnly.Value, (b, on) => b.ReadOnly(on));
            board.Bind(() => stretch.Value, (b, on) => b.StretchColumns(on));

            // One card at a time, in place: the other cards keep their elements.
            var added   = 0;
            var addCard = Button("Add card").SetIcon(UIcons.Plus).Id("taskboard-add-card").OnClick(() =>
            {
                added++;
                todo.InsertCard(0, TaskBoardCard(TextBlock($"New task {added}")));
            });

            var startCard = Button("Start first card").SetIcon(UIcons.ArrowRight).Id("taskboard-move-card").OnClick(() =>
            {
                var cards = todo.GetCards();

                if (cards.Count > 0) inProgress.InsertCard(0, cards[0]);
            });

            var sinkCard = Button("Move first to bottom").SetIcon(UIcons.ArrowDown).Id("taskboard-sink-card").OnClick(() =>
            {
                var cards = inProgress.GetCards();

                if (cards.Count > 1) inProgress.MoveCard(cards[0], cards.Count - 1);
            });

            var removeCard = Button("Remove last card").SetIcon(UIcons.Trash).Id("taskboard-remove-card").OnClick(() =>
            {
                var cards = todo.GetCards();

                if (cards.Count > 0) todo.RemoveCard(cards[cards.Count - 1]);
            });

            var narrow = TaskBoard()
               .ReorderColumns(false)
               .Columns(
                    TaskBoardColumn("Backlog").Cards(
                        TaskBoardCard(TextBlock("Write the release notes")),
                        TaskBoardCard(TextBlock("Triage the crash reports")).Header(Badge("Bug").Danger()),
                        TaskBoardCard(TextBlock("Plan the next sprint"))),
                    TaskBoardColumn("Doing").Cards(
                        TaskBoardCard(TextBlock("Review the board layout")).Header(Badge("Design").Primary())),
                    TaskBoardColumn("Done").Cards(
                        TaskBoardCard(TextBlock("Ship 1.2")),
                        TaskBoardCard(TextBlock("Fix the login redirect"))))
               .Id("taskboard-narrow")
               .Height(460.px());

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(TaskBoardSample), UIcons.ClipboardList, "A board for managing tasks")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("TaskBoard provides a Trello-like interface with draggable columns and cards. Use it for Kanban boards and task management."),
                    HStack().Children(toggle, readOnlyToggle, stretchToggle),
                    HStack().Wrap().Gap(8.px()).Children(addCard, startCard, sinkCard, removeCard),
                    board.Id("taskboard-main").Height(600.px())
               )).SetTitle("Overview"),
                    Card(VStack().WS().Children(
                    TextBlock("A board narrower than 640px shows one column at a time: swipe between them, or tap a tab. On a touch screen, hold a card to pick it up.").Secondary(),
                    Stack().MaxWidth(380.px()).WS().Children(narrow)
               )).SetTitle("Narrow")))
               .SeeAlso(typeof(CardSample), typeof(PlanSample), typeof(DetailsListSample), typeof(GesturesSample), typeof(StackSample));
        }

        public HTMLElement Render() => _content.Render();
    }
}
