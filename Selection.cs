using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.ComponentModel;

// Keep the frozen desktop in a GDI memory DC. Only the final crop needs a managed bitmap.
sealed class Frame : IDisposable {
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc,int w,int h);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll",SetLastError=true)] static extern bool BitBlt(IntPtr dst,int x,int y,int w,int h,IntPtr src,int sx,int sy,uint mode);
    [DllImport("msimg32.dll")] static extern bool AlphaBlend(IntPtr dst,int x,int y,int w,int h,IntPtr src,int sx,int sy,int sw,int sh,uint blend);

    IntPtr dc, bitmap, previous, shaded, darkBitmap, darkPrevious;
    readonly Size size;
    const uint Copy=0x00CC0020;
    public Frame(Rectangle screen,Bitmap sample=null) {
        size=screen.Size;
        var display=GetDC(IntPtr.Zero);
        try {
            dc=CreateCompatibleDC(display);
            bitmap=CreateCompatibleBitmap(display,size.Width,size.Height);
            if (dc==IntPtr.Zero || bitmap==IntPtr.Zero) throw new Win32Exception();
            previous=SelectObject(dc,bitmap);
            if (previous==IntPtr.Zero) throw new Win32Exception();
            if (sample!=null) {
                using(var g=Graphics.FromHdc(dc)) g.DrawImageUnscaled(sample,0,0);
            } else if (!BitBlt(dc,0,0,size.Width,size.Height,display,screen.X,screen.Y,Copy))
                throw new Win32Exception();
            shaded=CreateCompatibleDC(display);
            darkBitmap=CreateCompatibleBitmap(display,size.Width,size.Height);
            if (shaded==IntPtr.Zero || darkBitmap==IntPtr.Zero) throw new Win32Exception();
            darkPrevious=SelectObject(shaded,darkBitmap);
            if (darkPrevious==IntPtr.Zero) throw new Win32Exception();
            // Blend once. Every subsequent paint is a copy of the changed pixels.
            using (var g=Graphics.FromHdc(shaded)) g.Clear(Color.FromArgb(6,17,29));
            if (!AlphaBlend(shaded,0,0,size.Width,size.Height,dc,0,0,size.Width,size.Height,181u<<16))
                throw new Win32Exception();
        } catch {Dispose(); throw;}
        finally {ReleaseDC(IntPtr.Zero,display);}
    }
    public void Draw(IntPtr target,Rectangle rect,bool dim) {
        if (rect.Width<=0 || rect.Height<=0) return;
        if (!BitBlt(target,rect.X,rect.Y,rect.Width,rect.Height,dim ? shaded : dc,rect.X,rect.Y,Copy))
            throw new Win32Exception();
    }
    public Bitmap Crop(Rectangle area) {
        var result=new Bitmap(area.Width,area.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        using(var g=Graphics.FromImage(result)) {
            var target=g.GetHdc();
            try {
                if (!BitBlt(target,0,0,area.Width,area.Height,dc,area.X,area.Y,Copy))
                    throw new Win32Exception();
            } catch {g.ReleaseHdc(target);result.Dispose();throw;}
            g.ReleaseHdc(target);
        }
        return result;
    }
    public void Dispose() {
        if (darkPrevious!=IntPtr.Zero) SelectObject(shaded,darkPrevious);
        if (darkBitmap!=IntPtr.Zero) DeleteObject(darkBitmap);
        if (shaded!=IntPtr.Zero) DeleteDC(shaded);
        shaded=darkBitmap=darkPrevious=IntPtr.Zero;
        if (previous!=IntPtr.Zero) SelectObject(dc,previous);
        if (bitmap!=IntPtr.Zero) DeleteObject(bitmap);
        if (dc!=IntPtr.Zero) DeleteDC(dc);
        dc=bitmap=previous=IntPtr.Zero;
    }
}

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
