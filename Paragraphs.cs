using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Windows.Media.Ocr;

// English OCR reports visual lines, not paragraphs. Keep reading order and use
// word boxes from the same image so thresholds scale with the screenshot.
static class Paragraphs {
    internal sealed class Line {
        internal readonly string Text;
        internal readonly double Left,Top,Width,Height;
        internal Line(string text,double x,double y,double width,double height) {
            Text=text.Trim();
            Left=x; Top=y; Width=width; Height=Math.Max(1,height);
        }
        internal static Line FromOcr(OcrLine line) {
            var boxes=line.Words.Select(w=>w.BoundingRect).ToArray();
            if (boxes.Length==0) return new Line(line.Text,0,0,0,1);
            double x=boxes.Min(b=>b.Left),y=boxes.Min(b=>b.Top);
            return new Line(line.Text,x,y,boxes.Max(b=>b.Right)-x,boxes.Max(b=>b.Bottom)-y);
        }
    }
    static readonly Regex Item=new Regex(@"^(?:[•●▪◦‣*–—-]|\(?\d{1,3}[.)]|[A-Za-z]\))\s+");
    static readonly Regex Stop=new Regex(@"[.!?…:][""'”’)\]]*$");
    static readonly Regex Suffix=new Regex(@"^(?:tion|tions|ment|ments|ness|ity|ities|ing|able|ible|ly|ance|ence|ically|ation|ations)\b");

    static bool Break(Line a,Line b,double width,double spacing) {
        double h=Math.Max(a.Height,b.Height);
        double step=b.Top+b.Height/2-a.Top-a.Height/2;
        if (step<=0.45*h || step>Math.Min(2.35*h,Math.Max(2.1*h,spacing*1.34))) return true;
        if (Item.IsMatch(b.Text) || Math.Abs(b.Left-a.Left)>3*h) return true;
        if (Math.Max(a.Height,b.Height)>1.55*Math.Min(a.Height,b.Height)) return true;
        if (Item.IsMatch(a.Text) && b.Left>a.Left+0.3*h) return false;
        if (b.Left-a.Left>0.85*h) return true;
        if (a.Text.EndsWith(":")) return true;
        if (a.Text.Length<=12 && b.Text.Length<=12 && !a.Text.EndsWith("-")) return true;
        if (Char.IsLower(b.Text[0]) && !Stop.IsMatch(a.Text)) return false;
        if (a.Width<width*0.76 || a.Text.Length<=18 && b.Text.Length<=18) return true;
        return Stop.IsMatch(a.Text) && a.Width<width*0.92;
    }

    internal static string Join(params Line[] input) {
        var lines=input.Where(l=>l.Text.Length>0).ToArray();
        if (lines.Length==0) return "";
        double width=lines.Max(l=>l.Width);
        var steps=lines.Skip(1).Select((l,i)=>l.Top-lines[i].Top).Where(d=>d>0).OrderBy(d=>d).ToArray();
        double spacing=steps.Length<2 ? 0 : steps[(steps.Length-1)/2];
        var result=new StringBuilder(lines[0].Text);
        for(int i=1;i<lines.Length;i++) {
            var a=lines[i-1];
            var b=lines[i];
            if (Break(a,b,width,spacing)) result.Append('\n');
            else if (a.Text.EndsWith("\u00ad",StringComparison.Ordinal)) result.Length--;
            else if (a.Text.EndsWith("-") && Char.IsLower(b.Text[0])) {
                // Keep real compounds such as real-time. Remove only likely split suffixes.
                if (Suffix.IsMatch(b.Text) && Regex.IsMatch(a.Text,@"[a-z]{3,}-$")) result.Length--;
            } else if (",.;:?!)]".IndexOf(b.Text[0])<0 && !a.Text.EndsWith("(")) result.Append(' ');
            result.Append(b.Text);
        }
        return result.ToString();
    }
}
