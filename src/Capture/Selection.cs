using System;
using System.Drawing;
using System.Windows.Forms;

sealed class Selection : Form {
    readonly Frame desktop;
    readonly Rectangle screen;
    Point start,current;
    bool dragging;
    public Rectangle Area { get; private set; }

    public Selection(Rectangle screen, Frame snapshot) {
        desktop=snapshot;
        this.screen=screen;
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;
        TopMost=true;
        SetStyle(ControlStyles.Opaque|ControlStyles.AllPaintingInWmPaint,true);
        StartPosition=FormStartPosition.Manual;
        Bounds=screen;
        Cursor=Cursors.Cross;
        KeyDown+=(s,e)=>{if (e.KeyCode==Keys.Escape) Close();};
    }
    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        Bounds=screen;
        Activate();
    }
    protected override void OnMouseDown(MouseEventArgs e) {
        if(e.Button!=MouseButtons.Left) {Close();return;}
        dragging=Capture=true;
        start=current=e.Location;
    }
    static Rectangle Between(Point a,Point b) {
        return Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y));
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        if (!dragging || e.Location==current) return;
        // Changing one corner affects just two strips, even when crossing the anchor.
        var corner=new Point(e.X,current.Y);
        Invalidate(Rectangle.Inflate(Between(current,new Point(e.X,start.Y)),2,2));
        Invalidate(Rectangle.Inflate(Between(corner,new Point(start.X,e.Y)),2,2));
        current=e.Location;
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        if (!dragging) return;
        dragging=Capture=false;
        Area=Rectangle.Intersect(ClientRectangle,Between(start,e.Location));
        if (Area.Width>=4 && Area.Height>=4) DialogResult=DialogResult.OK;
        else Close();
    }
    protected override void OnPaint(PaintEventArgs e) {
        var box=Between(start,current);
        var clip=e.ClipRectangle;
        var inside=Rectangle.Intersect(clip,box);
        var dc=e.Graphics.GetHdc();
        try {
            if (inside.Width<=0 || inside.Height<=0) desktop.Draw(dc,clip,true);
            else {
                desktop.Draw(dc,inside,false);
                desktop.Draw(dc,Rectangle.FromLTRB(clip.Left,clip.Top,clip.Right,inside.Top),true);
                desktop.Draw(dc,Rectangle.FromLTRB(clip.Left,inside.Bottom,clip.Right,clip.Bottom),true);
                desktop.Draw(dc,Rectangle.FromLTRB(clip.Left,inside.Top,inside.Left,inside.Bottom),true);
                desktop.Draw(dc,Rectangle.FromLTRB(inside.Right,inside.Top,clip.Right,inside.Bottom),true);
            }
        } finally {e.Graphics.ReleaseHdc(dc);}
        if (dragging && box.Width>0 && box.Height>0)
            using (var pen=new Pen(Color.FromArgb(42,221,184),2)) e.Graphics.DrawRectangle(pen,box);
    }
}
