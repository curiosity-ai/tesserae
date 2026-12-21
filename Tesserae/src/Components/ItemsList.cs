using System;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A simple, non-virtualised vertical list of arbitrary items, used when a <see cref="DetailsList{T}"/> would be
    /// overkill.
    /// </summary>
    [Transpose.Name("tss.ItemsList")]
    public sealed class ItemsList : IComponent, ISpecialCaseStyling
    {
        private          Grid             _grid;
        private          Stack            _stack;
        private readonly UnitSize         _maxStackItemSize;
        private readonly DeferedComponent _defered;
        private          Func<IComponent> _emptyListMessageGenerator;
        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public ItemsList(IComponent[] items, params UnitSize[] columns) : this(new ObservableList<IComponent>(initialValues: items ?? new IComponent[0]), columns) { }

        /// <summary>
        /// The items shown. Adding to or removing from this collection updates the list.
        /// </summary>
        public ObservableList<IComponent> Items { get; }

        /// <summary>
        /// Gets or sets the styling container.
        /// </summary>
        public HTMLElement StylingContainer => _defered.Container;

        /// <summary>
        /// Gets whether a sizing helper applied to this component should tag it so a wrapper-building container hoists the style onto the wrapper.
        /// </summary>
        public bool PropagateStylesToWrapper => true;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public ItemsList(ObservableList<IComponent> items, params UnitSize[] columns)
        {
            Items = items ?? new ObservableList<IComponent>();

            if (columns.Length < 2)
            {
                _stack            = HStack().NoDefaultMargin().Wrap().WS().MaxHeight(100.percent()).Scroll();
                _maxStackItemSize = columns.FirstOrDefault() ?? 100.percent();
            }
            else
            {
                _grid = CreateGrid(columns);
            }

            _emptyListMessageGenerator = null;

            _defered = DeferedComponent.Observe(
                Items,
                observedItems =>
                {
                    if (!observedItems.Any())
                    {
                        if (_emptyListMessageGenerator is object)
                        {
                            if (_grid is object)
                            {
                                return _grid.Children(_emptyListMessageGenerator().GridColumnStretch()).AsTask();
                            }
                            else
                            {
                                return _stack.Children(_emptyListMessageGenerator().WS().HeightStretch()).AsTask();
                            }
                        }
                        else
                        {
                            if (_grid is object)
                            {
                                _grid.Clear();
                                return _grid.AsTask();
                            }
                            else
                            {
                                _stack.Clear();
                                return _stack.AsTask();
                            }
                        }
                    }
                    else
                    {
                        if (_grid is object)
                        {
                            return _grid.Children(observedItems).AsTask();
                        }
                        else
                        {
                            return _stack.Children(observedItems.Select(i => i.Width(_maxStackItemSize)).ToArray()).AsTask();
                        }
                    }
                }
            );

            _defered.Class("tss-itemslist");
        }

        //MinHeight(0) opts out of the min-content floor .tss-grid carries: this grid is the list's scroll viewport, so it has to shrink to whatever height it is given.
        private static Grid CreateGrid(UnitSize[] columns) => Grid(columns).NoDefaultMargin().WS().MinHeight(0.px()).MaxHeight(100.percent()).Scroll();

        /// <summary>
        /// Lets the number of columns follow the width of the list: as many equal columns as fit without one getting narrower
        /// than <paramref name="width"/>. The columns the list was given are the most there will be; a list given one column or
        /// none has no maximum.
        /// </summary>
        public ItemsList MinColumnWidth(UnitSize width)
        {
            if (_grid is null)
            {
                _stack.Clear();
                _stack = null;
                _grid  = CreateGrid(new UnitSize[0]);

                foreach (var item in Items) item.Width(100.percent()); // the stack gave them the width of its one column
            }

            _grid.MinColumnWidth(width);
            _defered.Refresh();
            return this;
        }

        /// <summary>
        /// Returns the component configured with the given empty message.
        /// </summary>
        public ItemsList WithEmptyMessage(Func<IComponent> emptyListMessageGenerator)
        {
            _emptyListMessageGenerator = emptyListMessageGenerator ?? throw new ArgumentNullException(nameof(emptyListMessageGenerator));
            _defered.Refresh();
            return this;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render() => _defered.Render();
    }
}