using System;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A vertical split view component.
    /// </summary>
    [Transpose.Name("tss.SplitView")]
    public class SplitView : IComponent, ISpecialCaseStyling
    {
        private readonly HTMLElement _splitContainer;
        private readonly string      _splitterSize;
        private readonly Raw         _leftComponent;
        private readonly Raw         _splitterComponent;
        private readonly Raw         _rightComponent;
        private          bool        _resizable;
        private          bool        _hooked;
        private          Action<int> _onResizeEnd;

        /// <summary>
        /// Gets the HTMLElement that should receive styling. Exposing the root as the
        /// styling container (via <see cref="ISpecialCaseStyling"/>) lets sizing helpers
        /// like .S() / .Grow() write directly onto the split view instead of an extra
        /// wrapper when it is placed inside a Stack or Grid.
        /// </summary>
        public HTMLElement StylingContainer => _splitContainer;

        /// <summary>
        /// Gets whether a sizing helper applied to this component should tag it so a wrapper-building container hoists the style onto the wrapper.
        /// </summary>
        public bool PropagateStylesToWrapper => true;

        /// <summary>
        /// Initializes a new instance of the <see cref="SplitView"/> class.
        /// </summary>
        /// <param name="splitterSize">The size of the splitter.</param>
        public SplitView(UnitSize splitterSize = null)
        {
            _splitterSize = (splitterSize is object && splitterSize.Unit != Unit.Auto && splitterSize.Unit != Unit.Inherit)
                ? splitterSize.ToString()
                : "8px";
            _leftComponent = Raw(Div(Att()));
            var splitter = Div(Att("tss-splitter tss-no-splitter"));
            splitter.draggable        = false;
            splitter.setAttribute("aria-hidden", "true"); //Only a divider until it can be dragged
            _splitterComponent        = Raw(splitter);
            _rightComponent           = Raw(Div(Att()));
            _splitterComponent.Width  = _splitterSize;
            _leftComponent.Height     = "100%";
            _splitterComponent.Height = "100%";
            _rightComponent.Height    = "100%";

            _leftComponent.Width  = "10px";
            _rightComponent.Width = "10px";

            _leftComponent.FlexGrow  = "1";
            _rightComponent.FlexGrow = "1";

            _splitContainer = Div(Att("tss-splitview tss-splitview-vertical"), _leftComponent.Render(), _splitterComponent.Render(), _rightComponent.Render());
        }

        /// <summary>
        /// Sets the split view to be resizable.
        /// </summary>
        /// <param name="onResizeEnd">An optional action to perform when resizing ends.</param>
        /// <returns>The current instance.</returns>
        public SplitView Resizable(Action<int> onResizeEnd = null, string backgroundColor = null)
        {
            _resizable   = true;
            _onResizeEnd = onResizeEnd;
            _splitterComponent.RemoveClass("tss-no-splitter");
            _splitterComponent.Width = _splitterSize;
            
            if (backgroundColor != null)
            {
                _splitterComponent.Render().style.backgroundColor = backgroundColor;
            }

            var splitter = _splitterComponent.Render();
            splitter.tabIndex = 0;
            splitter.removeAttribute("aria-hidden");

            // Once, however often it is made resizable: a second set of listeners would report every resize twice
            if (!_hooked)
            {
                _hooked = true;
                HookDragEvents(_splitterComponent);
                SplitterKeys.Hook(splitter, _splitContainer, stacked: false, paneIsAfter: () => _splitContainer.classList.contains("tss-split-right"),
                    before: _leftComponent.Render(), after: _rightComponent.Render(), onResizeEnd: size => _onResizeEnd?.Invoke(size));
            }
            return this;
        }

        private void HookDragEvents(IComponent dragArea)
        {
            // Use the unified pointer-based pan gesture so the splitter is draggable with mouse, touch and pen.
            // (Previously only mouse events were wired, so resizing did not work on touch screens.)
            double      width          = 0;
            DOMRect     rect           = null;
            HTMLElement current        = null;
            bool        currentIsRight = false;

            dragArea.OnPan(g =>
            {
                if (g.Phase == GesturePhase.Start)
                {
                    if (_splitContainer.classList.contains("tss-split-right"))
                    {
                        current        = _rightComponent.Render();
                        currentIsRight = true;
                    }
                    else
                    {
                        current        = _leftComponent.Render();
                        currentIsRight = false;
                    }
                    rect = _splitContainer.getBoundingClientRect().As<DOMRect>();
                }

                if (rect == null || current == null) return;

                double raw = currentIsRight ? (rect.right - g.X) : (g.X - rect.left);
                width                    = Math.Min(rect.width - 16, Math.Max(16, raw));
                current.style.width      = width + "px";
                current.style.flexGrow   = "0";
                current.style.flexShrink = "1";

                if (g.Phase == GesturePhase.End)
                {
                    // Report what the pane really ended up at: the pane's own min/max width and flex-shrink
                    // can make it differ from the pointer-derived value written above.
                    _onResizeEnd?.Invoke((int)Math.Round(current.getBoundingClientRect().As<DOMRect>().width));
                    rect = null;
                }
            });
        }

        /// <summary>
        /// Sets the left component.
        /// </summary>
        /// <param name="component">The component.</param>
        /// <param name="background">The background color.</param>
        /// <returns>The current instance.</returns>
        public SplitView Left(IComponent component, string background = "")
        {
            _leftComponent.Content(component);

            if (!string.IsNullOrEmpty(background))
            {
                _leftComponent.Background = background;
            }

            return this;
        }

        /// <summary>
        /// Sets the right component.
        /// </summary>
        /// <param name="component">The component.</param>
        /// <param name="background">The background color.</param>
        /// <returns>The current instance.</returns>
        public SplitView Right(IComponent component, string background = "")
        {
            _rightComponent.Content(component);

            if (!string.IsNullOrEmpty(background))
            {
                _rightComponent.Background = background;
            }

            return this;
        }

        /// <summary>
        /// Casts a shadow from the smaller pane over the other one. It needs <c>LeftIsSmaller</c> or <c>RightIsSmaller</c>.
        /// </summary>
        /// <returns>The current instance.</returns>
        public SplitView PanelStyle()
        {
            _splitContainer.classList.add("tss-splitview-panel-style");
            return this;
        }

        /// <summary>
        /// Sets the split view to be not resizable.
        /// </summary>
        /// <returns>The current instance.</returns>
        public SplitView NotResizable()
        {
            _splitterComponent.Class("tss-no-splitter");
            _splitterComponent.Render().removeAttribute("tabindex");
            _splitterComponent.Render().setAttribute("aria-hidden", "true");
            _splitterComponent.Width = "";
            return this;
        }

        /// <summary>
        /// Shares the width equally between the two panes, undoing <c>LeftIsSmaller</c>, <c>RightIsSmaller</c> and any drag of
        /// the splitter.
        /// </summary>
        /// <returns>The current instance.</returns>
        public SplitView SplitInMiddle()
        {
            Reset(_leftComponent);
            Reset(_rightComponent);
            _splitContainer.classList.remove("tss-split-left");
            _splitContainer.classList.remove("tss-split-right");
            return this;
        }

        // Half of the space, as in the constructor: this also takes away what LeftIsSmaller and the like, or a drag, left on it.
        private static void Reset(Raw pane)
        {
            pane.Width      = "10px";
            pane.MinWidth   = "";
            pane.MaxWidth   = "";
            pane.FlexGrow   = "1";
            pane.FlexShrink = "";
        }

        /// <summary>
        /// Closes the split view.
        /// </summary>
        /// <returns>The current instance.</returns>
        public SplitView Close()
        {
            if (_splitContainer.classList.contains("tss-split-left"))
            {
                _leftComponent.Collapse();
            }
            else if (_splitContainer.classList.contains("tss-split-right"))
            {
                _rightComponent.Collapse();
            }
            else
            {
                throw new Exception("Only valid for left or right splits");
            }

            return this;
        }

        /// <summary>
        /// Opens the split view.
        /// </summary>
        /// <returns>The current instance.</returns>
        public SplitView Open()
        {
            if (_splitContainer.classList.contains("tss-split-left"))
            {
                _leftComponent.Show();
            }
            else if (_splitContainer.classList.contains("tss-split-right"))
            {
                _rightComponent.Show();
            }
            else
            {
                throw new Exception("Only valid for left or right splits");
            }

            return this;
        }

        /// <summary>
        /// Sets the left component to be smaller.
        /// </summary>
        /// <param name="leftSize">The left size.</param>
        /// <param name="maxLeftSize">The maximum left size.</param>
        /// <param name="minLeftSize">The minimum left size.</param>
        /// <returns>The current instance.</returns>
        public SplitView LeftIsSmaller(UnitSize leftSize, UnitSize maxLeftSize = null, UnitSize minLeftSize = null)
        {
            _leftComponent.Width      = leftSize.ToString();
            _leftComponent.MinWidth   = minLeftSize?.ToString() ?? "";
            _leftComponent.MaxWidth   = maxLeftSize?.ToString() ?? "";
            _leftComponent.FlexGrow   = "";
            _leftComponent.FlexShrink = "";

            bool fullLeft = _leftComponent.Width == "100%";
            _rightComponent.Width      = fullLeft ? "0px" :"1px";
            _rightComponent.FlexGrow   = fullLeft ? "0" : "1";
            _rightComponent.MaxWidth   = "";
            _rightComponent.FlexShrink = "";
            _splitContainer.classList.add("tss-split-left");
            _splitContainer.classList.remove("tss-split-right");

            return this;
        }

        /// <summary>
        /// Sets the right component to be smaller.
        /// </summary>
        /// <param name="rightSize">The right size.</param>
        /// <param name="maxRightSize">The maximum right size.</param>
        /// <param name="minRightSize">The minimum right size.</param>
        /// <returns>The current instance.</returns>
        public SplitView RightIsSmaller(UnitSize rightSize, UnitSize maxRightSize = null, UnitSize minRightSize = null)
        {
            _rightComponent.Width      = rightSize.ToString();
            _rightComponent.MinWidth   = minRightSize?.ToString() ?? "";
            _rightComponent.MaxWidth   = maxRightSize?.ToString() ?? "";
            _rightComponent.FlexGrow   = "";
            _rightComponent.FlexShrink = "";

            bool fullRight = _rightComponent.Width == "100%";
            
            _leftComponent.Width      = fullRight ? "0px" : "1px";
            _leftComponent.FlexGrow   = fullRight ? "0" : "1";
            _leftComponent.MaxWidth   = "";
            _leftComponent.FlexShrink = "";
            _splitContainer.classList.add("tss-split-right");
            _splitContainer.classList.remove("tss-split-left");
            return this;
        }

        /// <summary>
        /// Renders the component.
        /// </summary>
        /// <returns>The rendered HTML element.</returns>
        public HTMLElement Render()
        {
            return _splitContainer;
        }
    }
}
