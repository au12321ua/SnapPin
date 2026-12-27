using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;

sealed class Pins : IDisposable {
    readonly List<Pin> windows=new List<Pin>();
    readonly List<string> groups=new List<string>{"默认"};
    readonly Action<Bitmap,Rectangle> translate;
    public Options Bindings=new Options();
    public string Current {get;private set;}
    public bool Hidden {get;private set;}
    public Pins(Action<Bitmap,Rectangle> translate) {
        this.translate=translate;
        Current=groups[0];
    }

    public Pin Add(Bitmap image,Rectangle area,Ink marks=null) {
        Pin pin;
        try {pin=new Pin(this,image,area,translate,marks ?? new Ink()) {Group=Current};}
        catch {image.Dispose();throw;}
        windows.Add(pin);
        pin.FormClosed+=(s,e)=>windows.Remove(pin);
        Switch(Current);
        return pin;
    }
    public void Paste() {
        try {
            using(var image=Clipboard.GetImage()) {
                if (image==null) {MessageBox.Show("剪贴板里没有图片。","SnapPin");return;}
                var work=Screen.FromPoint(Cursor.Position).WorkingArea;
                double scale=Math.Min(1,Math.Min(work.Width*.85/image.Width,work.Height*.85/image.Height));
                int w=Math.Max(1,(int)(image.Width*scale)),h=Math.Max(1,(int)(image.Height*scale));
                Add(new Bitmap(image),new Rectangle(work.X+(work.Width-w)/2,work.Y+(work.Height-h)/2,w,h));
            }
        } catch(Exception ex) {MessageBox.Show("无法读取剪贴板图片。\n"+ex.Message);}
    }
    void Refresh() {
        foreach(var pin in windows) pin.Visible=!Hidden && pin.Group==Current;
    }
    public void Toggle() {Hidden=!Hidden;Refresh();}
    public void Switch(string group) {
        if (!groups.Contains(group)) groups.Add(group);
        Current=group;
        Hidden=false;
        Refresh();
    }
    public void Move(Pin pin,string group) {
        if (!groups.Contains(group)) groups.Add(group);
        pin.Group=group;
        Refresh();
    }
    void CreateGroup(Pin target) {
        using(var dialog=new Form {Text="新建贴图组",FormBorderStyle=FormBorderStyle.FixedDialog,
            StartPosition=FormStartPosition.CenterScreen,ClientSize=new Size(300,92),
            TopMost=true,MaximizeBox=false,MinimizeBox=false}) {
            var input=new TextBox {MaxLength=32,Left=12,Top=12,Width=276};
            var ok=new Button {Text=target==null ? "创建并切换" : "创建并移入",DialogResult=DialogResult.OK,
                Left=172,Top=48,Width=116,Height=32,Enabled=false};
            input.TextChanged+=(s,e)=>ok.Enabled=input.Text.Trim().Length>0 && !groups.Contains(input.Text.Trim());
            dialog.Controls.Add(input);
            dialog.Controls.Add(ok);
            dialog.AcceptButton=ok;
            dialog.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape) dialog.Close();};
            dialog.KeyPreview=true;
            if (dialog.ShowDialog()!=DialogResult.OK) return;
            if (target==null) Switch(input.Text.Trim());
            else Move(target,input.Text.Trim());
        }
    }
    public void Menu(ToolStripMenuItem menu,Pin target=null) {
        while(menu.DropDownItems.Count>0) menu.DropDownItems[0].Dispose();
        foreach(var group in groups) {
            var label=group.Replace("&","&&")+"    ("+windows.Count(p=>p.Group==group)+")";
            var item=new ToolStripMenuItem(label) {Checked=group==(target==null ? Current : target.Group)};
            item.Click+=(s,e)=>{if(target==null) Switch(group);else Move(target,group);};
            menu.DropDownItems.Add(item);
        }
        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add("新建贴图组…",null,(s,e)=>CreateGroup(target));
        if (target==null && groups.Count>1 && !windows.Any(p=>p.Group==Current))
            menu.DropDownItems.Add("删除当前空组",null,(s,e)=>{groups.Remove(Current);Switch(groups[0]);});
    }
    public void Dispose() {
        foreach(var pin in windows.ToArray()) pin.Dispose();
        windows.Clear();
    }
}

sealed class Pin : Form {
    readonly Bitmap image;
    readonly Ink ink;
    readonly Action<Bitmap,Rectangle> translate;
    Point anchor;
    bool moving,editing,exporting;
    readonly Timer settle=new Timer {Interval=110};
    double zoom;
    public string Group;
    readonly Pins owner;
    public Pin(Pins owner,Bitmap image,Rectangle area,Action<Bitmap,Rectangle> translate,Ink marks) {
        this.owner=owner;
        ink=marks;
        ink.Tool=Mark.Pen;
        this.image=image;
        this.translate=translate;
        FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None;
        ShowInTaskbar=false;
        TopMost=true;
        DoubleBuffered=true;
        ResizeRedraw=true;
        SetStyle(ControlStyles.Opaque,true);
        zoom=area.Width/(double)image.Width;
        settle.Tick+=(s,e)=>{settle.Stop();Invalidate();};
        Bounds=area;
        Cursor=Cursors.SizeAll;
        var menu=ContextMenuStrip=new ContextMenuStrip();
        Command("复制图片",o=>o.CopyImage,()=>Copy());
        Command("翻译图片",o=>o.Translate,Translate);
        var pen=Command("画笔",o=>o.Pen,()=>Edit(!editing));
        Command("撤销",o=>o.Undo,()=>{ink.Undo();Invalidate();});
        Command("重做",o=>o.Redo,()=>{ink.Redo();Invalidate();});
        Command("保存图片…",o=>o.SaveImage,SaveImage);
        Command("复制为 PNG 文件",o=>o.CopyFile,()=>Copy(true));
        menu.Items.Add("按住 Ctrl 拖出图片").Enabled=false;
        menu.Items.Add("恢复原始大小",null,(s,e)=>ResizeAt(new Point(Width/2,Height/2),1));
        var move=new ToolStripMenuItem("移动到贴图组");
        menu.Items.Add(move);
        menu.Opening+=(s,e)=>{pen.Checked=editing;owner.Menu(move,this);};
        Command("隐藏本组",o=>(Keys)o.Toggle,owner.Toggle);
        menu.Items.Add("关闭贴图    Esc",null,(s,e)=>Close());
    }
    ToolStripMenuItem Command(string title,Func<Options,Keys> binding,Action run) {
        var item=new ToolStripMenuItem(title,null,(s,e)=>run());
        ContextMenuStrip.Items.Add(item);
        ContextMenuStrip.Opening+=(s,e)=>item.ShortcutKeyDisplayString=Shortcut.Name(binding(owner.Bindings));
        return item;
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override void Dispose(bool disposing) {
        if (disposing) {
            settle.Dispose();
            image.Dispose();
            if (ContextMenuStrip!=null) ContextMenuStrip.Dispose();
        }
        base.Dispose(disposing);
    }
    void Edit(bool value) {
        editing=value;
        Cursor=editing ? Cursors.Cross : Cursors.SizeAll;
        Invalidate();
    }
    public Bitmap Output() {return ink.Render(image);}
    void Copy(bool file=false,bool drag=false) {
        using(var copy=Output()) ImageExport.Copy(this,copy,file,drag);
    }
    void SaveImage() {using(var copy=Output()) ImageExport.Save(this,copy);}
    void Translate() {translate(Output(),Bounds);}
    protected override bool ProcessCmdKey(ref Message msg,Keys key) {
        var keys=owner.Bindings;
        if (key==keys.CopyImage) Copy();
        else if (key==keys.CopyFile) Copy(true);
        else if (key==keys.SaveImage) SaveImage();
        else if (key==keys.Translate) Translate();
        else if (key==keys.Undo) {ink.Undo();Invalidate();}
        else if (key==keys.Redo) {ink.Redo();Invalidate();}
        else if (key==keys.Pen) Edit(!editing);
        else if (key==Keys.Escape) {if (editing) Edit(false);else Close();}
        else return base.ProcessCmdKey(ref msg,key);
        return true;
    }
    Point Pixel(Point p) {
        return new Point((int)(p.X*(double)image.Width/Width),(int)(p.Y*(double)image.Height/Height));
    }
    protected override void OnMouseDown(MouseEventArgs e) {
        base.OnMouseDown(e);
        if (e.Button!=MouseButtons.Left) return;
        if ((ModifierKeys & Keys.Control)!=0) {exporting=true;anchor=e.Location;}
        else if (editing) ink.Begin(Pixel(e.Location));
        else {moving=true;anchor=e.Location;}
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        if (exporting && (Math.Abs(e.X-anchor.X)>SystemInformation.DragSize.Width/2 ||
            Math.Abs(e.Y-anchor.Y)>SystemInformation.DragSize.Height/2)) {
            exporting=false;
            Capture=false;
            Copy(true,true);
            return;
        }
        if (moving) Location=new Point(Left+e.X-anchor.X,Top+e.Y-anchor.Y);
        if (ink.Drawing) {ink.Move(Pixel(e.Location));Invalidate();}
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        if (e.Button==MouseButtons.Left) {
            exporting=moving=false;
            ink.End(Pixel(e.Location));
            Invalidate();
        }
        base.OnMouseUp(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e) {
        if (!Capture) exporting=moving=false;
        if (ink.Drawing && !Capture) {ink.End(Pixel(PointToClient(Cursor.Position)));Invalidate();}
        base.OnMouseCaptureChanged(e);
    }
    protected override void OnMouseWheel(MouseEventArgs e) {
        if ((ModifierKeys & Keys.Control)!=0) Opacity=Math.Max(.2,Math.Min(1,Opacity+Math.Sign(e.Delta)*.1));
        else ResizeAt(e.Location,zoom*Math.Pow(1.15,e.Delta/120.0));
    }
    internal void ResizeAt(Point p,double scale) {
        // Limit the double-buffer allocation even for large clipboard images.
        double maxScale=Math.Min(12,Math.Sqrt(24000000.0/image.Width/image.Height));
        maxScale=Math.Min(maxScale,16000.0/Math.Max(image.Width,image.Height));
        scale=Math.Min(Math.Max(1,maxScale),Math.Max(.02,scale));
        int w=Math.Max(1,(int)Math.Round(image.Width*scale)),h=Math.Max(1,(int)Math.Round(image.Height*scale));
        if (Math.Max(w,h)<32 && scale<1) return;
        zoom=scale;
        if (w==Width && h==Height) return;
        settle.Stop();
        settle.Start();
        SetBounds(Left+p.X-(int)Math.Round(p.X*(double)w/Width),Top+p.Y-(int)Math.Round(p.Y*(double)h/Height),w,h);
        // Paint the whole new client area before the next wheel event, including on shrink.
        Invalidate();
        Update();
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;
        var state=g.Save();
        if (!settle.Enabled || !ZoomPreview.Draw(g,image,ClientSize)) {
            if (Image.IsAlphaPixelFormat(image.PixelFormat)) g.Clear(BackColor);
            if (settle.Enabled) {
                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
            }
            g.DrawImage(image,ClientRectangle);
        }
        g.Restore(state);
        state=g.Save();
        g.ScaleTransform(Width/(float)image.Width,Height/(float)image.Height);
        ink.Paint(g);
        g.Restore(state);
        using(var pen=new Pen(editing ? Color.Crimson : PanelWindow.Accent))
            g.DrawRectangle(pen,0,0,Width-1,Height-1);
        base.OnPaint(e);
    }
}
