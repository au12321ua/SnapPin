using System;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;

sealed class Settings : PanelWindow {
    readonly Label summary;
    Options current;
    public void UpdateSummary(Options o) {
        current=o;
        summary.Text="截图  "+Shortcut.Name((Keys)o.Screenshot)+"     贴图  "+Shortcut.Name((Keys)o.Paste)+"     翻译  "+Shortcut.Name(o.Translate);
    }
    public Settings(Options options,Func<Options,string> save,OcrLanguage[] installed=null,Action shortcuts=null) : base("SnapPin  ·  设置",490,530) {
        Caption("截图、贴图与翻译",12,40).Font=new Font(Font.FontFamily,14,FontStyle.Bold);
        var languages=installed ?? OcrLanguage.Installed();
        ActionButton("快捷键设置…",322,16,146,false,(s,e)=>{
            if (shortcuts!=null) shortcuts();
        });
        summary=Caption("",58,36);
        summary.ForeColor=Accent;
        summary.AutoEllipsis=true;
        UpdateSummary(options);
        Put(new Label {Text="识别语言（本机 OCR）",TextAlign=ContentAlignment.MiddleLeft},22,110,180,30);
        var source=Put(new ComboBox {Name="language",DropDownStyle=ComboBoxStyle.DropDownList,
            DropDownWidth=330},208,110,260,30);
        source.Items.AddRange(languages);
        source.SelectedItem=OcrLanguage.Choose(languages,options.Language);
        if (languages.Length==0) {
            source.Items.Add("无可用的非中文语言");
            source.SelectedIndex=0;
            source.Enabled=false;
        }
        Caption("Google Cloud Translation Basic v2   ·   API Key",152,26);
        var key=Put(new TextBox {UseSystemPasswordChar=true},22,182,446,30);
        try { key.Text=options.GetKey(); } catch { MessageBox.Show("无法解密旧密钥，请重新输入。"); }
        Caption("截图和贴图无需密钥。使用翻译时仅发送本机识别的文字到 Google，可能产生费用。留空仅检查识别状态。",218,54);
        Caption("译文字体",278,24);
        var fonts=Put(new ComboBox {Name="font",DropDownStyle=ComboBoxStyle.DropDownList,
            IntegralHeight=false,DropDownHeight=260},22,306,446,30);
        TranslationFonts.Populate(fonts,options.TranslationFont);
        var preview=Caption("山间的风吹过湖面。  SnapPin 123",341,44);
        preview.BackColor=Color.FromArgb(242,247,248);
        preview.Padding=new Padding(10,0,0,0);
        preview.AutoEllipsis=true;
        Font sample=null;
        Action updateSample=()=>{
            var previous=sample;
            var selected=(TranslationFonts.Choice)fonts.SelectedItem;
            preview.Font=sample=TranslationFonts.Create(selected.Name,12,Font);
            if (previous!=null) previous.Dispose();
        };
        fonts.SelectedIndexChanged+=(s,e)=>updateSample();
        updateSample();
        Disposed+=(s,e)=>sample.Dispose();
        var reflow=Put(new CheckBox {Text="自动合并英文段落内的换行",Checked=options.Reflow},22,392,446,27);
        var status=Caption("测试连接会向 Google 发送 Hello world。",421,48);
        status.ForeColor=Accent;
        Action showLanguage=()=>{
            var selected=source.SelectedItem as OcrLanguage;
            reflow.Enabled=selected!=null && OcrLanguage.Code(selected.Tag)=="en";
            status.Text=selected==null ? OcrLanguage.Missing : "测试连接会向 Google 发送 Hello world。";
        };
        source.SelectedIndexChanged+=(s,e)=>showLanguage();
        showLanguage();
        ActionButton("测试连接",22,473,114,false,async (s,e)=>{
            if (key.Text.Trim()=="") {status.Text="请先填入 API Key。";return;}
            var button=(Button)s;
            button.Enabled=false;
            status.Text="正在连接…";
            try {
                var translated=await Google.Translate("Hello world",key.Text.Trim(),CancellationToken.None);
                if (!IsDisposed) status.Text="连接成功    Hello world → "+translated;
            } catch(Exception ex) {if (!IsDisposed) status.Text=Problem(ex);}
            finally {if (!IsDisposed) button.Enabled=true;}
        });
        ActionButton("保存并最小化到托盘",270,473,198,true,(s,e)=>{
            try {
                var next=current.WithLanguage(source.Enabled ? ((OcrLanguage)source.SelectedItem).Tag : current.Language);
                next.Reflow=reflow.Checked;
                next.TranslationFont=((TranslationFonts.Choice)fonts.SelectedItem).Name;
                next.SetKey(key.Text.Trim());
                string error=save(next);
                if (error==null) Close();
                else status.Text=error;
            } catch {status.Text="保存失败，请检查当前账户的配置目录权限。";}
        });
        ScaleForDisplay();
        ActiveControl=key.TextLength==0 ? (Control)key : source;
    }
}
