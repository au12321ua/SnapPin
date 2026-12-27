using System;
using System.Drawing;
using System.Windows.Forms;
using System.Net.Http;

class PanelWindow : Form {
    public static readonly Color Ink = Color.FromArgb(24,42,64), Accent = Color.FromArgb(0,111,102);
    public PanelWindow(string title,int w,int h) {
        Text = title;
        Icon = SnapPin.AppIcon;
        AutoScaleMode = AutoScaleMode.None;
        Font = new Font("Microsoft YaHei UI",10,FontStyle.Regular,GraphicsUnit.Point);
        BackColor = Color.White;
        ForeColor = Ink;
        ClientSize = new Size(w,h);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;
        KeyDown += (s,e) => { if (e.KeyCode == Keys.Escape) Close(); };
    }
    protected T Put<T>(T item,int x,int y,int w,int h) where T:Control {
        item.SetBounds(x,y,w,h);
        Controls.Add(item);
        return item;
    }
    protected Label Caption(string text,int y,int height) {
        return Put(new Label {Text=text,TextAlign=ContentAlignment.MiddleLeft},22,y,ClientSize.Width-44,height);
    }
    protected Button ActionButton(string title,int x,int y,int width,bool primary,EventHandler click) {
        var b = Put(new Button {Text=title,FlatStyle=FlatStyle.Flat,
            BackColor=primary ? Accent : Color.FromArgb(236,244,245),
            ForeColor=primary ? Color.White : Ink, Cursor=Cursors.Hand},x,y,width,36);
        b.FlatAppearance.BorderSize=0;
        b.Click+=click;
        return b;
    }
    protected void ScaleForDisplay() {
        using (var g = CreateGraphics()) {
            float factor = g.DpiX/96f;
            Scale(new SizeF(factor,factor));
        }
    }
    protected static string Problem(Exception e) {
        if (e is OperationCanceledException) return "请求超时，请检查网络。";
        if (e is HttpRequestException) return "无法连接 Google 翻译，请检查网络或代理。";
        return e.Message;
    }
}
