using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

static class ZoomPreview {
    [StructLayout(LayoutKind.Sequential)]
    struct Header {
        public int Size,Width,Height;
        public ushort Planes,Bits;
        public int Compression,Bytes,XDensity,YDensity,Used,Important;
    }

    [DllImport("gdi32.dll")]
    static extern int StretchDIBits(IntPtr dc,int x,int y,int width,int height,
        int sx,int sy,int sw,int sh,IntPtr pixels,ref Header header,uint usage,uint operation);

    // Frame.Crop produces top-down opaque BGRX pixels. Scale directly from them
    // while scrolling, with GDI+ as the fallback for alpha and nonstandard strides.
    public static bool Draw(Graphics g,Bitmap image,Size target) {
        if (image.PixelFormat!=PixelFormat.Format32bppRgb) return false;
        var source=new Rectangle(Point.Empty,image.Size);
        var bits=image.LockBits(source,ImageLockMode.ReadOnly,image.PixelFormat);
        try {
            if (bits.Stride!=source.Width*4) return false;
            var info=new Header {Size=40,Width=source.Width,Height=-source.Height,Planes=1,Bits=32};
            var dc=g.GetHdc();
            try {
                return StretchDIBits(dc,0,0,target.Width,target.Height,0,0,source.Width,source.Height,
                    bits.Scan0,ref info,0,0x00CC0020)>0;
            } finally {g.ReleaseHdc(dc);}
        } finally {image.UnlockBits(bits);}
    }
}
