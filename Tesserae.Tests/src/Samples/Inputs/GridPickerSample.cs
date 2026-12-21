using System;
using System.Linq;
using Tesserae.Signals;
using Transpose.Signals;
using static Transpose.Core.dom;
using static Tesserae.Tests.Samples.SamplesHelper;
using static Tesserae.UI;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Inputs, Order = 160, Icon = UIcons.TableLayout, Description = "Drag to select states across a grid")]
    public class GridPickerSample : IComponent, ISample
    {
        private readonly IComponent _content;
        public GridPickerSample()
        {
            var picker = GridPicker(
                columnNames: new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" },
                rowNames: new[] { "Morning", "Afternoon", "Night" },
                states: 3,
                initialStates: new[]
                {
                    new[] { 0, 0, 0, 0, 0, 0, 0 },
                    new[] { 0, 0, 0, 0, 0, 0, 0 },
                    new[] { 0, 0, 0, 0, 0, 0, 0 }
                },
                formatState: (btn, state, previousState) =>
                {
                    string text = "";
                    switch (state)
                    {
                        case 0: text = "☠"; break;
                        case 1: text = "🐢"; break;
                        case 2: text = "🐇"; break;
                    }

                    if (previousState >= 0 && previousState != state)
                    {
                        switch (previousState)
                        {
                            case 0: text = $"☠ -> {text}"; break;
                            case 1: text = $"🐢 -> {text}"; break;
                            case 2: text = $"🐇 -> {text}"; break;
                        }
                    }
                    btn.SetText(text);
                });

            var hourPicker = GridPicker(
                rowNames: new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" },
                columnNames: Enumerable.Range(0, 24).Select(n => $"{n:00}").ToArray(),
                states: 4,
                initialStates: Enumerable.Range(0, 7).Select(_ => new int[24]).ToArray(),
                formatState: (btn, state, previousState) =>
                {
                    string color = "";
                    switch (state)
                    {
                        //From the theme's own surface to its success colour, so the ramp reads in either mode
                        case 0: color = Theme.Default.BackgroundActive; break;
                        case 1: color = "color-mix(in srgb, var(--tss-success-background-color) 35%, var(--tss-default-background-active-color))"; break;
                        case 2: color = "color-mix(in srgb, var(--tss-success-background-color) 65%, var(--tss-default-background-active-color))"; break;
                        case 3: color = Theme.Success.Background; break;
                    }
                    btn.Background(color);
                },
                columns: new[] { 128.px(), 24.px() },
                rowHeight: 24.px());

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(GridPickerSample), UIcons.Table, "A control to pick an item from a grid")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("The GridPicker component provides an interactive grid where each cell can cycle through a predefined number of states. It's highly customizable through its state formatting logic."),
                    TextBlock("Common use cases include scheduling, availability maps, or any scenario where you need to visualize and edit state across two dimensions."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Use GridPickers for dense state selection where labels for each cell would be too cluttered. Provide a clear legend or visual cues for what each state represents. Ensure the row and column headers are descriptive. If the grid is large, consider how it will behave on smaller screens. Leverage the state formatting to provide rich feedback, such as changing colors, icons, or text based on the current state."))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    SampleSubTitle("Simple Schedule Example"),
                    TextBlock("Click on cells to cycle through states: Dead (☠), Slow (🐢), and Fast (🐇)."),
                    picker,
                    SampleSubTitle("Heatmap/Availability Example"),
                    TextBlock("Assigning different background colors based on state levels (0 to 3)."),
                    hourPicker,
                    SampleSubTitle("Dynamic/Calculated Grid"),
                    TextBlock("Using GridPicker for a complex logic visualization (Game of Life)."),
                    GetGameOfLifeSample())).SetTitle("Usage")))
               .SeeAlso(typeof(GridSample), typeof(ChoiceGroupSample), typeof(PickerSample), typeof(EmojiSample));
        }

        private static Stack GetGameOfLifeSample()
        {
            int height   = 32;
            int width    = 32;
            var isPaused = new State<bool>(false);

            var grid = GridPicker(
                rowNames: Enumerable.Range(0,    height).Select(n => $"{n:00}").ToArray(),
                columnNames: Enumerable.Range(0, width).Select(n => $"{n:00}").ToArray(),
                states: 2,
                initialStates: Enumerable.Range(0, width).Select(_ => new int[height]).ToArray(),
                formatState: (btn, state, previousState) =>
                {
                    string color = state == 0 ? Theme.Default.Background : Theme.Default.Foreground;
                    btn.Background(color);
                },
                columns: new[] { 128.px(), 24.px() },
                rowHeight: 24.px());

            grid.WhenMounted(() =>
            {
                var t = window.setInterval((_) => { if (grid.IsMounted()) Grow(); }, 200);
                grid.WhenRemoved(() => window.clearInterval(t));
            });

            var btnReset = Button("Reset").SetIcon(UIcons.Bomb).OnClick(() =>
            {
                var state = grid.GetState();
                foreach (var a in state) for (int i = 0; i < a.Length; i++) a[i] = 0;
                grid.SetState(state);
            });

            var btnPause = Button("Pause").SetIcon(UIcons.Pause)
               .OnClick(() => isPaused.Value = !isPaused.Value)
               .Bind(() => isPaused.Value, (b, paused) => b.SetIcon(paused ? UIcons.Play : UIcons.Pause).SetText(paused ? "Resume" : "Pause"));

            void Grow()
            {
                if (grid.IsDragging || isPaused.Value) return;
                var previous = grid.GetState();
                var cells    = grid.GetState();
                for (int i = 0; i < height; i++)
                {
                    for (int j = 0; j < width; j++)
                    {
                        int alive = GetNeighbors(previous, i, j);
                        if (cells[i][j] == 1) cells[i][j] = (alive < 2 || alive > 3) ? 0 : 1;
                        else if (alive == 3) cells[i][j] = 1;
                    }
                }
                grid.SetState(cells);
            }

            int GetNeighbors(int[][] cells, int x, int y)
            {
                int count = 0;
                for (int i = x - 1; i <= x + 1; i++)
                {
                    for (int j = y - 1; j <= y + 1; j++)
                    {
                        if (i < 0 || j < 0 || i >= height || j >= width || (i == x && j == y)) continue;
                        if (cells[i][j] == 1) count++;
                    }
                }
                return count;
            }

            return VStack().WS().Children(HStack().WS().Children(btnPause, btnReset), grid.WS());
        }

        public HTMLElement Render() => _content.Render();
    }
}
