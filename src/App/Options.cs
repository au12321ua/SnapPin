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
    public Keys Translate=Keys.Control|Keys.T;
    public Keys CopyImage=Keys.Control|Keys.C;
    public Keys SaveImage=Keys.Control|Keys.S;
    public Keys CopyFile=Keys.Control|Keys.Shift|Keys.C;
    public Keys Undo=Keys.Control|Keys.Z;
    public Keys Redo=Keys.Control|Keys.Y;
    public Keys PinSelection=Keys.Control|Keys.P;
    public Keys Pen=Keys.B;
    public Keys CopyText=Keys.Control|Keys.C;
    public Keys ZoomIn=Keys.Control|Keys.Oemplus;
    public Keys ZoomOut=Keys.Control|Keys.OemMinus;
    public string Language = "en-US";
    public bool Reflow = true;
    public string TranslationFont = "";
    public string Secret = "";

    static readonly string LocalRoot=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static string SettingsPath(string root) {return Path.Combine(root,"SnapPin","settings.json");}

    public Options Clone() {return (Options)MemberwiseClone();}
    public Options WithLanguage(string tag) {
        var copy=Clone();
        copy.Language=tag;
        return copy;
    }

    public static bool Configured {get{return File.Exists(SettingsPath(LocalRoot));}}

    public static Options Load() {return LoadFrom(LocalRoot);}
    internal static Options LoadFrom(string root) {
        var current=SettingsPath(root);
        var source=File.Exists(current) ? current : Path.Combine(root,"SnapTrans","settings.json");
        if (!File.Exists(source)) return new Options();
        var json=File.ReadAllText(source);
        var options=new JavaScriptSerializer().Deserialize<Options>(json);
        if (options==null) throw new InvalidDataException("设置文件为空。");
        if (source!=current) {
            // Copy validated JSON once, preserving unknown fields and the original DPAPI ciphertext.
            // Never replace a SnapPin file during import, even if another writer created it meanwhile.
            try {Write(current,json,false);}
            catch (IOException) {if (File.Exists(current)) return LoadFrom(root);}
            catch (UnauthorizedAccessException) {} // Keep the legacy settings usable in memory.
        }
        return options;
    }
    public void Save() {
        Write(SettingsPath(LocalRoot),new JavaScriptSerializer().Serialize(this),true);
    }
    static void Write(string path,string json,bool overwrite) {
        var folder=Path.GetDirectoryName(path);
        Directory.CreateDirectory(folder);
        var temp=Path.Combine(folder,Path.GetRandomFileName());
        var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write);
        try {
            using(file)
            using(var writer=new StreamWriter(file)) writer.Write(json);
            if (overwrite && File.Exists(path)) File.Replace(temp,path,null);
            else File.Move(temp,path);
        } finally {if (File.Exists(temp)) File.Delete(temp);}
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
