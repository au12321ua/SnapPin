using System;
using System.Linq;
using Windows.Media.Ocr;

// Keep regional tags for Windows OCR, but use the base language for Translation v2.
sealed class OcrLanguage {
    internal readonly string Tag;
    readonly string name;
    internal OcrLanguage(string tag,string displayName) {Tag=tag;name=displayName;}
    public override string ToString() {return name+"  ·  "+Tag;}

    internal static string Code(string tag) {
        var code=(tag ?? "").Split('-','_')[0].ToLowerInvariant();
        return code=="nb" ? "no" : code;
    }
    internal static OcrLanguage[] Filter(params OcrLanguage[] languages) {
        return languages.Where(l=>{
            switch (Code(l.Tag)) {
                case "": case "zh": case "cmn": case "yue": case "wuu": case "nan": case "hak":
                    return false;
                default: return true;
            }
        }).GroupBy(l=>l.Tag,StringComparer.OrdinalIgnoreCase)
          .Select(group=>group.First())
          .OrderBy(l=>l.Tag,StringComparer.OrdinalIgnoreCase).ToArray();
    }
    internal static OcrLanguage[] Installed() {
        return Filter(OcrEngine.AvailableRecognizerLanguages
            .Select(l=>new OcrLanguage(l.LanguageTag,l.DisplayName)).ToArray());
    }
    internal static OcrLanguage Choose(OcrLanguage[] languages,string preferred) {
        return languages.FirstOrDefault(l=>String.Equals(l.Tag,preferred,StringComparison.OrdinalIgnoreCase))
            ?? languages.FirstOrDefault(l=>Code(l.Tag)==Code(preferred))
            ?? languages.FirstOrDefault(l=>Code(l.Tag)=="en")
            ?? languages.FirstOrDefault();
    }
    internal const string Missing="未安装非中文 OCR，请在 Windows 语言设置中添加识别组件。";
}
