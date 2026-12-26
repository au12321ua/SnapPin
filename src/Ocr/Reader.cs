using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;

// Coordinates are relative to the OCR input. Preserve the original text for raw mode.
internal sealed class TextLine {
    internal readonly string Raw;
    internal readonly string Text;
    internal readonly double Left,Top,Width,Height;
    internal TextLine(string text,double x,double y,double width,double height) {
        Raw=text; Text=text.Trim();
        Left=x; Top=y; Width=width; Height=Math.Max(1,height);
    }
}

static class Reader {
    internal static async Task<string> Read(Bitmap image,string tag,bool reflow=true) {
        var lines=await WindowsOcr.Recognize(image,tag);
        return Format(lines,tag,reflow);
    }

    internal static string Format(TextLine[] lines,string tag,bool reflow) {
        if (reflow && (tag=="en" || tag.StartsWith("en-",StringComparison.OrdinalIgnoreCase)))
            return Paragraphs.Join(lines);
        return string.Join("\n",lines.Select(line=>line.Raw)).Trim();
    }
}
