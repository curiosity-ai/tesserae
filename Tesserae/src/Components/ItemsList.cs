using System;
using System.Collections.Generic;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;
using Tesserae.Signals;
using Transpose.Signals;

namespace Tesserae
{
    /// <summary>
    /// A simple, non-virtualised vertical list of arbitrary items, used when a <see cref="DetailsList{T}"/> would be
    /// overkill.
    /// </summary>
    [Transpose.Name("tss.ItemsList")]
    public sealed class ItemsList : IComponent, ISpecialCaseStyling
    {
        private readonly Grid                   _grid;
        private readonly Stack                  _stack;
        private readonly HTMLElement            _container;
        private readonly UnitSize               _maxStackItemSize;
        private readonly State<Func<IComponent>> _emptyListMessageGenerator = new State<Func<IComponent>>(null, name: "ItemsList.EmptyMessage");

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public ItemsList(IComponent[] items, params UnitSize[] columns) : this(new ObservableList<IComponent>(initialValues: items ?? new IComponent[0]), columns) { }

        /// <summary>
        /// The items of the list. A change to the list updates the component.
        /// </summary>
        public ObservableList<IComponent> Items { get; }

        /// <summary>
        /// Gets or sets the styling container.
        /// </summary>
        public HTMLElement StylingContainer => _container;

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
                //MinHeight(0) opts out of the min-content floor .tss-grid carries: this grid is the list's scroll viewport, so it has to shrink to whatever height it is given.
                _grid = Grid(columns).NoDefaultMargin().WS().MinHeight(0.px()).MaxHeight(100.percent()).Scroll();
            }

            _container = Div(Att("tss-itemslist"), _grid is object ? _grid.Render() : _stack.Render());

            // Keyed by each item's rendered element: an item that stays in the list keeps its element, which is moved
            // at most, never rebuilt. Only items that join or leave the list touch the DOM.
            var target = _grid is object ? _grid.Render() : _stack.InnerElement;
            this.RestartOnMount();
            KeyedList.Mount(this, target, Rows, element => element, AsItem, "ItemsList");
        }

        private HTMLElement _emptyElement;

        private IReadOnlyList<HTMLElement> Rows()
        {
            var items = Items.Tracked();
            if (items.Count > 0) return items.Select(i => i.Render()).ToArray();

            var emptyMessage = _emptyListMessageGenerator.Value;
            if (emptyMessage is null) return new HTMLElement[0];

            var message = emptyMessage();
            _emptyElement = (_grid is object ? message.GridColumnStretch() : message.WS().HeightStretch()).Render();
            return new[] { _emptyElement };
        }

        private HTMLElement AsItem(HTMLElement element)
        {
            if (_grid is object) return Grid.GetItem(Raw(element), forceAdd: true);
            if (element == _emptyElement) return Stack.GetItem(Raw(element), forceAdd: true);
            return Stack.GetItem(Raw(element).Width(_maxStackItemSize), forceAdd: true);
        }

        /// <summary>
        /// Returns the component configured with the given empty message.
        /// </summary>
        public ItemsList WithEmptyMessage(Func<IComponent> emptyListMessageGenerator)
        {
            _emptyListMessageGenerator.Value = emptyListMessageGenerator ?? throw new ArgumentNullException(nameof(emptyListMessageGenerator));
            return this;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render() => _container;
    }
}
