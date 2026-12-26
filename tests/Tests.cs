using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Web.Script.Serialization;

static class Tests {
    static void Check(bool condition,string name) {
        if(!condition) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }

    static void Mouse(Selection selection, string action, int x, int y) {
        typeof(Selection).GetMethod("OnMouse"+action,BindingFlags.Instance|BindingFlags.NonPublic)
            .Invoke(selection,new object[]{new MouseEventArgs(MouseButtons.Left,1,x,y,0)});
    }

    static void Preview(Form card,string name) {
        using(var bitmap=new Bitmap(card.Width,card.Height)) {
            card.DrawToBitmap(bitmap,new Rectangle(Point.Empty,card.Size));
            bitmap.Save("bin/"+name+".png");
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

    [STAThread]
    static int Main() {
        try {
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
                        preview.Save("bin/selection.png");
                        Check(preview.GetPixel(300,50).R>240 && preview.GetPixel(500,50).R<220,"dim outside selection");
                    }
                    long pixels=0;
                    selection.Invalidated+=(sender,evt)=>pixels+=evt.InvalidRect.Width*evt.InvalidRect.Height;
                    Mouse(selection,"Move",6,6);
                    Check(pixels>0 && pixels<600*100/10,"small drag invalidates under 10% of synthetic image");
                    Mouse(selection,"Up",5,5);
                    Check(selection.Area==new Rectangle(5,5,395,85),"reverse drag");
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
                using(var window=new Settings(options,n=>null)) {
                    var input=window.Controls.OfType<TextBox>().Single(t=>t.ReadOnly);
                    foreach(var shortcut in new[]{Keys.Shift|Keys.T,Keys.Control|Keys.Shift|Keys.S,Keys.Shift|Keys.F9}) {
                        typeof(Control).GetMethod("OnKeyDown",BindingFlags.Instance|BindingFlags.NonPublic)
                            .Invoke(input,new object[]{new KeyEventArgs(shortcut)});
                        Check(input.Text==Settings.NameOf(shortcut),"shortcut "+shortcut);
                    }
                    Check(window.Controls.OfType<TextBox>().Any(t=>t.UseSystemPasswordChar),"masked settings");
                }
                using(var window=new Settings(options,n=>{chosen=n;return null;})) {
                    var fonts=window.Controls.OfType<ComboBox>().Single(c=>c.Name=="font");
                    Check(fonts.Items.Count>1 && fonts.SelectedIndex==0,"installed fonts and default");
                    var preview=window.Controls.OfType<Label>().Single(l=>l.Text.Contains("SnapTrans 123"));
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
                    window.Controls.OfType<CheckBox>().Single().Checked=false;
                    var save=window.Controls.OfType<Button>().Single(b=>b.Text.StartsWith("保存"));
                    typeof(Button).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic)
                        .Invoke(save,new object[]{EventArgs.Empty});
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
                using(var fallback=TranslationFonts.Create("MissingFont_SnapTrans_404",12,SystemFonts.MessageBoxFont))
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
            options.Shortcut=(int)(Keys.Shift|Keys.F9);
            using (var app=new SnapTrans(options)) {
                using(var menu=new ToolStripMenuItem()) {
                    var refresh=typeof(SnapTrans).GetMethod("RefreshLanguages",BindingFlags.Instance|BindingFlags.NonPublic);
                    refresh.Invoke(app,new object[]{menu});
                    refresh.Invoke(app,new object[]{menu});
                    Check(menu.DropDownItems.Count==OcrLanguage.Installed().Length,"refresh OCR tray menu");
                }
                Check(app.Handle!=IntPtr.Zero,"tray startup and Shift+F9 registration");
            }
            return 0;
        } catch(Exception ex) {Console.WriteLine(ex);return 1;}
    }
}
