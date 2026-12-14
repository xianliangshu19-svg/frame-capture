using System;
using System.Drawing;

namespace Frame {
    internal static class CaptureMath {
        public static Rectangle Span(Point a, Point b) {
            return Rectangle.FromLTRB(Math.Min(a.X,b.X), Math.Min(a.Y,b.Y), Math.Max(a.X,b.X), Math.Max(a.Y,b.Y));
        }
        public static Rectangle Clip(Rectangle r, Size limit) { return Rectangle.Intersect(r,new Rectangle(Point.Empty,limit)); }
        public static Rectangle ToScreen(Rectangle r, Point origin) { r.Offset(origin); return r; }
        public static Size VideoSize(Size s) {
            if (s.Width < 16 || s.Height < 16) throw new ArgumentOutOfRangeException("s");
            double f=Math.Min(1.0,Math.Min(1920.0/s.Width,1080.0/s.Height));
            return new Size(Math.Max(16,((int)(s.Width*f))&~1),Math.Max(16,((int)(s.Height*f))&~1));
        }
    }
}
