using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A VirtualizedList component that renders only the visible portion of a large list to improve performance.
    /// </summary>
    [Transpose.Name("tss.VirtualizedList")]
    public class VirtualizedList : IComponent
    {
        private const int PagesToVirtualize    = 5;
        private const int InitialPagesToCreate = 2;

        private readonly ListPageCache<IComponent> _listPageCache;
        private readonly int                       _pagesToVirtualizeUpperBoundary;
        private readonly int                       _pagesToVirtualizeLowerBoundary;
        private readonly string                    _componentHeightInPercentage;
        private readonly string                    _componentWidthInPercentage;
        private readonly HTMLElement               _innerElement;
        private readonly HTMLDivElement            _basicListContainer;
        private readonly HTMLDivElement            _topSpacingDiv;
        private readonly HTMLDivElement            _bottomSpacingDiv;

        private bool             _scrollEventAttached;
        private Func<IComponent> _emptyListMessageGenerator;
        private HTMLElement      _emptyListMessage;
        private int              _currentPage;
        private UnitSize         _componentHeight;
        private UnitSize         _pageHeight;

        /// <summary>
        /// Initializes a new instance of the VirtualizedList class.
        /// </summary>
        /// <param name="rowsPerPage">The number of rows per virtual page.</param>
        /// <param name="columnsPerRow">The number of columns per row.</param>
        public VirtualizedList(int rowsPerPage = 4, int columnsPerRow = 4)
        {
            if (rowsPerPage <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(rowsPerPage));
            }

            if (columnsPerRow <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(columnsPerRow));
            }

            _listPageCache = new ListPageCache<IComponent>(rowsPerPage, columnsPerRow, CreatePageHtmlElement, CreateComponentContainerHtmlElement);

            _pagesToVirtualizeUpperBoundary = (int)Floor((double)PagesToVirtualize   / 2);
            _pagesToVirtualizeLowerBoundary = (int)Ceiling((double)PagesToVirtualize / 2);

            _componentHeightInPercentage = GetComponentSize(rowsPerPage);
            _componentWidthInPercentage  = GetComponentSize(columnsPerRow);

            _innerElement       = CreateInnerElementHtmlDivElement();
            _basicListContainer = CreateBasicListContainerHtmlDivElement();
            _topSpacingDiv      = CreateTopSpacingHtmlDivElement();
            _bottomSpacingDiv   = CreateBottomSpacingHtmlDivElement();

            ScrollTabStop.Watch(_basicListContainer);
            _innerElement.appendChild(_basicListContainer);
            AppendChildrenToBasicListContainerHtmlDivElement(_topSpacingDiv, _bottomSpacingDiv);
        }

        /// <summary>
        /// Sets a message to display when the list is empty.
        /// </summary>
        /// <param name="emptyListMessageGenerator">A function that returns the empty list message component.</param>
        /// <returns>The current instance of the type.</returns>
        public VirtualizedList WithEmptyMessage(Func<IComponent> emptyListMessageGenerator)
        {
            _emptyListMessageGenerator = emptyListMessageGenerator ?? throw new ArgumentNullException(nameof(emptyListMessageGenerator));

            return this;
        }

        /// <summary>
        /// Replaces the list's items with the given ones and scrolls back to the top. An empty sequence
        /// clears the list and shows the empty message, when one is configured.
        /// </summary>
        /// <param name="listItems">The whole dataset; only the visible pages are rendered.</param>
        /// <returns>The current instance of the type.</returns>
        public VirtualizedList WithListItems(IEnumerable<IComponent> listItems)
        {
            if (listItems == null)
            {
                throw new ArgumentNullException(nameof(listItems));
            }

            _listPageCache.Clear();
            _listPageCache.AddComponents(listItems);

            RemoveRenderedPages();
            _emptyListMessage?.remove();
            _emptyListMessage             = null;
            _basicListContainer.scrollTop = 0;
            _currentPage                  = 0;

            // A list with no items in it holds a message, which is not a list item.
            if (_listPageCache.HasComponents) _basicListContainer.setAttribute("role", "list");
            else                              _basicListContainer.removeAttribute("role");

            if (!_listPageCache.HasComponents)
            {
                SetTopSpacingDivHeight(0.px());
                SetBottomSpacingDivHeight(0.px());

                if (_emptyListMessageGenerator != null)
                {
                    _emptyListMessage = _emptyListMessageGenerator().Render();
                    _basicListContainer.appendChild(_emptyListMessage);
                }

                return this;
            }

            //The page height is measured from the first rendered item; until then the spacers cannot be sized.
            if (_pageHeight is object)
            {
                RebuildRenderedPages(0);
            }
            else
            {
                CreatePagesDownwards(GetInitialPages());
                AttachOnLastComponentMountedEvent();
            }

            if (!_scrollEventAttached)
            {
                AttachBasicListContainerOnScrollEvent();
                _scrollEventAttached = true;
            }

            return this;
        }

        /// <summary>
        /// Renders the virtualized list.
        /// </summary>
        /// <returns>The rendered HTMLElement.</returns>
        public HTMLElement Render() => _innerElement;

        private static string GetComponentSize(int itemsCount) => (100 / itemsCount).percent().ToString();

        private static HTMLDivElement CreateInnerElementHtmlDivElement() => Div(Att("tss-virtualizedlist"));

        private static HTMLDivElement CreateSpacingHtmlDivElement(string className) => Div(Att(className));

        private static void SetHtmlElementHeight(HTMLElement htmlElement, UnitSize height)
        {
            htmlElement.SetStyle(cssStyleDeclaration =>
            {
                cssStyleDeclaration.height = height.ToString();
            });
        }

        private static void CreatePage(HTMLElement page, Action<HTMLElement> renderingAction) => renderingAction(page);

        private HTMLDivElement CreateBasicListContainerHtmlDivElement() => Div(Att("tss-basiclist").WithRole("list"));

        private void AppendChildrenToBasicListContainerHtmlDivElement(params HTMLElement[] htmlElements)
        {
            _basicListContainer.AppendChildren(htmlElements);
        }

        private HTMLDivElement CreateTopSpacingHtmlDivElement()
        {
            return CreateSpacingHtmlDivElement("tss-basiclist-top-spacing");
        }

        private HTMLDivElement CreateBottomSpacingHtmlDivElement()
        {
            return CreateSpacingHtmlDivElement("tss-basiclist-bottom-spacing");
        }

        private void SetBasicListContainerHeight() => SetHtmlElementHeight(_basicListContainer, _pageHeight);

        private void SetTopSpacingDivHeight(UnitSize height) => SetHtmlElementHeight(_topSpacingDiv, height);

        private void SetBottomSpacingDivHeight(UnitSize height)
        {
            SetHtmlElementHeight(_bottomSpacingDiv, height);
        }

        private IEnumerable<HTMLElement> GetInitialPages()
        {
            return RetrievePagesFromCache(Enumerable.Range(1, InitialPagesToCreate));
        }

        private IEnumerable<HTMLElement> RetrievePagesFromCache(IEnumerable<int> rangeOfPageNumbersToRetrieve)
        {
            return _listPageCache.RetrievePagesFromCache(rangeOfPageNumbersToRetrieve);
        }

        private HTMLElement RetrievePageFromCache(int pageNumberToRetrieve)
        {
            return _listPageCache.RetrievePageFromCache(pageNumberToRetrieve);
        }

        private HTMLElement CreatePageHtmlElement(int pageNumber)
        {
            return Div(
                Att("tss-basiclist-page")
                   .WithRole("presentation")
                   .WithData("tss-basiclist-pagenumber", pageNumber.ToString()));
        }

        private HTMLElement CreateComponentContainerHtmlElement((int key, IComponent component) componentAndKey)
        {
            var (key, component) = componentAndKey;

            var item = Div(
                Att("tss-basiclist-item",
                        styles: cssStyleDeclaration =>
                        {
                            cssStyleDeclaration.height = _componentHeightInPercentage;
                            cssStyleDeclaration.width  = _componentWidthInPercentage;
                        })
                   .WithRole("listitem")
                   .WithData("tss-basiclist-componentnumber", key.ToString()),
                component.Render());

            // Only a window of the items is in the page, so each one says where it stands in the whole list.
            item.setAttribute("aria-posinset", key.ToString());
            item.setAttribute("aria-setsize",  _listPageCache.ComponentsCount.ToString());

            return item;
        }

        private void CreatePagesDownwards(IEnumerable<HTMLElement> pages)
        {
            foreach (var page in pages)
            {
                CreatePageDownwards(page);
            }
        }

        private void CreatePageDownwards(HTMLElement page)
        {
            CreatePage(page, pageToCreate =>
            {
                _basicListContainer.insertBefore(page, _bottomSpacingDiv);
            });
        }

        private NodeListOf<Element> GetRenderedPages()
        {
            return _basicListContainer.getElementsByClassName("tss-basiclist-page");
        }

        private void AttachOnLastComponentMountedEvent()
        {
            var lastComponentMounted =
                (HTMLElement)_basicListContainer.lastElementChild.previousElementSibling.lastChild;

            DomObserver.WhenMounted(lastComponentMounted,
                () => OnLastComponentMounted(lastComponentMounted.clientHeight));
        }

        private void AttachBasicListContainerOnScrollEvent()
        {
            _basicListContainer.addEventListener("scroll", OnBasicListContainerScroll);
        }

        private void OnLastComponentMounted(int lastComponentMountedClientHeight)
        {
            if (lastComponentMountedClientHeight <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(lastComponentMountedClientHeight));
            }

            _componentHeight = lastComponentMountedClientHeight.px();
            _pageHeight      = (_componentHeight.Size * _listPageCache.RowsPerPage).px();

            SetBasicListContainerHeight();
            RebuildRenderedPages(_currentPage);

            // A taller viewport shows more pages than the ones drawn for the old one.
            var viewportHeight = _basicListContainer.clientHeight;

            new ResizeObserver((entries, obs) =>
            {
                if (_basicListContainer.clientHeight <= viewportHeight) return;

                viewportHeight = _basicListContainer.clientHeight;

                if (_listPageCache.HasComponents) RebuildRenderedPages(_currentPage);
            }).observe(_basicListContainer);
        }

        private void OnBasicListContainerScroll(object listener)
        {
            var newPage = (int)Round(_basicListContainer.scrollTop / _pageHeight.Size, MidpointRounding.AwayFromZero);

            if (newPage != _currentPage)
            {
                // Reconcile the whole rendered window around the page nearest the viewport on every
                // change. A per-step add/remove is only valid mid-list with an already-aligned 5-page
                // window; rebuilding handles the boundaries (top/bottom) and multi-page jumps
                // uniformly, and reuses cached page elements so it stays cheap.
                RebuildRenderedPages(newPage);
                _currentPage = newPage;
            }
        }

        private void RemoveRenderedPages()
        {
            var rendered = GetRenderedPages();
            for (var i = (int)rendered.length - 1; i >= 0; i--)
            {
                _basicListContainer.removeChild(rendered[i]);
            }
        }

        private void RebuildRenderedPages(int centerPage)
        {
            // Read before the pages are taken out: a layout without them has less to scroll, and moves the scroll position.
            double viewportHeight = _basicListContainer.clientHeight;

            RemoveRenderedPages();

            var firstPage = Max(1, centerPage - _pagesToVirtualizeLowerBoundary + 1);

            // The list is at least one page tall, and as tall as it was asked to be: the pages the rest of the
            // viewport shows are drawn too, plus one below it.
            var pagesInView = (int)Ceiling(viewportHeight / _pageHeight.Size);
            var lastPage    = Min(_listPageCache.PagesCount, centerPage + Max(_pagesToVirtualizeUpperBoundary, pagesInView + 1));

            for (var pageNumber = firstPage; pageNumber <= lastPage; pageNumber++)
            {
                var page = RetrievePageFromCache(pageNumber);

                if (page != null)
                {
                    _basicListContainer.insertBefore(page, _bottomSpacingDiv);
                }
            }

            SetTopSpacingDivHeight(((firstPage - 1)                       * _pageHeight.Size).px());
            SetBottomSpacingDivHeight(((_listPageCache.PagesCount - lastPage) * _pageHeight.Size).px());
        }
    }
}