using System;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Web.Script.Serialization;

static class Tests {
    static void Check(bool condition,string name) {
        if(!condition) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }

    static void Mouse(Form selection, string action, int x, int y) {
        selection.GetType().GetMethod("OnMouse"+action,BindingFlags.Instance|BindingFlags.NonPublic)
            .Invoke(selection,new object[]{new MouseEventArgs(MouseButtons.Left,1,x,y,0)});
    }

    static void Preview(Form card,string name) {
        using(var bitmap=new Bitmap(card.Width,card.Height)) {
            card.DrawToBitmap(bitmap,new Rectangle(Point.Empty,card.Size));
            bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png"));
        }
    }
    static string ReadSample(Bitmap image,bool reflow=true) {
        // OCR runs off the UI thread in the app. Do the same even after creating a form.
        var task=System.Threading.Tasks.Task.Run(()=>Reader.Read(image,"en-US",reflow));
        if (!task.Wait(TimeSpan.FromSeconds(30))) throw new TimeoutException("OCR timeout");
        return task.GetAwaiter().GetResult();
    }
    static void TestParagraphs() {
        var lines=new[]{new TextLine("星の光が海の向こうから",0,0,200,20),
                        new TextLine("ゆっくり届いてくる。",0,30,200,20)};
        Check(Reader.Format(lines,"ja-JP",true)=="星の光が海の向こうから\nゆっくり届いてくる。","non-English skips English reflow");
        Check(new JavaScriptSerializer().Deserialize<Options>("{}").Reflow,"existing settings use reflow");
        Check(Paragraphs.Join(new TextLine("A chapter",0,0,100,20),
            new TextLine("This example includes a long descrip-",0,32,410,20),
            new TextLine("tion of real-",0,64,160,20),
            new TextLine("time translation.",0,96,200,20),
            new TextLine("1. First point",0,128,140,20),
            new TextLine("2. Second point",0,160,160,20))==
            "A chapter\nThis example includes a long description of real-time translation.\n1. First point\n2. Second point","heading, hyphenation and lists");
        using(var image=new Bitmap(850,240))
        using(var g=Graphics.FromImage(image))
        using(var font=new Font("Arial",21)) {
            g.Clear(Color.White);
            g.DrawString("This sentence continues on the next",font,Brushes.Black,10,10);
            g.DrawString("line and should stay together.",font,Brushes.Black,10,52);
            g.DrawString("Another paragraph starts here.",font,Brushes.Black,10,147);
            var raw=ReadSample(image,false);
            var flow=ReadSample(image,true);
            Console.WriteLine(raw.Replace("\n"," | ")+" => "+flow.Replace("\n"," | "));
            Check(raw.Split('\n').Length==3 && flow.Split('\n').Length==2 &&
                flow.Contains("next line") && flow.Contains("\nAnother"),"real OCR wrapped line and paragraph gap");
        }
    }
    static void TestLanguages() {
        var en=new OcrLanguage("en-GB","English");
        var ja=new OcrLanguage("ja-JP","日本語");
        var ko=new OcrLanguage("ko-KR","한국어");
        var available=OcrLanguage.Filter(ja,en,ko,new OcrLanguage("EN-gb","Duplicate"),
            new OcrLanguage("zh-Hans-CN","简体中文"),new OcrLanguage("ZH-Hant-TW","繁體中文"),
            new OcrLanguage("yue-HK","粤语"));
        Check(available.Length==3 && OcrLanguage.Choose(available,"ja-JP")==ja,"filter Chinese and restore selection");
        Check(OcrLanguage.Choose(available,"en-US")==en && OcrLanguage.Choose(new[]{ko},"en-US")==ko,"regional and missing language fallback");
        var none=OcrLanguage.Filter(new OcrLanguage("zh-CN","中文"));
        Check(OcrLanguage.Choose(none,"en-US")==null,"no supported language");
        using(var empty=new Settings(new Options(),n=>null,none)) {
            Check(!empty.Controls["language"].Enabled,"empty settings");
        }
        Options next=null;
        using(var window=new Settings(new Options(),n=>{next=n;return null;},available)) {
            var list=(ComboBox)window.Controls["language"];
            var reflow=window.Controls.OfType<CheckBox>().Single();
            Check(list.SelectedItem==en && reflow.Enabled,"English selected");
            list.SelectedItem=ja;
            Check(!reflow.Enabled,"Japanese preserves line breaks");
            var save=window.Controls.OfType<Button>().Single(b=>b.Text.StartsWith("保存"));
            typeof(Button).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(save,new object[]{EventArgs.Empty});
            Check(next.Language=="ja-JP" && next.Reflow,"save selected language");
        }
        using(var request=Google.Request("こんにちは","test",next.Language)) {
            var body=request.Content.ReadAsStringAsync().Result;
            Check(body.Contains("\"source\":\"ja\"") && body.Contains("\"target\":\"zh-CN\""),"Japanese to Simplified Chinese");
        }
        Console.WriteLine("Local OCR: "+string.Join(", ",OcrLanguage.Installed().Select(l=>l.Tag)));
    }

    static void TestExport(Bitmap output) {
        var folder=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")));
        var png=Path.Combine(folder.FullName,"截图.png");
        var jpg=Path.Combine(folder.FullName,"截图.jpg");
        try {
            using(var stream=new MemoryStream()) {
                var data=ImageExport.Data(output,stream);
                Check(data.ContainsImage() && data.GetImage().Size==output.Size && !data.ContainsFileDropList(),"image copy without files");
                using(var decoded=new Bitmap((Stream)data.GetData("PNG")))
                    Check(decoded.Size==output.Size && decoded.GetPixel(195,102).G<150,"clipboard PNG includes ink");
            }
            using(var stream=new MemoryStream()) {
                var data=ImageExport.Data(output,stream,png);
                Check(data.GetFileDropList()[0]==png && data.ContainsImage(),"file drop with bitmap fallback");
                using(var decoded=new Bitmap(png)) Check(decoded.Size==output.Size,"file drop PNG");
            }
            ImageExport.Write(output,png);
            ImageExport.Write(output,jpg);
            using(var decoded=new Bitmap(png)) Check(decoded.GetPixel(195,102).G<150,"replace PNG with annotations");
            using(var decoded=new Bitmap(jpg)) Check(decoded.Size==output.Size &&
                decoded.RawFormat.Guid==System.Drawing.Imaging.ImageFormat.Jpeg.Guid,"save JPEG");
        } finally {
            File.Delete(png);
            File.Delete(jpg);
            folder.Delete();
        }
    }

    static void TestRapidZoom() {
        using(var pins=new Pins((bitmap,area)=>bitmap.Dispose())) {
            var image=new Bitmap(1920,1080,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
            using(var g=Graphics.FromImage(image)) {
                g.Clear(Color.White);
                g.FillRectangle(Brushes.Navy,800,450,320,180);
                g.FillRectangle(Brushes.Red,20,20,100,100);
            }
            using(var preview=new Bitmap(960,540,System.Drawing.Imaging.PixelFormat.Format32bppRgb)) {
                using(var g=Graphics.FromImage(preview))
                    Check(ZoomPreview.Draw(g,image,preview.Size),"fast opaque preview available");
                Check(preview.GetPixel(30,30).G==0 && preview.GetPixel(30,30).R==255 &&
                    preview.GetPixel(480,270).B==128 && preview.GetPixel(30,510).G==255,
                    "zoom preview preserves orientation, colors and scale");
            }
            var pin=pins.Add(image,new Rectangle(0,0,1920,1080));
            var wheel=typeof(Pin).GetMethod("OnMouseWheel",BindingFlags.Instance|BindingFlags.NonPublic);
            var original=pin.Bounds;
            int frames=0;
            pin.Paint+=(sender,e)=>frames++;
            var watch=System.Diagnostics.Stopwatch.StartNew();
            for(int i=0;i<24;i++) {
                wheel.Invoke(pin,new object[]{new MouseEventArgs(MouseButtons.None,0,0,0,i%8<4 ? -120 : 120)});
            }
            watch.Stop();
            Console.WriteLine("1080p wheel burst: {0} paints, {1} ms",frames,watch.ElapsedMilliseconds);
            Check(frames>=24 && pin.Bounds==original,"rapid wheel redraw and zoom round trip");
        }
    }

    static void DragEdge(Selection editor,int x,int y,int dx,int dy) {
        Mouse(editor,"Down",x,y);
        Mouse(editor,"Move",x+dx,y+dy);
        Mouse(editor,"Up",x+dx,y+dy);
    }
    static void TestEdges(Selection editor) {
        var original=editor.Area;
        for(int i=-1;i<=1;i++) for(int j=-1;j<=1;j++) {
            if (i==0 && j==0) continue;
            int x=385+285*i,y=145+95*j;
            DragEdge(editor,x,y,i*9,j*7);
            var expected=Rectangle.FromLTRB(100+Math.Min(0,i*9),50+Math.Min(0,j*7),
                670+Math.Max(0,i*9),240+Math.Max(0,j*7));
            Check(editor.Area==expected,"resize edge "+i+","+j);
            using(var crop=editor.Output())
                Check(crop.GetPixel(145-expected.Left,130-expected.Top).G<100,"ink stays aligned");
            DragEdge(editor,x+i*9,y+j*7,-i*9,-j*7);
            Check(editor.Area==original,"restore selection");
        }
        DragEdge(editor,102,52,-1,-1);
        Check(editor.Area==new Rectangle(99,49,571,191),"one pixel adjustment without snapping");
        DragEdge(editor,99,49,-200,-200);
        Check(editor.Area.Location==Point.Empty,"resize clamps to desktop");
        DragEdge(editor,0,0,100,50);
        DragEdge(editor,670,240,-800,-300);
        Check(editor.Area.Size==new Size(4,4),"resize minimum");
        DragEdge(editor,104,54,566,186);
        using(var crop=editor.Output())
            Check(editor.Area==original && crop.GetPixel(45,80).G<100,"expand restores hidden ink");
    }

    static void TestScreenshots() {
        var serializer=new JavaScriptSerializer();
        var defaults=serializer.Deserialize<Options>("{\"Shortcut\":393300,\"Language\":\"ja-JP\"}");
        Check(defaults.Language=="ja-JP" && !serializer.Serialize(defaults).Contains("Shortcut"),"retire old translation shortcut without losing preferences");
        Check(defaults.Screenshot==(int)Keys.F1 && defaults.Paste==(int)Keys.F3 &&
            defaults.Toggle==(int)(Keys.Shift|Keys.F3),"legacy shortcut defaults");
        var rect=new Rectangle(0,0,800,350);
        using(var sample=new Bitmap(rect.Width,rect.Height)) {
            using(var g=Graphics.FromImage(sample)) {
                g.Clear(Color.White);
                g.DrawString("SnapPin",SystemFonts.CaptionFont,Brushes.Black,130,90);
            }
            using(var frame=new Frame(rect,sample))
            using(var editor=new Selection(rect,frame)) {
                Mouse(editor,"Down",100,50);
                Mouse(editor,"Up",670,240);
                Check(editor.DialogResult==DialogResult.None,"screenshot waits for an action");
                var bar=editor.Controls.OfType<ToolStrip>().Single();
                var move=bar.Items.OfType<ToolStripButton>().Single(t=>t.Text=="移动");
                var pen=bar.Items.OfType<ToolStripButton>().Single(t=>t.Text=="画笔");
                Check(move.Checked && !pen.Checked,"selection defaults to move");
                DragEdge(editor,130,130,25,15);
                Check(editor.Area==new Rectangle(125,65,570,190),"drag inside moves selection");
                using(var crop=editor.Output()) Check(crop.GetPixel(20,75).G==255,"move creates no ink");
                DragEdge(editor,200,150,-800,-350);
                Check(editor.Area==new Rectangle(0,0,570,190),"move clamps to desktop");
                DragEdge(editor,200,150,100,50);
                pen.PerformClick();
                Check(pen.Checked && !move.Checked,"opt into pen");
                Mouse(editor,"Down",130,130);
                Mouse(editor,"Move",160,130);
                Mouse(editor,"Up",190,130);
                using(var output=editor.Output())
                    Check(output.Size==new Size(570,190) && output.GetPixel(45,80).G<100,"pen in crop coordinates");
                pen.PerformClick();
                Check(move.Checked && !pen.Checked,"click active tool to return to move");
                DragEdge(editor,200,160,10,20);
                using(var crop=editor.Output()) Check(crop.GetPixel(35,60).G<100,"moving crop keeps marks on source");
                DragEdge(editor,200,160,-10,-20);
                TestEdges(editor);
                bar.Items.Cast<ToolStripItem>().Single(t=>t.Text=="撤销").PerformClick();
                using(var output=editor.Output()) Check(output.GetPixel(45,80).G==255,"undo restores pixels");
                bar.Items.Cast<ToolStripItem>().Single(t=>t.Text=="重做").PerformClick();
                bar.Items.OfType<ToolStripButton>().Single(t=>t.Text=="矩形").PerformClick();
                Mouse(editor,"Down",118,78);
                Mouse(editor,"Up",240,148);
                bar.Items.OfType<ToolStripButton>().Single(t=>t.Text=="箭头").PerformClick();
                Mouse(editor,"Down",345,185);
                Mouse(editor,"Up",246,120);
                editor.Show();
                editor.Update();
                Check(bar.Visible && editor.ClientRectangle.Contains(bar.Bounds) &&
                    bar.Items.Cast<ToolStripItem>().All(t=>t.Placement==ToolStripItemPlacement.Main),"toolbar visible");
                move.PerformClick();
                Preview(editor,"editor");
                editor.Hide();
                using(var output=editor.Output())
                    Check(output.GetPixel(45,80).G<100 && output.GetPixel(18,60).G<100 &&
                        output.GetPixel(195,102).G<150,"redo, rectangle and arrow");
                bar.Items.Cast<ToolStripItem>().Single(t=>t.Text=="贴图").PerformClick();
                Check(editor.DialogResult==DialogResult.OK && editor.Action==ShotAction.Pin,"pin action");
                bool translated=false;
                using(var pins=new Pins((image,area)=>{
                    using(image) translated=image.Size==editor.Area.Size && image.GetPixel(45,80).G<100;
                })) {
                    var pin=pins.Add(frame.Crop(editor.Area),editor.Area,editor.Marks);
                    using(var output=pin.Output()) {
                        TestExport(output);
                        Check(output.GetPixel(195,102).G<150,"preserve marks on pin");
                    }
                    editor.Marks.Undo();
                    using(var output=pin.Output()) Check(output.GetPixel(195,102).G==255,"undo after pinning");
                    Check(pin.TopMost && pin.Visible && pin.Bounds==editor.Area,"pin position");
                    int paints=0;
                    pin.Paint+=(sender,evt)=>paints++;
                    pin.ResizeAt(new Point(100,50),.5);
                    Check(paints>0,"shrink repaints synchronously");
                    pin.ResizeAt(new Point(50,25),1);
                    Check(paints>=2 && pin.Bounds==editor.Area,"grow repaints at same anchor");
                    pin.ResizeAt(new Point(100,50),.5);
                    Check(pin.Bounds==new Rectangle(150,75,285,95),"zoom at pointer");
                    using(var output=pin.Output()) Check(output.Size==editor.Area.Size,"pin keeps full resolution");
                    pin.ContextMenuStrip.Items[1].PerformClick();
                    Check(translated && pin.Visible,"translation gets a marked full-size copy and keeps the pin");
                    pin.ContextMenuStrip.Items[2].PerformClick();
                    Mouse(pin,"Down",50,75);
                    Mouse(pin,"Move",100,75);
                    Mouse(pin,"Up",125,75);
                    using(var output=pin.Output())
                        Check(output.GetPixel(170,150).G<100,"draw on a zoomed pin");
                    pin.ContextMenuStrip.Items[2].PerformClick();
                    Mouse(pin,"Down",20,20);
                    Mouse(pin,"Move",30,35);
                    Mouse(pin,"Up",20,20);
                    Check(pin.Location==new Point(160,90),"drag pin");
                    pins.Move(pin,"资料");
                    Check(!pin.Visible,"move to another group");
                    using(var menu=new ToolStripMenuItem()) {
                        pins.Menu(menu);
                        menu.DropDownItems[1].PerformClick();
                    }
                    Check(pin.Visible,"switch groups");
                    pins.Toggle();
                    Check(!pin.Visible,"hide group");
                    pins.Toggle();
                    Check(pin.Visible,"restore group");
                    pin.Close();
                    pins.Toggle();
                    Check(pin.IsDisposed,"remove closed pin");
                }
            }
        }
    }

    static void TestSettingsMigration() {
        var root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"SnapPin-test-"+Guid.NewGuid().ToString("N")));
        var oldDir=Path.Combine(root.FullName,"SnapTrans");
        var newDir=Path.Combine(root.FullName,"SnapPin");
        var legacy=Path.Combine(oldDir,"settings.json");
        var current=Path.Combine(newDir,"settings.json");
        try {
            var fresh=Options.LoadFrom(root.FullName);
            Check(fresh.Screenshot==(int)Keys.F1 && !File.Exists(current),"new install keeps setup available");
            Directory.CreateDirectory(oldDir);
            File.WriteAllText(legacy,"null");
            bool invalid=false;
            try {Options.LoadFrom(root.FullName);} catch(InvalidDataException) {invalid=true;}
            Check(invalid && !File.Exists(current),"invalid legacy data does not create settings");
            var old=new Options {Screenshot=(int)(Keys.Control|Keys.F7),Paste=(int)Keys.F8,
                Toggle=(int)Keys.F9,Language="ja-JP",Reflow=false,TranslationFont="SimSun"};
            old.SetKey("migration-test-only");
            var json=new JavaScriptSerializer().Serialize(old);
            File.WriteAllText(legacy,json);
            // A directory that cannot be created must not prevent reading the existing settings.
            File.WriteAllText(newDir,"blocked");
            Check(Options.LoadFrom(root.FullName).Secret==old.Secret,"legacy settings usable if import cannot be written");
            File.Delete(newDir);
            var loaded=Options.LoadFrom(root.FullName);
            Check(loaded.Screenshot==old.Screenshot && loaded.Paste==old.Paste && loaded.Toggle==old.Toggle &&
                loaded.Language==old.Language && !loaded.Reflow && loaded.TranslationFont==old.TranslationFont,
                "import hotkeys, language, reflow and font");
            Check(loaded.GetKey()=="migration-test-only" && loaded.Secret==old.Secret &&
                File.ReadAllText(current)==json && File.ReadAllText(legacy)==json && !json.Contains("migration-test-only"),
                "import preserves protected key and legacy file");
            File.WriteAllText(current,"{\"Language\":\"ko-KR\",\"Secret\":\"\"}");
            var latest=Options.LoadFrom(root.FullName);
            Check(latest.Language=="ko-KR" && latest.GetKey()=="" && File.ReadAllText(legacy)==json,
                "existing SnapPin settings win, even after removing the key");
        } finally {
            File.Delete(legacy);
            if (File.Exists(newDir)) File.Delete(newDir);
            if (Directory.Exists(newDir)) {
                File.Delete(current);
                Directory.Delete(newDir);
            }
            if (Directory.Exists(oldDir)) Directory.Delete(oldDir);
            root.Delete();
        }
    }

    static bool Command(Control target,Keys key) {
        var method=target.GetType().GetMethod("ProcessCmdKey",BindingFlags.Instance|BindingFlags.NonPublic);
        return (bool)method.Invoke(target,new object[]{new Message(),key});
    }
    static void TestShortcuts(Options options) {
        var json=new JavaScriptSerializer();
        var legacy=json.Deserialize<Options>("{\"Screenshot\":115}");
        Check(legacy.Screenshot==(int)Keys.F4 && legacy.Translate==(Keys.Control|Keys.T) &&
            Shortcut.Validate(legacy)==null,"old settings preserve global keys and get local defaults");
        var custom=options.Clone();
        custom.Screenshot=(int)custom.Translate;
        Check(Shortcut.Validate(custom)!=null,"global keys conflict with local keys");
        custom.Translate=Keys.F6;
        Check(Shortcut.Validate(custom)==null,"Ctrl+T is free after rebinding translation");
        custom.Pen=custom.PinSelection;
        Check(Shortcut.Validate(custom)==null,"disjoint scopes can share a key");
        custom.CopyText=Keys.Control|Keys.Add;
        Check(Shortcut.Validate(custom)!=null,"numeric keypad alias conflict");
        Options chosen=null;
        using(var window=new ShortcutWindow(options,n=>{chosen=n;return null;})) {
            window.ShowInTaskbar=false;
            window.StartPosition=FormStartPosition.Manual;
            window.Location=new Point(-30000,-30000);
            window.Show();
            Preview(window,"shortcuts");
            Check(window.Controls.OfType<TextBox>().Count()==14,"dedicated shortcut fields");
            var save=window.Controls.OfType<Button>().Single(b=>b.Text.StartsWith("保存"));
            var input=window.Controls["截图"];
            window.ActiveControl=input;
            var letter=Message.Create(input.Handle,0x100,(IntPtr)Keys.T,IntPtr.Zero);
            Check(input.PreProcessMessage(ref letter),"focused field handles key messages");
            Check(input.Text=="F1","global shortcuts reject unmodified letters");
            foreach(var shortcut in new[]{Keys.Shift|Keys.T,Keys.Control|Keys.Shift|Keys.S,Keys.Shift|Keys.F9}) {
                Command(input,shortcut);
                Check(input.Text==Shortcut.Name(shortcut),"record "+shortcut);
            }
            window.ActiveControl=window.Controls["翻译图片"];
            Command(window.ActiveControl,Keys.Control|Keys.S);
            Check(!save.Enabled && window.ActiveControl.BackColor==Color.MistyRose && options.Translate==(Keys.Control|Keys.T),"conflicting edit is isolated");
            window.Controls.OfType<Button>().Single(b=>b.Text=="恢复默认").PerformClick();
            Check(save.Enabled && input.Text=="F1" && window.Controls["翻译图片"].Text==Shortcut.Name(options.Translate),"reset draft");
            window.ActiveControl=window.Controls["翻译图片"];
            letter=Message.Create(window.ActiveControl.Handle,0x100,(IntPtr)Keys.T,IntPtr.Zero);
            Check(window.ActiveControl.PreProcessMessage(ref letter),"plain letter reaches local shortcut recorder");
            save.PerformClick();
        }
        using(var cancel=new ShortcutWindow(options,n=>{throw new Exception("unexpected save");})) {
            cancel.ActiveControl=cancel.Controls["翻译图片"];
            Command(cancel.ActiveControl,Keys.F8);
            cancel.Close();
            Check(options.Translate==(Keys.Control|Keys.T),"closing shortcut editor discards changes");
        }
        chosen=json.Deserialize<Options>(json.Serialize(chosen));
        Check(chosen.Translate==Keys.T && chosen.CopyImage==options.CopyImage && chosen.Language==options.Language,"custom translation persisted");
        var rect=new Rectangle(0,0,500,120);
        using(var bitmap=new Bitmap(rect.Width,rect.Height))
        using(var frame=new Frame(rect,bitmap))
        using(var editor=new Selection(rect,frame,chosen)) {
            Mouse(editor,"Down",5,5);
            Mouse(editor,"Up",400,90);
            var bar=editor.Controls.OfType<ToolStrip>().Single();
            Check(bar.Items.Cast<ToolStripItem>().Single(i=>i.Text=="翻译").ToolTipText=="翻译 T","custom toolbar hint");
            Command(editor,Keys.Control|Keys.T);
            Check(editor.DialogResult==DialogResult.None && Command(editor,Keys.T) &&
                editor.Action==ShotAction.Translate,"selection honors only new translation key");
        }
        bool translated=false;
        using(var pins=new Pins((image,area)=>{image.Dispose();translated=true;})) {
            var pin=pins.Add(new Bitmap(100,100),new Rectangle(-30000,-30000,100,100));
            pins.Bindings=chosen;
            Command(pin,Keys.Control|Keys.T);
            Check(!translated && Command(pin,Keys.T) && translated,"existing pin honors new translation key");
            var menu=pin.ContextMenuStrip;
            typeof(ToolStripDropDown).GetMethod("OnOpening",BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(menu,new object[]{new System.ComponentModel.CancelEventArgs()});
            Check(((ToolStripMenuItem)menu.Items[1]).ShortcutKeyDisplayString=="T","pin menu reflects binding");
        }
        chosen.ZoomIn=Keys.F8;
        chosen.ZoomOut=Keys.F9;
        using(var result=new Result(rect,()=>{},options:chosen)) {
            var body=result.Controls.OfType<TextBox>().Single();
            var before=body.Font.Size;
            Check(Command(body,Keys.F8) && body.Font.Size>before && Command(body,Keys.F9) && body.Font.Size==before,"custom zoom from result text");
        }
    }

    [STAThread]
    static int Main() {
        try {
            TestSettingsMigration();
            TestScreenshots();
            TestRapidZoom();
            TestLanguages();
            TestParagraphs();
            var options=new Options();
            options.SetKey("example-test-key");
            var json=new JavaScriptSerializer();
            string saved=json.Serialize(options);
            Check(!saved.Contains("example-test-key") && json.Deserialize<Options>(saved).GetKey()=="example-test-key","DPAPI + settings");
            using (var req=Google.Request("hello \"world\"\nsecond",options.GetKey())) {
                Check(req.Headers.GetValues("X-Goog-Api-Key").Single()==options.GetKey() &&
                    !req.RequestUri.ToString().Contains(options.GetKey()),"key only in header");
                var payload=req.Content.ReadAsStringAsync().Result;
                Check(payload.Contains("zh-CN") && payload.Contains("\\nsecond") && payload.Contains("\\\"world\\\""),"request JSON");
            }
            Check(Google.Parse("{\"data\":{\"translations\":[{\"translatedText\":\"你好\"}]}}")=="你好","translation response");
            options.SetKey("");
            using (var image = new Bitmap(600,100))
            using (var g = Graphics.FromImage(image))
            using (var font = new Font("Arial",30)) {
                g.Clear(Color.White);
                Check(ReadSample(image)=="","blank OCR");
                g.DrawString("Hello world",font,Brushes.Black,10,10);
                Check(ReadSample(image).ToLowerInvariant()=="hello world","English OCR");
                using(var frame=new Frame(new Rectangle(0,0,600,100),image))
                using(var selection=new Selection(new Rectangle(0,0,600,100),frame)) {
                    Mouse(selection,"Down",400,90);
                    Mouse(selection,"Move",5,5);
                    using (var preview=new Bitmap(600,100,System.Drawing.Imaging.PixelFormat.Format32bppRgb)) {
                        selection.DrawToBitmap(preview,selection.ClientRectangle);
                        preview.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"selection.png"));
                        Check(preview.GetPixel(300,50).R>240 && preview.GetPixel(500,50).R<220,"dim outside selection");
                    }
                    long pixels=0;
                    selection.Invalidated+=(sender,evt)=>pixels+=evt.InvalidRect.Width*evt.InvalidRect.Height;
                    Mouse(selection,"Move",6,6);
                    Check(pixels>0 && pixels<600*100/10,"small drag invalidates under 10% of synthetic image");
                    Mouse(selection,"Up",5,5);
                    Check(selection.Area==new Rectangle(5,5,395,85),"reverse drag");
                    var command=typeof(Selection).GetMethod("ProcessCmdKey",BindingFlags.Instance|BindingFlags.NonPublic);
                    Check(selection.DialogResult==DialogResult.None,"release leaves editor open");
                    command.Invoke(selection,new object[]{new Message(),Keys.Control|Keys.T});
                    Check(selection.DialogResult==DialogResult.OK && selection.Action==ShotAction.Translate,"Ctrl+T translates selection");
                    using(var crop=frame.Crop(selection.Area))
                        Check(crop.Size==selection.Area.Size && crop.GetPixel(295,45).R>240,"crop pixels");
                }
                using(var frame=new Frame(new Rectangle(0,0,600,100),image))
                using(var selection=new Selection(new Rectangle(0,0,600,100),frame)) {
                    Mouse(selection,"Down",20,20);
                    Mouse(selection,"Up",21,21);
                    Check(selection.DialogResult!=DialogResult.OK,"cancel tiny selection");
                }
                Options chosen=null;
                TestShortcuts(options);
                using(var settings=new Settings(options,n=>null)) {
                    Check(settings.Controls.OfType<TextBox>().Single().UseSystemPasswordChar,"only masked key remains in general settings");
                    settings.ShowInTaskbar=false;
                    settings.StartPosition=FormStartPosition.Manual;
                    settings.Location=new Point(-30000,-30000);
                    settings.Show();
                    Preview(settings,"settings");
                    var updated=options.Clone();
                    updated.Translate=Keys.F6;
                    settings.UpdateSummary(updated);
                    Check(settings.Controls.OfType<Label>().Any(l=>l.Text.Contains("翻译  F6")),"updated settings summary");
                }
                using(var window=new Settings(options,n=>{chosen=n;return null;})) {
                    var fonts=window.Controls.OfType<ComboBox>().Single(c=>c.Name=="font");
                    Check(fonts.Items.Count>1 && fonts.SelectedIndex==0,"installed fonts and default");
                    var preview=window.Controls.OfType<Label>().Single(l=>l.Text.Contains("SnapPin 123"));
                    string before=preview.Font.Name;
                    var available=fonts.Items.Cast<TranslationFonts.Choice>();
                    var choice=available.FirstOrDefault(c=>c.Name=="SimSun") ?? available.First(c=>c.Name=="Arial");
                    fonts.SelectedItem=choice;
                    Check(preview.Font.Name!=before,"live preview");
                    window.ShowInTaskbar=false;
                    window.StartPosition=FormStartPosition.Manual;
                    window.Location=new Point(-30000,-30000);
                    window.Show();
                    Preview(window,"font-settings");
                    var updated=options.Clone();
                    updated.Translate=Keys.F6;
                    window.UpdateSummary(updated);
                    window.Controls.OfType<CheckBox>().Single().Checked=false;
                    var save=window.Controls.OfType<Button>().Single(b=>b.Text.StartsWith("保存"));
                    typeof(Button).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic)
                        .Invoke(save,new object[]{EventArgs.Empty});
                    Check(chosen!=null && chosen.Translate==Keys.F6,"saving general settings retains shortcut edits");
                    Check(chosen!=null && json.Deserialize<Options>(json.Serialize(chosen)).TranslationFont==choice.Name,"font persistence");
                }
                using(var restored=new Settings(chosen,n=>null)) {
                    Check(!restored.Controls.OfType<CheckBox>().Single().Checked,"reflow opt-out restored");
                    Check(restored.Controls.OfType<ComboBox>().Single(c=>c.Name=="font").Text.Contains(chosen.TranslationFont),"restore font");
                }
                using(var sample=new Result(new Rectangle(100,100,500,100),()=>{},chosen.TranslationFont)) {
                    sample.Present("山间的风吹过湖面。",true,false);
                    var selectedFont=sample.Controls.OfType<TextBox>().Single().Font;
                    Check(selectedFont.FontFamily.GetName(1033)==chosen.TranslationFont,"result uses selected font");
                    Preview(sample,"font-result");
                }
                using(var fallback=TranslationFonts.Create("MissingFont_SnapPin_404",12,SystemFonts.MessageBoxFont))
                    Check(fallback.Name==SystemFonts.MessageBoxFont.Name,"missing font fallback");
                using(var result=new Result(new Rectangle(100,100,500,100),()=>{})) {
                    var task=result.Run(new Bitmap(image),options);
                    while(!task.IsCompleted) { Application.DoEvents(); System.Threading.Thread.Sleep(5); }
                    task.GetAwaiter().GetResult();
                    var body=result.Controls.OfType<TextBox>().Single();
                    Check(!body.Text.Contains("Hello") && body.Text.Contains("API Key"),"no original");
                    result.Present("你好，世界。",true,false);
                    var small=result.Size;
                    Preview(result,"short");
                    result.Present("沿着河岸走到桥头，你就能看见那座白色的小屋。清晨，渡船从这里出发，穿过薄雾，驶向湖对岸的村庄。",true,false);
                    Preview(result,"medium");
                    Check(result.Height>small.Height && result.Width>small.Width && body.ScrollBars==ScrollBars.None,"adaptive card");
                    result.Present(string.Concat(Enumerable.Repeat("这是一段特别长的译文。\n",250)),true,false);
                    Check(body.ScrollBars==ScrollBars.Vertical,"long result scroll");
                    result.Present("你好",true,false);
                    Check(body.ScrollBars==ScrollBars.None && result.Size==small,"shrink");
                    result.Size=new Size(300,180);
                    typeof(Form).GetMethod("OnResizeEnd",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(result,new object[]{EventArgs.Empty});
                    result.Present("手动调整窗口之后保持尺寸。",true,false);
                    Check(result.Size==new Size(300,180),"manual sizing retained");
                    Check(result.Hit(new Point(1,1))==13 && result.Hit(new Point(result.Width-1,result.Height-1))==17 && result.Hit(new Point(50,20))==2,"native resize and drag");

                }
            }
            options.Screenshot=(int)(Keys.Control|Keys.Shift|Keys.F7);
            options.Paste=(int)(Keys.Control|Keys.Shift|Keys.F8);
            options.Toggle=(int)(Keys.Control|Keys.Shift|Keys.F9);
            using (var app=new SnapPin(options)) {
                using(var menu=new ToolStripMenuItem()) {
                    var refresh=typeof(SnapPin).GetMethod("RefreshLanguages",BindingFlags.Instance|BindingFlags.NonPublic);
                    refresh.Invoke(app,new object[]{menu});
                    refresh.Invoke(app,new object[]{menu});
                    Check(menu.DropDownItems.Count==OcrLanguage.Installed().Length,"refresh OCR tray menu");
                }
                Check(app.Handle!=IntPtr.Zero,"tray startup and three global shortcuts");
                const BindingFlags hidden=BindingFlags.Instance|BindingFlags.NonPublic;
                using(var editor=new ShortcutWindow(options,n=>null)) {
                    editor.ShowInTaskbar=false;
                    editor.StartPosition=FormStartPosition.Manual;
                    editor.Location=new Point(-30000,-30000);
                    editor.Show();
                    editor.ActiveControl=editor.Controls["翻译图片"];
                    editor.ActiveControl.Focus();
                    var current=typeof(SnapPin).GetField("shortcuts",hidden);
                    current.SetValue(app,editor);
                    var registered=(System.Collections.Generic.Dictionary<Keys,int>)typeof(SnapPin).GetField("registered",hidden).GetValue(app);
                    var key=(Keys)options.Screenshot;
                    var message=Message.Create(app.Handle,0x312,(IntPtr)registered[key],IntPtr.Zero);
                    typeof(SnapPin).GetMethod("WndProc",hidden).Invoke(app,new object[]{message});
                    current.SetValue(app,null);
                    Check(editor.ActiveControl.Text==Shortcut.Name(key) && editor.ActiveControl.BackColor==Color.MistyRose,
                        "registered global shortcut routed to focused recorder");
                }
                var apply=typeof(SnapPin).GetMethod("Apply",hidden);
                var conflict=options.WithLanguage(options.Language);
                conflict.Paste=conflict.Screenshot;
                Check(Shortcut.Validate(conflict)!=null,"reject duplicate shortcut");
                var swap=options.WithLanguage(options.Language);
                swap.Paste=options.Screenshot;
                swap.Screenshot=options.Paste;
                Check(apply.Invoke(app,new object[]{swap,false})==null,"swap registered shortcuts");
            }
            return 0;
        } catch(Exception ex) {Console.WriteLine(ex);return 1;}
    }
}
