using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// A list that lazily loads additional items as the user scrolls toward the bottom, suitable for very large or
    /// unbounded result sets. A page that fails to load says so below the rows that are there, with Retry.
    /// </summary>
    [Transpose.Name("tss.InfiniteScrollingList")]
    public sealed class InfiniteScrollingList : IComponent, ISpecialCaseStyling
    {
        private          Grid             _grid;
        private          Stack            _stack;
        private readonly UnitSize         _maxStackItemSize;
        private readonly HTMLDivElement   _container;
        private          Func<IComponent> _emptyListMessageGenerator;
        private          bool             _hasItems;
        private          bool             _isLoading;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public InfiniteScrollingList(Func<IComponent[]>       getNextItemPage, params UnitSize[]  columns) : this(new IComponent[0], () => Task.FromResult<IComponent[]>(getNextItemPage()), columns) { }
        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public InfiniteScrollingList(IComponent[]             items,           Func<IComponent[]> getNextItemPage, params UnitSize[] columns) : this(items, () => Task.FromResult<IComponent[]>(getNextItemPage()), columns) { }
        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public InfiniteScrollingList(Func<Task<IComponent[]>> getNextItemPage, params UnitSize[]  columns) : this(new IComponent[0], getNextItemPage, columns) { }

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
        public InfiniteScrollingList(IComponent[] items, Func<Task<IComponent[]>> getNextItemPage, params UnitSize[] columns)
        {
            _container = Div(Att("tss-basiclist tss-infinitescrollinglist"));

            if (columns.Length < 2)
            {
                _stack            = HStack().Wrap().WS().MaxHeight(100.percent()).Scroll();
                _maxStackItemSize = columns.FirstOrDefault() ?? 100.percent();
            }
            else
            {
                _grid = CreateGrid(columns);
            }
            AddItems(items);

            if (getNextItemPage is object)
            {
                _isLoading = true;

                var vs = VisibilitySensor(v =>
                {
                    Task.Run<Task>(async () =>
                    {
                        IComponent[] nextPageItems;

                        try
                        {
                            nextPageItems = await getNextItemPage();
                        }
                        catch (Exception e)
                        {
                            console.error("InfiniteScrollingList: the next page could not be loaded: " + e.Message);
                            Remove(v);
                            AddRetry(v);
                            return;
                        }

                        Remove(v);

                        if (nextPageItems is object && nextPageItems.Any())
                        {
                            AddItems(nextPageItems);
                            v.Reset();
                            AddSensor(v);
                        }
                        else
                        {
                            _isLoading = false;
                            ShowEmptyMessageIfEmpty();
                        }
                    }).FireAndForget();

                }, message: Spinner("Loading...".t()));

                AddSensor(vs);
            }
        }

        //MinHeight(0) opts out of the min-content floor .tss-grid carries: this grid is the list's scroll viewport, so it has to shrink to whatever height it is given.
        private static Grid CreateGrid(UnitSize[] columns) => Grid(columns).WS().MinHeight(0.px()).MaxHeight(100.percent()).GridColumnStretch().Scroll();

        /// <summary>
        /// Lets the number of columns follow the width of the list: as many equal columns as fit without one getting narrower
        /// than <paramref name="width"/>. The columns the list was given are the most there will be; a list given one column or
        /// none has no maximum.
        /// </summary>
        public InfiniteScrollingList MinColumnWidth(UnitSize width)
        {
            if (_grid is null)
            {
                var from     = _stack.Render();
                var isInPage = from.parentElement == _container;

                _grid = CreateGrid(new UnitSize[0]);

                var to = _grid.Render();

                while (from.firstChild is object)
                {
                    var item = from.firstChild.As<HTMLElement>();

                    // The stack gave the items the width of its one column; the sensor that asks for the next page has its own.
                    if (!item.classList.contains("tss-visibility-sensor")) item.style.width = "100%";
                    to.appendChild(item);
                }

                if (isInPage) _container.replaceChild(to, from);
                _stack = null;
            }

            _grid.MinColumnWidth(width);
            return this;
        }

        private void AddItems(IComponent[] items)
        {
            foreach (var item in items ?? new IComponent[0])
            {
                _hasItems = true;

                if (_grid is object) _grid.Add(item);
                else                 _stack.Add(item.W(_maxStackItemSize));
            }
        }

        // Only once nothing more is coming: until the first page has answered, an empty list is a loading one.
        private void ShowEmptyMessageIfEmpty()
        {
            if (_hasItems || _isLoading || _emptyListMessageGenerator is null) return;

            if (_grid is object) _grid.Children(_emptyListMessageGenerator().GridColumnStretch());
            else                 _stack.Children(_emptyListMessageGenerator().WS().HeightStretch());
        }

        // In the place of the spinner, below the rows that are there.
        private void AddRetry(VisibilitySensor sensor)
        {
            IComponent row = null;

            row = LoadFailedRow.Create("Could not load".t(), () =>
            {
                Remove(row);
                sensor.Reset();
                AddSensor(sensor);
            });

            if (_grid is object) _grid.Add(row.GridColumnStretch());
            else                 _stack.Add(row.WS());
        }

        private void Remove(IComponent item)
        {
            if (_grid is object) _grid.Remove(item);
            else                 _stack.Remove(item);
        }

        private void AddSensor(IComponent sensor)
        {
            if (_grid is object) _grid.Add(sensor);
            else                 _stack.Add(sensor);
        }

        /// <summary>
        /// Returns the component configured with the given empty message.
        /// </summary>
        public InfiniteScrollingList WithEmptyMessage(Func<IComponent> emptyListMessageGenerator)
        {
            _emptyListMessageGenerator = emptyListMessageGenerator ?? throw new ArgumentNullException(nameof(emptyListMessageGenerator));
            ShowEmptyMessageIfEmpty();
            return this;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render()
        {
            if (_grid is object)
            {
                _container.appendChild(_grid.Render());
            }
            else
            {
                _container.appendChild(_stack.Render());
            }
            return _container;
        }
    }
}