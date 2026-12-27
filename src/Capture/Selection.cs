using System;
using System.Drawing;
using System.Windows.Forms;

enum ShotAction { Copy, CopyFile, Save, Pin, Translate }

sealed class Selection : Form {
    readonly Frame desktop;
    readonly Rectangle screen;
    Point start,current,lastMark;
    bool dragging;
    [Flags] enum Edge { None=0, Left=1, Right=2, Top=4, Bottom=8, Move=16 }
    Edge resizing;
    bool moveMode;
    Rectangle beforeResize;
    Point grip;
    const int Radius=5;
    public Rectangle Area { get; private set; }

    Ink ink=new Ink();
    ToolStrip bar;
    public Ink Marks {get{return ink;}}
    public ShotAction Action {get;private set;}

    readonly Options bindings;
    public Selection(Rectangle screen, Frame snapshot,Options options=null) {
        bindings=options ?? new Options();
        AutoScaleMode=AutoScaleMode.None;
        desktop=snapshot;
        this.screen=screen;
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;
        TopMost=true;
        SetStyle(ControlStyles.Opaque|ControlStyles.AllPaintingInWmPaint,true);
        StartPosition=FormStartPosition.Manual;
        Bounds=screen;
        Cursor=Cursors.Cross;
        KeyDown+=(s,e)=>{if (e.KeyCode==Keys.Escape) Close();};
    }
    Point Local(Point p) {return new Point(p.X-Area.X,p.Y-Area.Y);}
    public Bitmap Output() {
        var crop=desktop.Crop(Area);
        using(var g=Graphics.FromImage(crop)) ink.Paint(g);
        return crop;
    }
    public void PinSelection() {
        if (bar!=null && Enabled) Finish(ShotAction.Pin);
    }
    void Finish(ShotAction action) {
        if (action==ShotAction.Copy || action==ShotAction.CopyFile || action==ShotAction.Save) {
            using(var image=Output()) {
                if (action==ShotAction.Save) {
                    if (!ImageExport.Save(this,image)) return;
                } else if (!ImageExport.Copy(this,image,action==ShotAction.CopyFile)) return;
            }
        }
        if (action==ShotAction.Pin && ink.Drawing) ink.End(Local(PointToClient(Cursor.Position)));
        Action=action;
        DialogResult=DialogResult.OK;
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key) {
        if (key==Keys.Escape) {Close();return true;}
        if (bar!=null) {
            if (key==bindings.Undo) {ink.Undo();Invalidate(Area);return true;}
            if (key==bindings.Redo) {ink.Redo();Invalidate(Area);return true;}
            if (key==bindings.CopyImage || key==Keys.Enter) {Finish(ShotAction.Copy);return true;}
            if (key==bindings.SaveImage) {Finish(ShotAction.Save);return true;}
            if (key==bindings.CopyFile) {Finish(ShotAction.CopyFile);return true;}
            if (key==bindings.Translate) {Finish(ShotAction.Translate);return true;}
            if (key==bindings.PinSelection) {Finish(ShotAction.Pin);return true;}
        }
        return base.ProcessCmdKey(ref msg,key);
    }
    void Tools() {
        bar=new ToolStrip {Dock=DockStyle.None,GripStyle=ToolStripGripStyle.Hidden,
            BackColor=Color.White,ForeColor=PanelWindow.Ink,Cursor=Cursors.Default,
            Padding=new Padding(5,4,5,4),RenderMode=ToolStripRenderMode.System};
        bar.Font=SystemFonts.MessageBoxFont;
        moveMode=true;
        var move=new ToolStripButton("移动") {Checked=true,ToolTipText="拖动选区，保持大小不变"};
        var tools=new[]{move,new ToolStripButton("画笔"),new ToolStripButton("矩形"),new ToolStripButton("箭头")};
        foreach(var button in tools) {
            button.Click+=(s,e)=>{
                var selected=button.Checked ? move : button;
                moveMode=selected==move;
                if (!moveMode) ink.Tool=(Mark)(Array.IndexOf(tools,selected)-1);
                foreach(var item in tools) item.Checked=item==selected;
            };
            bar.Items.Add(button);
        }
        var colors=new ToolStripDropDownButton("●") {ForeColor=ink.Color};
        foreach(var color in new[]{ink.Color,Color.DodgerBlue,Color.SeaGreen,Color.Gold,Color.Black,Color.White}) {
            string name=color==Color.White ? "白色" : color==Color.Black ? "黑色" : color==Color.Gold ? "黄色" :
                color==Color.SeaGreen ? "绿色" : color==Color.DodgerBlue ? "蓝色" : "红色";
            var item=colors.DropDownItems.Add(name,null,(s,e)=>colors.ForeColor=ink.Color=color);
            item.ForeColor=color==Color.Black ? Color.White : Color.Black;
            item.BackColor=color;
        }
        bar.Items.Add(colors);
        bar.Items.Add("撤销",null,(s,e)=>{ink.Undo();Invalidate(Area);}).ToolTipText="撤销 "+Shortcut.Name(bindings.Undo);
        bar.Items.Add("重做",null,(s,e)=>{ink.Redo();Invalidate(Area);}).ToolTipText="重做 "+Shortcut.Name(bindings.Redo);
        bar.Items.Add(new ToolStripSeparator());
        bar.Items.Add("翻译",null,(s,e)=>Finish(ShotAction.Translate)).ToolTipText="翻译 "+Shortcut.Name(bindings.Translate);
        bar.Items.Add("贴图",null,(s,e)=>Finish(ShotAction.Pin)).ToolTipText="贴图 "+Shortcut.Name(bindings.PinSelection);
        bar.Items.Add("保存",null,(s,e)=>Finish(ShotAction.Save)).ToolTipText="保存 PNG 或 JPG  "+Shortcut.Name(bindings.SaveImage);
        bar.Items.Add("复制文件",null,(s,e)=>Finish(ShotAction.CopyFile)).ToolTipText="复制为 PNG 文件，可粘贴到文件夹  "+Shortcut.Name(bindings.CopyFile);
        bar.Items.Add("复制",null,(s,e)=>Finish(ShotAction.Copy)).ToolTipText="复制 "+Shortcut.Name(bindings.CopyImage);
        bar.Items.Add("取消",null,(s,e)=>Close());
        foreach(ToolStripItem button in bar.Items) {
            if (button is ToolStripSeparator) continue;
            button.Padding=new Padding(5,4,5,4);
            if (button.Text=="复制") {
                button.BackColor=PanelWindow.Accent;
                button.ForeColor=Color.White;
            }
        }
        Controls.Add(bar);
        PlaceTools();
    }
    void PlaceTools() {
        var bounds=Screen.FromPoint(PointToScreen(current)).Bounds;
        bounds.Offset(-screen.X,-screen.Y);
        var size=bar.GetPreferredSize(Size.Empty);
        bar.AutoSize=false;
        int y=Area.Bottom+10;
        if (y+size.Height>bounds.Bottom) y=Area.Top-size.Height-10;
        bar.SetBounds(Math.Max(bounds.Left,Math.Min(Area.Right,bounds.Right)-size.Width),
            Math.Max(bounds.Top,Math.Min(y,bounds.Bottom-size.Height)),size.Width,size.Height);
    }
    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        Bounds=screen;
        Activate();
    }
    Edge Hit(Point p) {
        var r=Area;
        if (p.X<r.Left-Radius || p.X>r.Right+Radius || p.Y<r.Top-Radius || p.Y>r.Bottom+Radius)
            return Edge.None;
        int l=Math.Abs(p.X-r.Left),right=Math.Abs(p.X-r.Right);
        int t=Math.Abs(p.Y-r.Top),b=Math.Abs(p.Y-r.Bottom);
        Edge edge=Edge.None;
        if (Math.Min(l,right)<=Radius) edge|=l<=right ? Edge.Left : Edge.Right;
        if (Math.Min(t,b)<=Radius) edge|=t<=b ? Edge.Top : Edge.Bottom;
        if (edge==Edge.None && moveMode && r.Contains(p)) return Edge.Move;
        return edge;
    }
    static Cursor EdgeCursor(Edge edge) {
        switch(edge) {
            case Edge.Move: return Cursors.SizeAll;
            case Edge.Left: case Edge.Right: return Cursors.SizeWE;
            case Edge.Top: case Edge.Bottom: return Cursors.SizeNS;
            case Edge.Top|Edge.Left: case Edge.Bottom|Edge.Right: return Cursors.SizeNWSE;
            case Edge.Top|Edge.Right: case Edge.Bottom|Edge.Left: return Cursors.SizeNESW;
            default: return Cursors.Cross;
        }
    }
    void Adjust(Point p) {
        int dx=p.X-grip.X,dy=p.Y-grip.Y;
        int l=beforeResize.Left,t=beforeResize.Top,r=beforeResize.Right,b=beforeResize.Bottom;
        if (resizing==Edge.Move) {
            dx=Math.Max(-l,Math.Min(ClientSize.Width-r,dx));
            dy=Math.Max(-t,Math.Min(ClientSize.Height-b,dy));
            l+=dx;r+=dx;t+=dy;b+=dy;
        }
        if ((resizing & Edge.Left)!=0) l=Math.Max(0,Math.Min(r-4,l+dx));
        if ((resizing & Edge.Right)!=0) r=Math.Min(ClientSize.Width,Math.Max(l+4,r+dx));
        if ((resizing & Edge.Top)!=0) t=Math.Max(0,Math.Min(b-4,t+dy));
        if ((resizing & Edge.Bottom)!=0) b=Math.Min(ClientSize.Height,Math.Max(t+4,b+dy));
        var next=Rectangle.FromLTRB(l,t,r,b);
        if (Area==next) return;
        ink.Shift(Area.Left-l,Area.Top-t);
        var dirty=Rectangle.Union(Area,next);
        Area=next;
        Invalidate(Rectangle.Inflate(dirty,Radius+2,Radius+2));
    }
    void EndResize() {
        resizing=Edge.None;
        Capture=false;
        PlaceTools();
        bar.Show();
    }
    protected override void OnMouseCaptureChanged(EventArgs e) {
        base.OnMouseCaptureChanged(e);
        if (!Capture && resizing!=Edge.None && !Disposing) EndResize();
    }
    void DrawGrips(Graphics g) {
        var r=Area;
        int middleX=r.Left+r.Width/2,middleY=r.Top+r.Height/2;
        using(var pen=new Pen(PanelWindow.Accent)) {
            foreach(int x in new[]{r.Left,middleX,r.Right})
                foreach(int y in new[]{r.Top,middleY,r.Bottom}) {
                    if (x==middleX && (y==middleY || r.Width<24)) continue;
                    if (y==middleY && r.Height<24) continue;
                    g.FillRectangle(Brushes.White,x-3,y-3,7,7);
                    g.DrawRectangle(pen,x-3,y-3,6,6);
                }
        }
    }
    protected override void OnMouseDown(MouseEventArgs e) {
        if(e.Button!=MouseButtons.Left) {Close();return;}
        if (bar!=null) {
            resizing=Hit(e.Location);
            if (e.Clicks>1 && Area.Contains(e.Location) && (resizing==Edge.Move || resizing==Edge.None)) {
                if (!moveMode) ink.DiscardClick();
                resizing=Edge.None;
                Finish(ShotAction.Copy);
                return;
            }
            if (resizing!=Edge.None) {
                beforeResize=Area;
                grip=e.Location;
                Cursor=EdgeCursor(resizing);
                bar.Hide();
                Capture=true;
                return;
            }
            if (!Area.Contains(e.Location)) {
                bar.Dispose();bar=null;
                ink=new Ink();
                Area=Rectangle.Empty;
                Invalidate();
            } else {
                Capture=true;
                lastMark=e.Location;
                ink.Begin(Local(lastMark));
                Invalidate(Rectangle.Intersect(Area,Rectangle.Inflate(new Rectangle(lastMark,Size.Empty),4,4)));
                return;
            }
        }
        dragging=Capture=true;
        start=current=e.Location;
    }
    static Rectangle Between(Point a,Point b) {
        return Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y));
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        if (resizing!=Edge.None) {Adjust(e.Location);return;}
        if (bar!=null && !ink.Drawing) Cursor=EdgeCursor(Hit(e.Location));
        if (ink.Drawing) {
            ink.Move(Local(e.Location));
            // Freehand strokes only change near the newest line segment.
            var dirty=Rectangle.Inflate(Between(lastMark,e.Location),5,5);
            Invalidate(ink.Tool==Mark.Pen ? Rectangle.Intersect(Area,dirty) : Area);
            lastMark=e.Location;
            return;
        }
        if (!dragging || e.Location==current) return;
        // Changing one corner affects just two strips, even when crossing the anchor.
        var corner=new Point(e.X,current.Y);
        Invalidate(Rectangle.Inflate(Between(current,new Point(e.X,start.Y)),2,2));
        Invalidate(Rectangle.Inflate(Between(corner,new Point(start.X,e.Y)),2,2));
        current=e.Location;
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        if (resizing!=Edge.None) {
            Adjust(e.Location);
            current=e.Location;
            EndResize();
            Cursor=EdgeCursor(Hit(current));
            return;
        }
        if (ink.Drawing) {ink.End(Local(e.Location));Capture=false;Invalidate(Area);return;}
        if (!dragging) return;
        dragging=Capture=false;
        Area=Rectangle.Intersect(ClientRectangle,Between(start,e.Location));
        if (Area.Width<4 || Area.Height<4) {Close();return;}
        current=e.Location;
        Tools();
        Cursor=EdgeCursor(Hit(current));
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e) {
        var box=bar==null ? Between(start,current) : Area;
        var clip=e.ClipRectangle;
        var inside=Rectangle.Intersect(clip,box);
        var dc=e.Graphics.GetHdc();
        try {
            if (inside.Width<=0 || inside.Height<=0) desktop.Draw(dc,clip,true);
            else {
                desktop.Draw(dc,inside,false);
                desktop.Draw(dc,Rectangle.FromLTRB(clip.Left,clip.Top,clip.Right,inside.Top),true);
                desktop.Draw(dc,Rectangle.FromLTRB(clip.Left,inside.Bottom,clip.Right,clip.Bottom),true);
                desktop.Draw(dc,Rectangle.FromLTRB(clip.Left,inside.Top,inside.Left,inside.Bottom),true);
                desktop.Draw(dc,Rectangle.FromLTRB(inside.Right,inside.Top,clip.Right,inside.Bottom),true);
            }
        } finally {e.Graphics.ReleaseHdc(dc);}
        if (bar!=null) {
            var state=e.Graphics.Save();
            e.Graphics.IntersectClip(Area);
            e.Graphics.TranslateTransform(Area.X,Area.Y);
            ink.Paint(e.Graphics);
            e.Graphics.Restore(state);
            box.Inflate(1,1);
        }
        if ((dragging || bar!=null) && box.Width>0 && box.Height>0)
            using (var pen=new Pen(Color.FromArgb(42,221,184),2)) e.Graphics.DrawRectangle(pen,box);
        if (bar!=null) DrawGrips(e.Graphics);
    }
}
