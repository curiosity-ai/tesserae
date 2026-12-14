using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>What a <see cref="Diagram.Card"/> stands for: picks its icon and accent, and how it is drawn when zoomed out.</summary>
    public enum DiagramCardKind
    {
        Default,
        Application,
        Service,
        Component,
        Database,
        Table,
        Class,
        Interface,
        Queue,
        External,
        Actor,
        Note,
    }

    /// <summary>The stroke of a diagram edge.</summary>
    public enum DiagramLine
    {
        Solid,
        Dashed,
        Dotted,
    }

    /// <summary>Which ends of a diagram edge carry an arrowhead.</summary>
    public enum DiagramArrow
    {
        End,
        None,
        Both,
    }

    /// <summary>The direction the automatic layout lays the arrows out in.</summary>
    public enum DiagramDirection
    {
        LeftToRight,
        TopToBottom,
    }

    public partial class Diagram
    {
        /// <summary>
        /// Anything placed on a <see cref="Diagram"/>: a <see cref="Node"/> (a pill) or a <see cref="Card"/> (a box with a header
        /// and rows). The diagram positions it, mounts its element only while it is in view, draws it on the canvas when it is
        /// too small to read, hit-tests it and opens its child diagram.
        /// </summary>
        public abstract class Shape : IComponent
        {
            internal double  X;
            internal double  Y;
            internal double  MeasuredWidth;
            internal double  MeasuredHeight;
            internal bool    HasSize;
            internal bool    IsPinned;
            internal bool    IsMounted;
            internal Diagram Owner;
            internal string  ChildTitle;
            internal Func<Task<Diagram>> ChildLoader;
            internal Diagram ChildDiagram;

            internal event ComponentEventHandler<Shape, MouseEvent> ShapeClicked;
            internal event ComponentEventHandler<Shape, MouseEvent> ShapeContextMenu;

            /// <summary>An identifier of the caller's (a DSL id, a database key), handy to map a shape back to its source.</summary>
            public string Key { get; set; }

            /// <summary>The shape's position in diagram coordinates (top-left corner).</summary>
            public double PositionX => X;

            /// <summary>The shape's position in diagram coordinates (top-left corner).</summary>
            public double PositionY => Y;

            /// <summary>True when the user dragged the shape or it was placed with <c>At</c>: the automatic layout leaves it alone.</summary>
            public bool Pinned => IsPinned;

            /// <summary>True when clicking the shape opens a child diagram inside it.</summary>
            public bool HasChild => ChildLoader is object;

            /// <summary>The label shown on the canvas when zoomed out, and in the header of the child diagram's box.</summary>
            public abstract string Title { get; }

            /// <summary>Renders the shape's element (built the first time it is asked for).</summary>
            public abstract HTMLElement Render();

            /// <summary>True once the element exists; a card builds it only when it first comes into view.</summary>
            internal abstract bool IsBuilt { get; }

            /// <summary>Makes <see cref="MeasuredWidth"/> and <see cref="MeasuredHeight"/> valid: computed, or measured in the host.</summary>
            internal abstract bool NeedsMeasuring { get; }

            internal abstract void ComputeSize();

            /// <summary>Draws the shape on the canvas (zoomed out or too many to mount), in diagram coordinates.</summary>
            internal abstract void DrawOnCanvas(CanvasRenderingContext2D ctx, DiagramPalette palette, double zoom);

            /// <summary>The vertical centre of a row port, in diagram coordinates; false when the shape has no such port.</summary>
            /// <summary>How far inside the shape's left and right edges the centres of its port dots are.</summary>
            internal virtual double PortInset => 0;

            /// <summary>The routing pass is about to say which ports its edges use.</summary>
            internal virtual void BeginPorts() { }

            /// <summary>An edge is attached to <paramref name="port"/>, on the right side of the shape or on its left.</summary>
            internal virtual void UsePort(int port, bool right) { }

            /// <summary>The routing pass has attached every edge.</summary>
            internal virtual void EndPorts() { }

            /// <summary>The edge ends attached to each side of the shape in the current routing pass, by side; reused from pass to pass.</summary>
            internal readonly List<EdgeEnd>[] Sides = new List<EdgeEnd>[4];

            internal virtual bool TryGetPortY(int port, out double y)
            {
                y = 0;
                return false;
            }

            internal void MoveTo(double x, double y)
            {
                X = x;
                Y = y;

                if (IsBuilt)
                {
                    var el = Render();
                    el.style.left = x + "px";
                    el.style.top  = y + "px";
                }
            }

            internal void SetPinned(double x, double y)
            {
                MoveTo(x, y);
                IsPinned = true;
                Owner?.RequestAutoArrange();
            }

            internal void SetChild(string title, Func<Task<Diagram>> loader)
            {
                ChildTitle   = title;
                ChildLoader  = loader;
                ChildDiagram = null;
                OnChildChanged();
            }

            internal virtual void OnChildChanged()
            {
            }

            internal void RaiseClick(MouseEvent e) => ShapeClicked?.Invoke(this, e);

            internal void RaiseContextMenu(MouseEvent e) => ShapeContextMenu?.Invoke(this, e);

            internal bool Contains(double x, double y) => x >= X && y >= Y && x <= X + MeasuredWidth && y <= Y + MeasuredHeight;

            /// <summary>Wires a typed click handler for a subclass's fluent <c>OnClick</c>.</summary>
            internal void AddClick<T>(ComponentEventHandler<T, MouseEvent> handler) where T : Shape => ShapeClicked += (s, e) => handler((T)s, e);

            internal void AddContextMenu<T>(ComponentEventHandler<T, MouseEvent> handler) where T : Shape => ShapeContextMenu += (s, e) => handler((T)s, e);
        }

        /// <summary>The colours a canvas pass needs, resolved from the theme once per frame.</summary>
        internal sealed class DiagramPalette
        {
            public string Background;
            public string Foreground;
            public string Muted;
            public string Border;
            public string Line;
            public string Primary;
            public string PrimaryForeground;
            public string Success;
            public string Danger;
            public string Warning;
            public string Secondary;
            public string Font;
        }

        internal static void RoundRect(CanvasRenderingContext2D ctx, double x, double y, double w, double h, double r)
        {
            r = Math.Max(0, Math.Min(r, Math.Min(w, h) / 2));
            ctx.beginPath();
            ctx.moveTo(x + r, y);
            ctx.lineTo(x + w - r, y);
            ctx.quadraticCurveTo(x + w, y, x + w, y + r);
            ctx.lineTo(x + w, y + h - r);
            ctx.quadraticCurveTo(x + w, y + h, x + w - r, y + h);
            ctx.lineTo(x + r, y + h);
            ctx.quadraticCurveTo(x, y + h, x, y + h - r);
            ctx.lineTo(x, y + r);
            ctx.quadraticCurveTo(x, y, x + r, y);
            ctx.closePath();
        }
    }
}
