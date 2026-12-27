using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

enum Mark { Pen, Box, Arrow }

sealed class Ink {
    sealed class Stroke {
        public Mark Tool;
        public Color Color;
        public readonly List<Point> Points=new List<Point>();
        public void Paint(Graphics g) {
            var a=Points[0];
            var b=Points[Points.Count-1];
            using(var pen=new Pen(Color,3)) {
                pen.LineJoin=LineJoin.Round;
                pen.StartCap=pen.EndCap=LineCap.Round;
                if (Points.Count==1) g.FillEllipse(pen.Brush,a.X-1,a.Y-1,3,3);
                else if (Tool==Mark.Pen) g.DrawLines(pen,Points.ToArray());
                else if (Tool==Mark.Box)
                    g.DrawRectangle(pen,Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Abs(a.X-b.X),Math.Abs(a.Y-b.Y));
                else if (a!=b) {
                    using(var cap=new AdjustableArrowCap(4,5,true)) {
                        pen.CustomEndCap=cap;
                        g.DrawLine(pen,a,b);
                    }
                }
            }
        }
    }
    readonly List<Stroke> done=new List<Stroke>();
    readonly Stack<Stroke> undone=new Stack<Stroke>();
    Stroke active;
    // Keep strokes (including undo history) in their original coordinate space.
    Point offset;
    public void Shift(int dx,int dy) {offset.Offset(dx,dy);}
    Point Original(Point p) {return new Point(p.X-offset.X,p.Y-offset.Y);}
    public Mark Tool;
    public Color Color=Color.FromArgb(241,60,64);
    public bool Drawing {get{return active!=null;}}
    public void Begin(Point p) {
        active=new Stroke {Tool=Tool,Color=Color};
        active.Points.Add(Original(p));
    }
    public void Move(Point p) {
        if (active==null) return;
        p=Original(p);
        var points=active.Points;
        if (points[points.Count-1]==p) return;
        if (active.Tool!=Mark.Pen && points.Count>1) points[1]=p;
        else points.Add(p);
    }
    public void End(Point p) {
        if (active==null) return;
        Move(p);
        done.Add(active);
        undone.Clear();
        active=null;
    }
    public void DiscardClick() {
        if (done.Count>0 && done[done.Count-1].Points.Count==1) done.RemoveAt(done.Count-1);
    }
    public void Undo() {
        if (active!=null) {active=null;return;}
        if (done.Count==0) return;
        undone.Push(done[done.Count-1]);
        done.RemoveAt(done.Count-1);
    }
    public void Redo() {
        if (!Drawing && undone.Count>0) done.Add(undone.Pop());
    }
    public void Paint(Graphics g) {
        var state=g.Save();
        g.TranslateTransform(offset.X,offset.Y);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        foreach(var stroke in done) stroke.Paint(g);
        if (active!=null) active.Paint(g);
        g.Restore(state);
    }
    public Bitmap Render(Bitmap original) {
        var copy=(Bitmap)original.Clone();
        using(var g=Graphics.FromImage(copy)) Paint(g);
        return copy;
    }
}
