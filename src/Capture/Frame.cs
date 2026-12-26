using System;
using System.Drawing;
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
