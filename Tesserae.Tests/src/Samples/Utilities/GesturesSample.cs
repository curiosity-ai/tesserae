using System;
using Tesserae.Signals;
using Transpose.Signals;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Utilities, Order = 50, Icon = UIcons.CursorFinger, Description = "Tap, swipe, pinch and long-press recognizers")]
    public class GesturesSample : IComponent, ISample
    {
        private readonly IComponent _content;

        // Live transform state, accumulated from per-event gesture deltas.
        private readonly State<double> _panX     = new State<double>(0);
        private readonly State<double> _panY     = new State<double>(0);
        private readonly State<double> _scale    = new State<double>(1);
        private readonly State<double> _rotation = new State<double>(0);

        public GesturesSample()
        {
            var status = new State<string>("Drag, pinch or rotate the box (use touch / trackpad for pinch & rotate).");
            var values = TextBlock(() => $"pan: {_panX.Value.ToString("0")}, {_panY.Value.ToString("0")} · scale: {_scale.Value.ToString("0.00")} · rotation: {_rotation.Value.ToString("0")}°");

            var box = VStack()
               .WidthStretch().HeightStretch()
               .JustifyContent(ItemJustify.Center).AlignItemsCenter()
               .Children(TextBlock("Tap · Double-tap · Long-press · Drag · Pinch · Rotate").Bold().Foreground(Theme.Primary.Foreground))
               .Background(Theme.Primary.Background)
               .Style(s =>
                {
                    s.color        = Theme.Primary.Foreground;
                    s.borderRadius = "var(--tss-border-radius-xl)";
                    s.cursor       = "grab";
                    s.userSelect   = "none";
                    s.maxWidth     = "260px";
                    s.maxHeight    = "160px";
                    s.textAlign    = "center";
                    s.padding      = "16px";
                });

            box
               .Bind(() => $"translate({_panX.Value.ToString("0.#")}px, {_panY.Value.ToString("0.#")}px) scale({_scale.Value.ToString("0.###")}) rotate({_rotation.Value.ToString("0.#")}deg)",
                     (b, transform) => b.Render().style.transform = transform)
               .OnTapped(_ => status.Value = "Tapped")
               .OnDoubleTapped(_ =>
                {
                    _panX.Value = 0; _panY.Value = 0; _scale.Value = 1; _rotation.Value = 0;
                    status.Value = "Double-tapped — reset";
                })
               .OnLongPress(_ => status.Value = "Long-pressed")
               .OnPan(g =>
                {
                    _panX.Value += g.DeltaX;
                    _panY.Value += g.DeltaY;
                    if (g.Phase == GesturePhase.Start) status.Value = "Panning…";
                    if (g.Phase == GesturePhase.End)   status.Value = $"Pan ended (offset {g.OffsetX.ToString("0")}, {g.OffsetY.ToString("0")})";
                })
               .OnPinch(g =>
                {
                    _scale.Value = Math.Max(0.25, Math.Min(4, _scale.Value * g.ScaleDelta));
                    status.Value = "Pinching…";
                })
               .OnRotate(g => _rotation.Value += g.RotationDelta);

            var stage = Stack().Relative().WS().H(280)
               .Children(box)
               .Style(s =>
                {
                    s.border          = "1px dashed var(--tss-colors-neutral-500-alpha)";
                    s.borderRadius     = "var(--tss-border-radius-lg)";
                    s.overflow         = "hidden";
                    s.alignItems       = "center";
                    s.justifyContent   = "center";
                    s.touchAction      = "none";
                });

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(GesturesSample), UIcons.CursorFingerClick, "High-level pointer / touch gesture recognizers")
               .Section(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("The fluent gesture extensions (.OnTapped, .OnDoubleTapped, .OnLongPress, .OnPan, .OnPinch, .OnRotate) layer tap, drag, pinch and rotate recognition on top of the unified Pointer Events API, so a single code path works for mouse, touch and pen. Each handler receives a GestureState snapshot with per-event deltas and cumulative offset/scale/rotation. These same recognizers now drive SplitView resizing on touch screens."))).SetTitle("Overview")))
               .Section(Stack().Children(
                    Card(VStack().WS().Children(
                        stage,
                        VStack().WS().PT(12).Children(TextBlock(status).Secondary(), values))).SetTitle("Interactive box")))
               .SeeAlso(typeof(CarouselSample), typeof(SplitViewSample), typeof(SliderSample), typeof(TaskBoardSample));
        }

        public HTMLElement Render() => _content.Render();
    }
}
