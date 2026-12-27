using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

sealed class Options {
    public int Screenshot=(int)Keys.F1;
    public int Paste=(int)Keys.F3;
    public int Toggle=(int)(Keys.Shift|Keys.F3);
    public string Language = "en-US";
    public bool Reflow = true;
    public string TranslationFont = "";
    public string Secret = "";

    static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SnapTrans", "settings.json");

    public Options WithLanguage(string tag) {
        var copy=(Options)MemberwiseClone();
        copy.Language=tag;
        return copy;
    }

    public static bool Configured {get{return File.Exists(FilePath);}}

    public static Options Load() {
        if (!File.Exists(FilePath)) return new Options();
        return new JavaScriptSerializer().Deserialize<Options>(File.ReadAllText(FilePath)) ?? new Options();
    }
    public void Save() {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, new JavaScriptSerializer().Serialize(this));
        if (File.Exists(FilePath)) File.Replace(temp,FilePath,null);
        else File.Move(temp,FilePath);
    }
    public void SetKey(string value) {
        Secret = value.Length == 0 ? "" : Convert.ToBase64String(
            ProtectedData.Protect(Encoding.UTF8.GetBytes(value),null,DataProtectionScope.CurrentUser));
    }
    public string GetKey() {
        return string.IsNullOrEmpty(Secret) ? "" : Encoding.UTF8.GetString(
            ProtectedData.Unprotect(Convert.FromBase64String(Secret),null,DataProtectionScope.CurrentUser));
    }
}
