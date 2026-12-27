using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;

sealed class Result : PanelWindow {
    readonly CancellationTokenSource stop=new CancellationTokenSource();
    readonly Rectangle anchor;
    readonly Action configure;
    readonly TextBox body;
    readonly ToolTip tip=new ToolTip();
    readonly float scale;
    bool ready,adjusted,failed;
    int hover;
    static int points=12;
    readonly string fontName;
    readonly Options bindings;
    Font contentFont;
    int Px(int value) {return (int)Math.Round(value*scale);}
    int Header {get {return Px(38);}}
    Rectangle ButtonBox(int index) {return new Rectangle(Width-Px(10+index*32),Px(6),Px(28),Px(28));}

    public Result(Rectangle area,Action settings,string translationFont="",Options options=null) : base("SnapPin",280,100) {
        bindings=options ?? new Options();
        fontName=translationFont;
        anchor=area;
        configure=settings;
        TopMost=true;
        ShowInTaskbar=false;
        FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;
        DoubleBuffered=true;
        ResizeRedraw=true;
        using(var g=CreateGraphics()) scale=g.DpiX/96f;
        MinimumSize=new Size(Px(196),Px(86));
        body=new TextBox {Multiline=true,ReadOnly=true,WordWrap=true,BorderStyle=BorderStyle.None,
            BackColor=Color.White,ForeColor=Ink,TabStop=false,ShortcutsEnabled=true};
        Controls.Add(body);
        body.MouseWheel+=(s,e)=>{
            if ((ModifierKeys&Keys.Control)==0) return;
            var wheel=e as HandledMouseEventArgs;
            if (wheel!=null) wheel.Handled=true;
            Zoom(Math.Sign(e.Delta));
        };
        ChangeFont();
        Present("正在识别…",false,false);
        ResizeEnd+=(s,e)=>adjusted=true;
        FormClosed+=(s,e)=>stop.Cancel();
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            tip.Dispose();
            if (contentFont!=null) contentFont.Dispose();
            stop.Dispose();
        }
        base.Dispose(disposing);
    }
    void ChangeFont() {
        var old=contentFont;
        body.Font=contentFont=TranslationFonts.Create(fontName,points,Font);
        if (old!=null) old.Dispose();
        MinimumSize=new Size(Px(196),Header+body.Font.Height+Px(20));
    }
    void Zoom(int delta) {
        points=Math.Min(24,Math.Max(9,points+delta));
        ChangeFont();
        if (adjusted) LayoutText();
        else Fit();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key) {
        if (Shortcut.Matches(bindings.ZoomIn,key,ShortcutScope.Result)) {Zoom(1);return true;}
        if (Shortcut.Matches(bindings.ZoomOut,key,ShortcutScope.Result)) {Zoom(-1);return true;}
        if (ready && Shortcut.Matches(bindings.CopyText,key,ShortcutScope.Result)) {Copy(true);return true;}
        if (key==(Keys.Control|Keys.C)) return true;
        if (key==Keys.Escape) {Close();return true;}
        return base.ProcessCmdKey(ref msg,key);
    }
    void Copy(bool selection=false) {
        try {Clipboard.SetText(selection && body.SelectionLength>0 ? body.SelectedText : body.Text);tip.Show("已复制",this,Width-Px(90),Header,900);}
        catch {tip.Show("剪贴板正忙",this,Width-Px(110),Header,1200);}
    }

    internal void Present(string value,bool translated,bool error) {
        ready=translated;
        failed=error;
        body.Text=value.Replace("\r\n","\n").Replace("\n","\r\n");
        body.ForeColor=translated ? Ink : Color.FromArgb(84,99,115);
        body.Select(0,0);
        if (!adjusted) Fit();
        else LayoutText();
        Invalidate();
    }
    int TextHeight(int width) {
        var measured=TextRenderer.MeasureText(body.Text,body.Font,new Size(Math.Max(1,width),int.MaxValue),
            TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding);
        return Math.Max(body.Font.Height,measured.Height);
    }
    void Fit() {
        var work=Screen.FromRectangle(adjusted ? Bounds : anchor).WorkingArea;
        int maxWidth=Math.Min(Px(610),work.Width-Px(28));
        int maxHeight=(int)(work.Height*0.68);
        int pad=Px(36);
        int natural=TextRenderer.MeasureText(body.Text,body.Font,new Size(int.MaxValue,int.MaxValue),
            TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.TextBoxControl).Width;
        int width=Math.Min(maxWidth,Math.Max(MinimumSize.Width,natural+pad+Px(10)));
        int height=Math.Min(maxHeight,Header+TextHeight(width-pad-Px(6))+Px(22));
        Size=new Size(width,height);
        LayoutText();
        // The native edit control may wrap differently from DrawText, especially for CJK punctuation.
        int needed=Header+LinesHeight()+Px(22);
        if (needed>Height && Height<maxHeight) Height=Math.Min(maxHeight,needed);
        int x=adjusted ? Left : anchor.Left;
        int y=adjusted ? Top : anchor.Bottom+Px(8);
        if (!adjusted && y+Height>work.Bottom) y=anchor.Top-Height-Px(8);
        Location=new Point(Math.Max(work.Left,Math.Min(x,work.Right-Width)),
            Math.Max(work.Top,Math.Min(y,work.Bottom-Height)));
    }
    int LinesHeight() {
        return (body.GetLineFromCharIndex(body.TextLength)+1)*body.Font.Height;
    }
    void LayoutText() {
        if (body==null || contentFont==null) return;
        body.SetBounds(Px(18),Header,Math.Max(1,Width-Px(36)),Math.Max(1,Height-Header-Px(14)));

        if (body.ScrollBars==ScrollBars.Vertical && TextHeight(body.Width)<=body.Height)
            body.ScrollBars=ScrollBars.None;
        body.ScrollBars=LinesHeight()>body.Height ? ScrollBars.Vertical : ScrollBars.None;
    }
    protected override void OnResize(EventArgs e) {
        base.OnResize(e);
        LayoutText();
    }

    // Native hit testing gives all eight sizing directions and normal window dragging.
    internal int Hit(Point p) {
        int edge=Px(6);
        bool l=p.X<edge,r=p.X>=Width-edge,t=p.Y<edge,b=p.Y>=Height-edge;
        if(p.X>=Width-Px(15) && p.Y>=Height-Px(15)) return 17;
        if(t) return l ? 13 : r ? 14 : 12;
        if(b) return l ? 16 : r ? 17 : 15;
        if(l) return 10;
        if(r) return 11;
        if (ButtonBox(1).Contains(p) || ButtonBox(2).Contains(p)) return 1;
        return 2;
    }
    protected override void WndProc(ref Message m) {
        if (m.Msg==0x84 && scale>0) {
            long xy=m.LParam.ToInt64();
            m.Result=(IntPtr)Hit(PointToClient(new Point((short)xy,(short)(xy>>16))));
            return;
        }
        if (m.Msg==0xA3 && m.WParam.ToInt32()==2) {adjusted=false;Fit();return;}
        base.WndProc(ref m);
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        int next=ButtonBox(1).Contains(e.Location) ? 1 : ButtonBox(2).Contains(e.Location) ? 2 : 0;
        if (hover==next) return;
        hover=next;
        Cursor=hover==0 ? Cursors.Default : Cursors.Hand;
        tip.SetToolTip(this,hover==1 ? "关闭  Esc" : hover==2 ? (ready ? "复制译文  "+Shortcut.Name(bindings.CopyText) : "设置") : "");
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) {hover=0;Cursor=Cursors.Default;Invalidate();}
    protected override void OnMouseClick(MouseEventArgs e) {
        if (e.Button!=MouseButtons.Left) return;
        if (ButtonBox(1).Contains(e.Location)) Close();
        else if (ButtonBox(2).Contains(e.Location)) {
            if (ready) Copy();
            else { Close();configure(); }
        }
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;
        using(var outline=new Pen(Color.FromArgb(189,205,213))) g.DrawRectangle(outline,0,0,Width-1,Height-1);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var dot=new SolidBrush(failed ? Color.DarkOrange : Accent)) g.FillEllipse(dot,Px(18),Px(17),Px(7),Px(7));
        TextRenderer.DrawText(g,"SnapPin",Font,new Rectangle(Px(30),Px(5),Px(96),Px(30)),Accent,
            TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
        for(int i=1;i<=2;i++) {
            var rect=ButtonBox(i);
            if (i==hover) using(var brush=new SolidBrush(Color.FromArgb(232,244,243))) g.FillEllipse(brush,rect);
            var state=g.Save();
            g.TranslateTransform(rect.Left,rect.Top);
            g.ScaleTransform(scale,scale);
            using(var pen=new Pen(Color.FromArgb(74,95,110),1.5f)) {
                if (i==1) {g.DrawLine(pen,9,9,19,19);g.DrawLine(pen,9,19,19,9);}
                else if (ready) {
                    g.DrawRectangle(pen,11,11,10,11);
                    g.DrawLines(pen,new[]{new Point(8,17),new Point(7,17),new Point(7,7),new Point(17,7),new Point(17,8)});
                } else for(int x=8;x<=20;x+=6) g.DrawEllipse(pen,x-1,13,2,2);
            }
            g.Restore(state);
        }
        using(var grip=new Pen(Color.FromArgb(165,180,190)))
            for(int i=5;i<14;i+=4) g.DrawLine(grip,Width-Px(i),Height-Px(4),Width-Px(4),Height-Px(i));
    }

    public async Task Run(Bitmap image,Options options) {
        try {
            string text;
            using(image) text=await Task.Run(()=>Reader.Read(image,options.Language,options.Reflow));
            if (IsDisposed) return;
            if (text=="") {Present("没有识别到文字，请确认识别语言并重新框选。",false,true);return;}
            if (String.IsNullOrEmpty(options.Secret)) {Present("已识别文字，请在设置中填写 API Key。",false,true);return;}
            Present("正在翻译…",false,false);
            var value=await Google.Translate(text,options.GetKey(),stop.Token,options.Language);
            if (!IsDisposed) Present(value,true,false);
        } catch(Exception ex) { if (!IsDisposed) Present(Problem(ex),false,true); }
    }
}
