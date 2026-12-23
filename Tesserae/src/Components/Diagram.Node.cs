using System;
using System.Threading.Tasks;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    public partial class Diagram
    {
        /// <summary>
        /// A single node within a <see cref="Diagram"/>, rendered as a pill with an optional icon (or image) and text.
        /// Supports the button-like tonal styles (default, primary, secondary, success, danger), arbitrary
        /// foreground/background colors, dragging, and click / context-menu events. Icon-only nodes render as circles.
        /// </summary>
        [Transpose.Name("tss.DiagramNode")]
        public class Node : Shape, IHasBackgroundColor, IHasForegroundColor
        {
            private static readonly string[] _styleClasses = new[] { "tss-diagram-node-default", "tss-diagram-node-primary", "tss-diagram-node-secondary", "tss-diagram-node-success", "tss-diagram-node-danger", "tss-diagram-node-warning" };

            private readonly HTMLElement     _element;
            private readonly HTMLSpanElement _textSpan;
            private          HTMLElement     _iconElement;
            private          string          _tone = "default";

            /// <summary>
            /// Initializes a new instance of this class.
            /// </summary>
            public Node(string text = "")
            {
                _textSpan = Span(Att("tss-diagram-node-text", text: text));
                _element  = Div(Att("tss-diagram-shape tss-diagram-node tss-diagram-node-default"), _textSpan);

                MoveTo(0, 0);
            }

            /// <summary>
            /// Gets or sets the CSS background of the node.
            /// </summary>
            public string Background
            {
                get => _element.style.background;
                set => _element.style.background = value;
            }

            /// <summary>
            /// Gets or sets the CSS color (foreground) of the node.
            /// </summary>
            public string Foreground
            {
                get => _element.style.color;
                set => _element.style.color = value;
            }

            /// <summary>
            /// Gets or sets the node text.
            /// </summary>
            public string Text
            {
                get => _textSpan.innerText;
                set
                {
                    _textSpan.innerText = value;
                    UpdateIconOnlyState();
                    Resized();
                }
            }

            /// <inheritdoc />
            public override string Title => _textSpan.innerText;

            /// <summary>
            /// Says where the work the shape stands for is, with an icon on its corner. The edges between two shapes that have
            /// one show progress: solid behind what is done, moving into what runs, dashed ahead of what has not begun. Call it
            /// again as the work goes on. Null takes it away.
            /// </summary>
            public Node Status(WorkStatus? status)
            {
                SetState(status);
                return this;
            }

            /// <summary>
            /// Renders the component's root HTML element.
            /// </summary>
            public override HTMLElement Render() => _element;

            internal override bool IsBuilt => true;

            internal override bool NeedsMeasuring => !HasSize;

            internal override void ComputeSize()
            {
                MeasuredWidth  = _element.offsetWidth;
                MeasuredHeight = _element.offsetHeight;
                HasSize        = MeasuredWidth > 0;
            }

            /// <summary>
            /// Sets the text of the node.
            /// </summary>
            public Node SetText(string text)
            {
                Text = text;
                return this;
            }

            /// <summary>
            /// Sets the icon of the node.
            /// </summary>
            public Node SetIcon(UIcons icon, string color = "", TextSize size = TextSize.Small, UIconsWeight weight = UIconsWeight.Regular)
            {
                var i = I(Att($"tss-diagram-node-icon {Tesserae.Icon.Transform(icon, weight)} {size}"));

                if (!string.IsNullOrEmpty(color))
                {
                    i.style.color = color;
                }

                ReplaceIcon(i);
                return this;
            }

            /// <summary>
            /// Sets the icon of the node from an emoji glyph.
            /// </summary>
            public Node SetIcon(Emoji icon, TextSize size = TextSize.Small)
            {
                ReplaceIcon(I(Att($"tss-diagram-node-icon ec {icon.ToCssClass()} {size}")));
                return this;
            }

            /// <summary>
            /// Sets an image (rendered as a small rounded icon) on the node.
            /// </summary>
            public Node SetImage(string source)
            {
                ReplaceIcon(Image(Att("tss-diagram-node-image", src: source)));
                return this;
            }

            /// <summary>
            /// Removes the node's icon or image.
            /// </summary>
            public Node ClearIcon()
            {
                if (_iconElement is object)
                {
                    _iconElement.remove();
                    _iconElement = null;
                    UpdateIconOnlyState();
                    Resized();
                }
                return this;
            }

            /// <summary>
            /// Styles the node using the default tone.
            /// </summary>
            public Node Default() => SetStyle("default");

            /// <summary>
            /// Styles the node using the primary tone.
            /// </summary>
            public Node Primary() => SetStyle("primary");

            /// <summary>
            /// Styles the node using the secondary tone.
            /// </summary>
            public Node Secondary() => SetStyle("secondary");

            /// <summary>
            /// Styles the node using the success tone.
            /// </summary>
            public Node Success() => SetStyle("success");

            /// <summary>
            /// Styles the node using the danger tone.
            /// </summary>
            public Node Danger() => SetStyle("danger");

            /// <summary>
            /// Styles the node using the warning tone.
            /// </summary>
            public Node Warning() => SetStyle("warning");

            /// <summary>
            /// Configures the node with arbitrary background, foreground and border colors.
            /// </summary>
            public Node Color(string background, string foreground = "", string borderColor = "")
            {
                _element.style.background = background;

                if (!string.IsNullOrEmpty(foreground))
                {
                    _element.style.color = foreground;
                }

                if (!string.IsNullOrEmpty(borderColor))
                {
                    _element.style.borderColor = borderColor;
                }
                return this;
            }

            /// <summary>
            /// Pins the node to an explicit position (in diagram coordinates), excluding it from the automatic layout.
            /// </summary>
            public Node At(double x, double y)
            {
                SetPinned(x, y);
                return this;
            }

            /// <summary>
            /// Makes a click on the node open <paramref name="child"/> inside it: the node grows into a box that fills the view,
            /// and the child diagram is drawn in it. Escape or the box's back button returns.
            /// </summary>
            public Node Opens(string title, Diagram child) => Opens(title, () => Task.FromResult(child));

            /// <summary>
            /// Makes a click on the node open a child diagram, built (or fetched) the first time it is opened.
            /// </summary>
            public Node Opens(string title, Func<Task<Diagram>> child)
            {
                SetChild(title, child);
                return this;
            }

            /// <summary>
            /// Registers a callback invoked when the node is clicked (not fired after dragging).
            /// </summary>
            public Node OnClick(ComponentEventHandler<Node, MouseEvent> onClick)
            {
                AddClick(onClick);
                return this;
            }

            /// <summary>
            /// Registers a callback invoked when the node is clicked (not fired after dragging).
            /// </summary>
            public Node OnClick(Action action) => OnClick((_, e) =>
            {
                StopEvent(e);
                action.Invoke();
            });

            /// <summary>
            /// Registers a callback invoked when the context menu event fires on the node.
            /// </summary>
            public Node OnContextMenu(ComponentEventHandler<Node, MouseEvent> onContextMenu)
            {
                AddContextMenu(onContextMenu);
                return this;
            }

            /// <summary>
            /// Registers a callback invoked when the context menu event fires on the node (suppresses the browser menu).
            /// </summary>
            public Node OnContextMenu(Action action) => OnContextMenu((_, e) =>
            {
                StopEvent(e);
                action.Invoke();
            });

            internal override void OnChildChanged()
            {
                _element.UpdateClassIf(ChildLoader is object, "tss-diagram-shape-opens");
            }

            internal override void DrawOnCanvas(CanvasRenderingContext2D ctx, DiagramPalette p, double zoom)
            {
                var fill = _tone == "primary" ? p.Primary : _tone == "success" ? p.Success : _tone == "danger" ? p.Danger : _tone == "warning" ? p.Warning : _tone == "secondary" ? p.Secondary : p.Background;
                var text = _tone == "default" || _tone == "secondary" ? p.Foreground : p.PrimaryForeground;

                RoundRect(ctx, X, Y, MeasuredWidth, MeasuredHeight, MeasuredHeight / 2);
                ctx.fillStyle = fill;
                ctx.fill();
                ctx.strokeStyle = p.Border;
                ctx.lineWidth   = 1 / zoom;
                ctx.stroke();

                if (zoom * 13 >= 6 && !string.IsNullOrEmpty(Title))
                {
                    ctx.fillStyle    = text;
                    ctx.font         = "500 13px " + p.Font;
                    ctx.textAlign    = "center";
                    ctx.textBaseline = "middle";
                    ctx.fillText(Title, X + MeasuredWidth / 2, Y + MeasuredHeight / 2);
                }
            }

            private Node SetStyle(string tone)
            {
                foreach (var cls in _styleClasses)
                {
                    _element.classList.remove(cls);
                }

                _tone = tone;
                _element.classList.add("tss-diagram-node-" + tone);
                return this;
            }

            private void ReplaceIcon(HTMLElement newIcon)
            {
                if (_iconElement is object)
                {
                    _iconElement.remove();
                }

                _iconElement = newIcon;
                _element.insertBefore(_iconElement, _textSpan);
                UpdateIconOnlyState();
                Resized();
            }

            private void Resized()
            {
                HasSize = false;
                Owner?.RequestAutoArrange();
            }

            private void UpdateIconOnlyState()
            {
                _element.UpdateClassIf(string.IsNullOrEmpty(_textSpan.innerText) && _iconElement is object, "tss-diagram-node-icon-only");
            }
        }
    }
}
