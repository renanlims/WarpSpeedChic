using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WarpSpeedChic
{
    // A border with its corners cut off instead of rounded. CornerRadius sets how much is cut.
    // Public because the window file can only use public types.
    public class Chamfer : Border
    {
        protected override void OnRender(DrawingContext drawing)
        {
            var line = BorderThickness.Left;
            var area = new Rect(RenderSize);
            if (area.Width <= line || area.Height <= line) return;
            area.Inflate(-line / 2, -line / 2);
            var cut = Math.Min(CornerRadius.TopLeft, Math.Min(area.Width, area.Height) / 2);

            var shape = new StreamGeometry();
            using (var draw = shape.Open())
            {
                draw.BeginFigure(new Point(area.Left + cut, area.Top), true, true);
                draw.PolyLineTo(new[]
                {
                    new Point(area.Right - cut, area.Top), new Point(area.Right, area.Top + cut),
                    new Point(area.Right, area.Bottom - cut), new Point(area.Right - cut, area.Bottom),
                    new Point(area.Left + cut, area.Bottom), new Point(area.Left, area.Bottom - cut),
                    new Point(area.Left, area.Top + cut)
                }, true, false);
            }
            drawing.DrawGeometry(Background, line > 0 ? new Pen(BorderBrush, line) : null, shape);
        }
    }
}
