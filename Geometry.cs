using System;
using System.Drawing;
using Frame;
class GeometryTests {
    static void Equal(object expected, object actual) {
        if(!expected.Equals(actual))throw new Exception("Expected "+expected+"; got "+actual);
    }
    static void Main() {
        Equal(new Rectangle(12,5,38,35),CaptureMath.Span(new Point(50,40),new Point(12,5)));
        Equal(new Rectangle(12,5,38,35),CaptureMath.Span(new Point(12,5),new Point(50,40)));
        Equal(new Rectangle(0,3,13,27),CaptureMath.Clip(new Rectangle(-7,3,20,34),new Size(16,30)));
        Equal(new Rectangle(-1910,30,120,80),CaptureMath.ToScreen(new Rectangle(10,10,120,80),new Point(-1920,20)));
        Equal(new Rectangle(1090,-950,60,80),CaptureMath.ToScreen(new Rectangle(10,30,60,80),new Point(1080,-980)));
        Equal(new Size(1920,1080),CaptureMath.VideoSize(new Size(3840,2160)));
        Equal(new Size(1918,1078),CaptureMath.VideoSize(new Size(1919,1079)));
        Equal(new Size(606,1080),CaptureMath.VideoSize(new Size(1080,1920)));
        Equal(new Size(16,16),CaptureMath.VideoSize(new Size(17,17)));
        Equal(new Size(16,1080),CaptureMath.VideoSize(new Size(16,2160)));
        try {CaptureMath.VideoSize(new Size(15,16));throw new Exception("Tiny region accepted.");}
        catch(ArgumentOutOfRangeException){}
        Console.WriteLine("PASS: 11 selection and recording geometry checks");
    }
}
