using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

static class ImageExport {
    static string Name() {return "SnapTrans-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");}

    internal static void Write(Image image,string path) {
        string ext=Path.GetExtension(path).ToLowerInvariant();
        ImageFormat format;
        if (ext==".png") format=ImageFormat.Png;
        else if (ext==".jpg" || ext==".jpeg") format=ImageFormat.Jpeg;
        else throw new ArgumentException("请选择 PNG 或 JPG 文件。");
        // Finish encoding before replacing an existing file.
        var temp=Path.Combine(Path.GetDirectoryName(path),Path.GetRandomFileName());
        var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write);
        try {
            using(stream) image.Save(stream,format);
            if (File.Exists(path)) File.Replace(temp,path,null);
            else File.Move(temp,path);
        } finally {if (File.Exists(temp)) File.Delete(temp);}
    }

    public static bool Save(Form owner,Image image) {
        using(var dialog=new SaveFileDialog {
            Title="保存截图",FileName=Name(),Filter="PNG 图片|*.png|JPEG 图片|*.jpg;*.jpeg",
            AddExtension=true,RestoreDirectory=true,OverwritePrompt=true
        }) {
            try {
                if (dialog.ShowDialog(owner)!=DialogResult.OK) return false;
                Write(image,dialog.FileName);
                return true;
            } catch(Exception ex) {MessageBox.Show(owner,"无法保存图片。\n"+ex.Message);return false;}
        }
    }

    internal static DataObject Data(Image image,MemoryStream png,string file=null) {
        var data=new DataObject();
        data.SetImage(image);
        image.Save(png,ImageFormat.Png);
        png.Position=0;
        data.SetData("PNG",false,png);
        if (file!=null) {
            using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write)) png.WriteTo(stream);
            data.SetData(DataFormats.FileDrop,true,new[]{file});
        }
        return data;
    }

    static string TransferFile() {
        var folder=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"SnapTrans","Transfers"));
        foreach(var file in folder.EnumerateFiles("SnapTrans-*.png")) {
            try {
                Guid id;
                string name=Path.GetFileNameWithoutExtension(file.Name);
                if (name.StartsWith("SnapTrans-",StringComparison.Ordinal) &&
                    Guid.TryParseExact(name.Substring("SnapTrans-".Length),"N",out id) &&
                    file.LastWriteTimeUtc<DateTime.UtcNow.AddDays(-1)) file.Delete();
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        return Path.Combine(folder.FullName,"SnapTrans-"+Guid.NewGuid().ToString("N")+".png");
    }
    public static bool Copy(Form owner,Image image,bool file=false,bool drag=false) {
        try {
            using(var png=new MemoryStream()) {
                var data=Data(image,png,file || drag ? TransferFile() : null);
                if (drag) return owner.DoDragDrop(data,DragDropEffects.Copy)==DragDropEffects.Copy;
                Clipboard.SetDataObject(data,true,5,40);
                return true;
            }
        } catch(Exception ex) {MessageBox.Show(owner,"无法复制图片，请重试。\n"+ex.Message);return false;}
    }
}
