using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Foundation;

static class WindowsOcr {
    static TextLine FromOcr(OcrLine line) {
        var boxes=line.Words.Select(w=>w.BoundingRect).ToArray();
        if (boxes.Length==0) return new TextLine(line.Text,0,0,0,1);
        double x=boxes.Min(b=>b.Left),y=boxes.Min(b=>b.Top);
        return new TextLine(line.Text,x,y,boxes.Max(b=>b.Right)-x,boxes.Max(b=>b.Bottom)-y);
    }

    static async Task<T> Finish<T>(IAsyncOperation<T> op) {
        while (op.Status == AsyncStatus.Started) await Task.Delay(10);
        return op.GetResults();
    }
    public static async Task<TextLine[]> Recognize(Bitmap image, string tag) {
        var engine = OcrEngine.TryCreateFromLanguage(new Language(tag));
        if (engine == null) throw new Exception("请先在 Windows 语言设置中安装对应的 OCR 组件。");
        double scale = Math.Min(2, (double)OcrEngine.MaxImageDimension / Math.Max(image.Width, image.Height));
        using (var scaled = new Bitmap(image, Math.Max(1,(int)(image.Width*scale)), Math.Max(1,(int)(image.Height*scale))))
        using (var stream = new MemoryStream()) {
            scaled.Save(stream, ImageFormat.Png);
            stream.Position = 0;
            using (var input = new Windows.Storage.Streams.InMemoryRandomAccessStream()) {
                using (var writer = new Windows.Storage.Streams.DataWriter(input)) {
                    writer.WriteBytes(stream.ToArray());
                    await Finish<uint>(writer.StoreAsync());
                    writer.DetachStream();
                }
                input.Seek(0);
                var decoder = await Finish(BitmapDecoder.CreateAsync(input));
                using (var bitmap = await Finish(decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore))) {
                    var result = await Finish(engine.RecognizeAsync(bitmap));
                    return result.Lines.Select(FromOcr).ToArray();
                }
            }
        }
    }
}
