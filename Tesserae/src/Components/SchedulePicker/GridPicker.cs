using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TNT;
using static TNT.T;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A GridPicker component that allows users to select states across a grid of buttons,
    /// supporting drag-to-select functionality.
    /// </summary>
    [Transpose.Name("tss.GridPicker")]
    public sealed class GridPicker : IComponent, IBindableComponent<int[][]>, ICanValidate<GridPicker>
    {
        private readonly Stack                                 _stack = VStack().Class("tss-gridpicker");
        private readonly int                                   _columns;
        private readonly int                                   _rows;
        private readonly int                                   _stateCount;
        private          int[][]                               _states;
        private readonly Action<Button, int, int>              _formatState;
        private readonly Button[][]                            _buttons;
        private readonly SettableObservable<int[][]>           _observable;
        private event ComponentEventHandler<GridPicker, Event> Changed;

        /// <summary>
        /// Gets whether the grid picker is currently being dragged.
        /// </summary>
        public bool IsDragging => _dragSource == this;

        /// <summary>
        /// Initializes a new instance of the GridPicker class.
        /// </summary>
        /// <param name="columnNames">Names of the columns.</param>
        /// <param name="rowNames">Names of the rows.</param>
        /// <param name="states">Number of available states for each grid cell.</param>
        /// <param name="initialStates">Initial state values for each cell.</param>
        /// <param name="formatState">An action to format the button based on its state.</param>
        /// <param name="columns">Optional column widths.</param>
        /// <param name="rowHeight">Optional row height.</param>
        public GridPicker(string[] columnNames, string[] rowNames, int states, int[][] initialStates, Action<Button, int, int> formatState, UnitSize[] columns = null, UnitSize rowHeight = null)
        {
            _columns     = columnNames.Length;
            _rows        = rowNames.Length;
            _stateCount  = states;
            _states      = initialStates;
            _formatState = formatState;
            _observable  = new SettableObservable<int[][]>(SnapshotState());

            // The titles of the rows stay put while the columns scroll beside them, so a cell is never without its row on a
            // narrow screen. Both are laid out on the same row tracks.
            var titles     = new List<IComponent>() { TextBlock() };
            var cells      = new List<IComponent>();
            var rowTitles  = new HTMLElement[_rows];

            for (var row = 0; row < _rows; row++)
            {
                var rowText = TextBlock(rowNames[row]).Class("tss-gridpicker-row-title").HS().WS();

                if (rowHeight is object)
                {
                    rowText.Render().style.lineHeight = rowHeight.ToString();
                }

                rowTitles[row] = rowText.Render();
                titles.Add(rowText);
            }

            _buttons = Enumerable.Range(0, _rows).Select(_ => new Button[_columns]).ToArray();

            for (var column = 0; column < _columns; column++)
            {
                var columnText = TextBlock(columnNames[column]).WS().Class("tss-gridpicker-column-title");
                cells.Add(columnText);

                for (var row = 0; row < _rows; row++)
                {
                    var columnIndex = column;
                    var rowIndex    = row;

                    var btn = Button().InField().HS().WS().Class("tss-gridpicker-button").OnClick(() =>
                    {
                        NextState(columnIndex, rowIndex);
                    });
                    // added empty content, otherwise firefox doesn't fire the dragstart event (╯‵□′)╯︵┻━┻
                    var filler = Div(Att("tss-gridpicker-button-content", text: "x"));
                    filler.setAttribute("aria-hidden", "true");
                    btn.Render().appendChild(filler);

                    // Named by where it is, then by whatever the formatter gives it (a text, a tooltip, nothing for a colour)
                    btn.Render().setAttribute("aria-labelledby", $"{AccessibleName.IdOf(columnText.Render())} {AccessibleName.IdOf(rowTitles[row])} {AccessibleName.IdOf(btn.Render())}");

                    ConfigureButton(btn, column, row);

                    cells.Add(btn);
                    _buttons[row][column] = btn;
                }
            }

            UpdateAll();

            if (columns is object)
            {
                if (columns.Length < _columns)
                {
                    columns = columns.Concat(Enumerable.Repeat(columns.Last(), _columns - columns.Length + 1)).ToArray();
                }
            }
            else
            {
                // tss.gridpicker.css turns the floor into the names' own width where there is no room for the names
                columns = new[] { new UnitSize("minmax(max-content, 1fr)") }.Concat(Enumerable.Repeat(new UnitSize("minmax(var(--tss-gridpicker-cell-min, 0px), 1fr)"), _columns)).ToArray();
                _stack.Class("tss-gridpicker-fluid");
            }

            if (rowHeight is null)
            {
                rowHeight = 1.fr();
                _stack.Class("tss-gridpicker-auto-rows");
            }

            var rows = Enumerable.Range(0, _rows + 1).Select(d => rowHeight).ToArray();

            if (columns.Any(c => c.ToString().Contains("%")))
            {
                // A percentage is one of the whole picker, which only a single grid can give it
                _stack.Add(Grid(columns, rows).AlignItemsCenter().WS().PT(16).PB(16).Gap(2.px()).FlowColumn().Children(titles.Concat(cells).ToArray()));
                return;
            }

            // The last track is the space below the cells, where the scrollbar goes, so each cell says which one it is on
            for (var i = 0; i < cells.Count; i++)
            {
                var style = cells[i].Render().style;
                style.gridColumn = (i / (_rows + 1) + 1).ToString();
                style.gridRow    = (i % (_rows + 1) + 1).ToString();
            }

            var scroller = Grid(columns.Skip(1).ToArray()).Class("tss-gridpicker-cells").AlignItemsCenter().Gap(2.px()).Children(cells);

            _stack.Add(Grid(new[] { columns[0], CellsTrack(columns) }, rows.Concat(new[] { 14.px() }).ToArray())
               .Class("tss-gridpicker-grid").AlignItemsCenter()
               .WS().PT(16).PB(0).Gap(2.px()).FlowColumn().Children(titles.Concat(new IComponent[] { scroller }).ToArray()));
        }

        // The cells' share of the width: what their fr columns add up to, or their own width when those are fixed
        private UnitSize CellsTrack(UnitSize[] columns)
        {
            var shares = 0.0;

            for (var i = 1; i <= _columns && i < columns.Length; i++)
            {
                var size = columns[i].ToString();

                if (size.EndsWith("1fr)")) shares += 1;
                else if (size.EndsWith("fr") && double.TryParse(size.Substring(0, size.Length - 2), out var share)) shares += share;
            }

            return new UnitSize(shares > 0 ? $"minmax(0, {shares.ToString(CultureInfo.InvariantCulture)}fr)" : "minmax(0, max-content)");
        }

        /// <summary>
        /// Gets the current state of the grid picker.
        /// </summary>
        /// <returns>A 2D array representing the states.</returns>
        public int[][] GetState()
        {
            return _states.Select(t => t.ToArray()).ToArray();
        }

        /// <summary>
        /// Sets the current state of the grid picker.
        /// </summary>
        /// <param name="state">A 2D array representing the new states.</param>
        /// <returns>The current instance of the type.</returns>
        public GridPicker SetState(int[][] state)
        {
            ShowState(state);
            _field?.RaiseChanged();
            return this;
        }

        private void ShowState(int[][] state)
        {
            _states = state;
            UpdateAll();
            if (_hoverColumn >= 0) HoverState(_hoverColumn, _hoverRow);
        }

        private bool _isEnabled = true;

        /// <summary>
        /// Gets or sets a value indicating whether the component is interactive (enabled).
        /// </summary>
        public bool IsEnabled
        {
            get => _isEnabled;
            set
            {
                _isEnabled = value;

                _stack.Render().UpdateClassIf(!value, "tss-disabled");
                _stack.Render().setAttribute("role", "group");

                if (value) _stack.Render().removeAttribute("aria-disabled");
                else _stack.Render().setAttribute("aria-disabled", "true");

                // On the element rather than Button.IsEnabled, which stays the formatter's to set for a single cell
                foreach (var row in _buttons)
                {
                    foreach (var button in row) button.Render().As<HTMLButtonElement>().disabled = !value;
                }
            }
        }

        /// <summary>
        /// Disables the picker: its states can be read but not changed. <see cref="SetState"/> still works.
        /// </summary>
        public GridPicker Disabled(bool value = true)
        {
            IsEnabled = !value;
            return this;
        }

        private FieldValidation _field;

        private FieldValidation Field => _field ?? (_field = new FieldValidation(_stack.Render(), new HTMLElement[] { _stack.Render() }));

        /// <summary>
        /// Gets or sets the validation error message displayed beneath the component.
        /// </summary>
        public string Error
        {
            get => Field.Error;
            set => Field.Error = value;
        }

        /// <summary>
        /// Gets or sets a value indicating whether the component is currently in an invalid state.
        /// </summary>
        public bool IsInvalid
        {
            get => Field.IsInvalid;
            set => Field.IsInvalid = value;
        }

        /// <summary>
        /// Attaches a handler to the component's value-changed event. This is what validation listens to.
        /// </summary>
        public void Attach(ComponentEventHandler<GridPicker> handler) => Field.Attach(() => handler(this));

        private void RaiseOnChange(Event ev)
        {
            _observable.Value = SnapshotState();
            Changed?.Invoke(this, ev);
            _field?.RaiseChanged();
        }

        private int[][] SnapshotState() => _states?.Select(r => r?.ToArray() ?? new int[0]).ToArray() ?? new int[0][];

        /// <summary>
        /// Returns an observable that tracks the grid's state as a snapshot. Subscribers receive a
        /// freshly-allocated 2D array on every change (no aliasing with the internal state).
        /// </summary>
        public IObservable<int[][]> AsObservable() => _observable;

        /// <summary>
        /// Programmatically replaces the grid's state as part of a two-way binding.
        /// </summary>
        public void SetBoundValue(int[][] value)
        {
            if (value == null) return;
            ShowState(value);
            _observable.Value = SnapshotState();
            _field?.RaiseBound();
        }

        /// <summary>
        /// Adds a change event handler to the grid picker.
        /// </summary>
        /// <param name="onChange">The event handler.</param>
        /// <returns>The current instance of the type.</returns>
        public GridPicker OnChange(ComponentEventHandler<GridPicker, Event> onChange)
        {
            Changed += onChange;
            return this;
        }

        private void NextState(int column, int row, bool skipEvent = false)
        {
            var current  = _states[row][column];
            var newIndex = (current + 1) % _stateCount;
            _states[row][column] = newIndex;

            UpdateSingle(column, row, skipEvent);
        }

        private void UpdateSingle(int column, int row, bool skipEvent = false)
        {
            if (_draggingColumnMin <= column && _draggingColumnMax >= column && _draggingRowMin <= row && _draggingRowMax >= row)
            {
                _formatState(_buttons[row][column], _draggingState, _states[row][column]);
            }
            else
            {
                _formatState(_buttons[row][column], _states[row][column], -1);
            }


            if (!IsDragging && !skipEvent)
            {
                RaiseOnChange(null);
            }
        }

        private void HoverState(int column, int row)
        {
            var current  = _states[row][column];
            var newIndex = (current + 1) % _stateCount;

            if (_draggingColumnMin <= column && _draggingColumnMax >= column && _draggingRowMin <= row && _draggingRowMax >= row)
            {
                _formatState(_buttons[row][column], _draggingState, _states[row][column]);
            }
            else
            {
                _formatState(_buttons[row][column], newIndex, _states[row][column]);
            }
        }

        private void ApplyDrag()
        {
            for (var row = _draggingRowMin; row <= _draggingRowMax; row++)
            {
                var sr = _states[row];

                for (var column = _draggingColumnMin; column <= _draggingColumnMax; column++)
                {
                    sr[column] = _draggingState;
                }
            }
        }


        private void UpdateAll()
        {
            for (var row = 0; row < _rows; row++)
            {
                var br = _buttons[row];
                var sr = _states[row];

                for (var column = 0; column < _columns; column++)
                {
                    if (IsDragging && _draggingColumnMin <= column && _draggingColumnMax >= column && _draggingRowMin <= row && _draggingRowMax >= row)
                    {
                        _formatState(br[column], _draggingState, sr[column]);
                    }
                    else
                    {
                        _formatState(br[column], sr[column], -1);
                    }
                }
            }
        }

        private static GridPicker _dragSource;

        private static int _draggingColumnStart = -1;
        private static int _draggingRowStart    = -1;
        private static int _draggingColumnEnd   = -1;
        private static int _draggingRowEnd      = -1;
        private static int _draggingColumnMin   = -1;
        private static int _draggingRowMin      = -1;
        private static int _draggingColumnMax   = -1;
        private static int _draggingRowMax      = -1;
        private static int _draggingState       = -1;
        private        int _hoverColumn         = -1;
        private        int _hoverRow            = -1;

        private void ConfigureButton(Button component, int column, int row)
        {
            var element = component.Render();
            element.draggable        = true;
            element.style.userSelect = "none";

            element.onmouseenter += (e) =>
            {
                // A tap enters the cell too, and nothing leaves it: what it shows has to be its state, not the next one
                if (window.matchMedia("(hover: none)").matches) return;

                _hoverColumn = column;
                _hoverRow    = row;
                HoverState(column, row);
            };

            element.onmouseleave += (e) =>
            {
                _hoverColumn = -1;
                _hoverRow    = -1;
                UpdateSingle(column, row, skipEvent: true);
            };

            element.ondragstart += (e) =>
            {
                NextState(column, row, skipEvent: true);

                _dragSource = this;

                _draggingColumnStart = column;
                _draggingRowStart    = row;
                _draggingColumnEnd   = column;
                _draggingRowEnd      = row;
                _draggingColumnMin   = column;
                _draggingRowMin      = row;
                _draggingColumnMax   = column;
                _draggingRowMax      = row;
                _draggingState       = _states[row][column];

                UpdateAll();

                e.As<DragEvent>().dataTransfer.effectAllowed = "move";
                var nothing = DIV();
                e.As<DragEvent>().dataTransfer.setDragImage(nothing, 0, 0);
            };

            element.ondragend += (e) =>
            {
                TryEndDrag();
            };

            element.ondragover += (e) =>
            {
                if (_dragSource == this)
                {
                    StopEvent(e); //Need to stop the event to make this a drop target
                    e.As<DragEvent>().dataTransfer.dropEffect = "move";
                }
            };

            element.ondragenter += (e) =>
            {
                if (_dragSource == this)
                {
                    if (_draggingColumnStart >= 0)
                    {
                        StopEvent(e); //Need to stop the event to make this a drop target

                        _draggingColumnEnd = column;
                        _draggingRowEnd    = row;
                        _draggingColumnMin = Math.Min(_draggingColumnStart, _draggingColumnEnd);
                        _draggingRowMin    = Math.Min(_draggingRowStart,    _draggingRowEnd);
                        _draggingColumnMax = Math.Max(_draggingColumnStart, _draggingColumnEnd);
                        _draggingRowMax    = Math.Max(_draggingRowStart,    _draggingRowEnd);

                        UpdateAll();
                    }
                }
            };

            element.ondrop += (e) =>
            {
                TryEndDrag();
            };
        }

        private void TryEndDrag()
        {
            if (_dragSource == this)
            {
                ApplyDrag();

                _dragSource = null;

                _draggingState       = -1;
                _draggingColumnStart = -1;
                _draggingRowStart    = -1;
                _draggingColumnEnd   = -1;
                _draggingRowEnd      = -1;
                _draggingColumnMin   = -1;
                _draggingRowMin      = -1;
                _draggingColumnMax   = -1;
                _draggingRowMax      = -1;

                UpdateAll();

                RaiseOnChange(null);
            }
        }

        /// <summary>
        /// Renders the grid picker.
        /// </summary>
        /// <returns>The rendered HTMLElement.</returns>
        public HTMLElement Render()
        {
            return _stack.Render();
        }
    }
}