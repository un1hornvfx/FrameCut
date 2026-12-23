using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace FrameCut;

public sealed class Timeline : FrameworkElement
{
    const int Pad = 9, Top = 28;
    public const int Tiles = 16;
    static readonly SolidColorBrush Mint = Brush("#69EEBA"), Dim = Brush("#9AA7BC"),
        Shade = Brush("#8A11141E"), Teal = Brush("#2954FFB4"), Yellow = Brush("#FFAD66"),
        Rule = Brush("#424D5E"), Ink = Brush("#0D3028"), Back = Brush("#252B35");
    static SolidColorBrush Brush(string color)
    {
        var b = (SolidColorBrush)new BrushConverter().ConvertFromString(color)!;
        b.Freeze();
        return b;
    }
    readonly Typeface font = new("Consolas");
    public ImageSource?[] Images = new ImageSource?[Tiles];
    public Media? Source { get; private set; }
    public double Offset { get; private set; }
    public double Span { get; private set; }
    public double Zoom => Source == null ? 1 : Source.Duration / Span;
    public Clip[] Ranges = [];
    public int Active = -1;
    public double? Pending;
    public double Position { get; private set; }
    public event Action<double>? Jump;
    public event Action<Clip,int>? SaveRange;
    public event Action? ViewChanged;
    double Length => Math.Max(1, ActualWidth - Pad * 2);
    double X(double t) => Pad + (t - Offset) * Length / Span;
    double Time(double x) => Source!.Snap(Offset + Math.Clamp((x - Pad)/Length,0,1)*Span);
    int resize = -1;
    bool ruler, dragging, rightEdge;
    double downX, anchor;
    Point? hover;
    Clip? draft;
    public void Reset(Media media)
    {
        Source = media;
        Offset = Position = 0;
        Span = media.Duration;
        hover = null;
        draft = null;
        Images = new ImageSource?[Tiles];
        ViewChanged?.Invoke();
        InvalidateVisual();
    }
    public void SetPosition(double t)
    {
        if (Source == null) return;
        Position = Math.Clamp(t,0,Source.Duration);
        if (!IsMouseCaptured && (Position < Offset || Position > Offset + Span + .000001))
            SetView(Position - .15 * Span, Span);
        InvalidateVisual();
    }
    void SetView(double start, double span)
    {
        Span = span;
        Offset = Math.Clamp(start,0,Math.Max(0, Source!.Duration-Span));
        Images = new ImageSource?[Tiles];
        ViewChanged?.Invoke();
        InvalidateVisual();
    }
    public void ZoomBy(double factor, double? center = null)
    {
        if (Source == null || IsMouseCaptured) return;
        var focus = center ?? Position;
        double span = Math.Clamp(Span/factor, Math.Min(Source.Duration,10/Source.Fps),Source.Duration);
        if (Math.Abs(Span-span) > .000001) SetView(focus - (focus-Offset)*span/Span,span);
    }
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (Source == null) return;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            SetView(Offset - Math.Sign(e.Delta)*Span*.2,Span);
        else ZoomBy(e.Delta > 0 ? 1.6 : 1/1.6,Time(e.GetPosition(this).X));
    }
    (int index,bool end) Edge(Point p)
    {
        (int,bool) hit = (-1,false);
        if (p.Y < Top) return hit;
        double best = 7;
        for(int i=0;i<Ranges.Length;i++)
        {
            double a=Math.Abs(p.X-X(Ranges[i].Start)), b=Math.Abs(p.X-X(Ranges[i].End));
            if (a < best) { best=a; hit=(i,false); }
            if (b < best) { best=b; hit=(i,true); }
        }
        return hit;
    }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (Source == null) return;
        Point p = e.GetPosition(this);
        (resize,rightEdge) = Edge(p);
        anchor = Time(p.X);
        downX = p.X;
        ruler = p.Y < Top;
        dragging = false;
        CaptureMouse();
        if (resize >= 0)
        {
            var c=Ranges[resize];
            Jump?.Invoke(rightEdge ? c.End : c.Start);
        }
        else Jump?.Invoke(anchor);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (Source == null) return;
        Point p = e.GetPosition(this);
        hover = p;
        if (IsMouseCaptured)
        {
            dragging |= Math.Abs(p.X - downX) >= 3;
            if (dragging)
            {
                var t = Time(p.X);
                if (!ruler)
                {
                    if (resize >= 0 && resize < Ranges.Length)
                    {
                        var c = Ranges[resize];
                        if (rightEdge) { t = Math.Max(t, Math.Min(c.End, c.Start+1/Source.Fps)); draft = new(c.Start,t); }
                        else { t = Math.Min(t, Math.Max(c.Start, c.End-1/Source.Fps)); draft = new(t,c.End); }
                    }
                    else draft = new(Math.Min(t,anchor),Math.Max(t,anchor));
                }
                Jump?.Invoke(t);
            }
        }
        else Cursor = Edge(p).index >= 0 ? Cursors.SizeWE : p.Y < Top ? Cursors.Hand : Cursors.Cross;
        InvalidateVisual();
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!IsMouseCaptured) return;
        var clip = draft;
        int index = resize;
        ReleaseMouseCapture();
        if (clip is { Length: > .000001 }) SaveRange?.Invoke(clip.Value,index);
    }
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        draft = null; resize = -1; dragging = false; InvalidateVisual();
    }
    protected override void OnMouseLeave(MouseEventArgs e) { hover=null; InvalidateVisual(); }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
        if (Source == null || Span <= 0) return;
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        FormattedText Label(string s, Brush b, double size=12) =>
            new(s,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,font,size,b,dpi);
        double bottom = ActualHeight-6, height=bottom-Top;
        Rect film = new(Pad,Top,Length,height);
        dc.DrawRoundedRectangle(Back,null,film,6,6);
        dc.PushClip(new RectangleGeometry(film,6,6));
        for(int i=0;i<Tiles;i++)
        {
            double w = Length/Tiles;
            if (Images[i] is {} img)
            {
                Rect cell = new(Pad+i*w,Top,w+.5,height);
                dc.PushClip(new RectangleGeometry(cell));
                double draw = Math.Max(height*16/9,w+1);
                dc.DrawImage(img,new Rect(cell.X+(w-draw)/2,Top+(height-draw*9/16)/2,draw,draw*9/16));
                dc.Pop();
            }
            dc.DrawLine(new Pen(Back,1),new(Pad+i*w,Top),new(Pad+i*w,bottom));
        }
        dc.DrawRectangle(Ranges.Length == 0 ? Brush("#3211141E") : Shade,null,film);
        dc.Pop();
        double step=Span / Math.Max(2,Math.Floor(Length/100));
        double power=Math.Pow(10,Math.Floor(Math.Log10(step)));
        step = new[]{1,2,2.5,5,10}.First(n=>n*power >= step-.0000001)*power;
        for(double t=Math.Ceiling(Offset/step)*step;t<Offset+Span;t+=step)
        {
            double left=X(t);
            var label=Label(Stamp.Text(t,step<1 || t%1>.001),Dim);
            if (left+label.Width < ActualWidth-3) dc.DrawText(label,new(left,1));
            for(int k=0;k<5;k++)
            {
                double x=X(t+step*k/5);
                if (x <= ActualWidth-Pad) dc.DrawLine(new Pen(Rule,1),new(x,k==0?17:21),new(x,25));
            }
        }
        void Mark(Clip clip, int i, bool selected, bool pending=false)
        {
            var left=X(clip.Start); var right=X(clip.End);
            if (right < Pad || left > ActualWidth-Pad) return;
            var edge=pending?Yellow:Mint;
            var rect=new Rect(left,Top,Math.Max(1,right-left),height);
            dc.DrawRoundedRectangle(Teal,new Pen(edge,selected?2.5:1.5),rect,4,4);
            foreach(var x in new[]{left,right})
            {
                var width=selected?9:6;
                dc.DrawRoundedRectangle(edge,null,new Rect(x-width/2.0,Top-1,width,height+2),3,3);
                dc.DrawLine(new Pen(Ink,1.25),new(x,Top+height*.35),new(x,Top+height*.65));
            }
            if (i>=0 && rect.Width>37)
            {
                var number=Label($"{i+1:00}",Ink);
                dc.DrawRoundedRectangle(edge,null,new Rect(left+4,Top,number.Width+8,20),3,3);
                dc.DrawText(number,new(left+8,Top+2));
            }
        }
        dc.PushClip(new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight)));
        for(int i=0;i<Ranges.Length;i++) if (draft==null || resize!=i) Mark(Ranges[i],i,i==Active);
        if (draft is {} d) Mark(d,resize,true);
        else if (Pending is {} start) Mark(new(start,Math.Max(Position,start)), -1,true,true);
        double px = X(Position);
        if (px >= Pad-1 && px <= ActualWidth-Pad+1)
        {
            dc.DrawLine(new Pen(Brushes.Black,3),new(px,24),new(px,bottom+4));
            dc.DrawLine(new Pen(Yellow,2),new(px,24),new(px,bottom+4));
            dc.DrawRoundedRectangle(Yellow,null,new Rect(px-5,17,10,10),3,3);
        }
        if (hover is {} cursor)
        {
            var stamp=Label(Stamp.Text(Time(cursor.X)),Brushes.White);
            double lx=Math.Clamp(cursor.X-stamp.Width/2,6,ActualWidth-stamp.Width-6);
            dc.DrawRoundedRectangle(Back,null,new Rect(lx-5,0,stamp.Width+10,18),4,4);
            dc.DrawText(stamp,new(lx,1));
        }
        dc.Pop();
    }
}
