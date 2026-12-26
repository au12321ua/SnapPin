using System;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;

sealed class Settings : PanelWindow {
    public static string NameOf(Keys keys) { return new KeysConverter().ConvertToString(keys); }
    public Settings(Options options,Func<Options,string> save,OcrLanguage[] installed=null) : base("SnapTrans  ·  设置",490,506) {
        Caption("框选翻译   /   翻译为简体中文",12,40).Font=new Font(Font.FontFamily,14,FontStyle.Bold);
        var languages=installed ?? OcrLanguage.Installed();
        Put(new Label {Text="全局快捷键"},22,62,182,24);
        Put(new Label {Text="识别语言（本机 OCR）"},220,62,248,24);
        var source=Put(new ComboBox {Name="language",DropDownStyle=ComboBoxStyle.DropDownList,
            DropDownWidth=330},220,88,248,30);
        source.Items.AddRange(languages);
        source.SelectedItem=OcrLanguage.Choose(languages,options.Language);
        if (languages.Length==0) {
            source.Items.Add("无可用的非中文语言");
            source.SelectedIndex=0;
            source.Enabled=false;
        }
        Keys shortcut=(Keys)options.Shortcut;
        var field=Put(new TextBox {Text=NameOf(shortcut),ReadOnly=true,ShortcutsEnabled=false,BackColor=Color.White},22,88,182,30);
        field.KeyDown+=(s,e)=>{
            e.SuppressKeyPress=true;
            bool function=e.KeyCode>=Keys.F1 && e.KeyCode<=Keys.F12;
            bool main=(e.KeyCode>=Keys.A && e.KeyCode<=Keys.Z) ||
                (e.KeyCode>=Keys.D0 && e.KeyCode<=Keys.D9) ||
                (e.KeyCode>=Keys.NumPad0 && e.KeyCode<=Keys.Divide) ||
                e.KeyCode==Keys.Space || e.KeyCode==Keys.PrintScreen ||
                (e.KeyCode>=Keys.OemSemicolon && e.KeyCode<=Keys.Oemtilde) ||
                (e.KeyCode>=Keys.OemOpenBrackets && e.KeyCode<=Keys.OemQuotes);
            if (function || (main && e.Modifiers!=Keys.None)) {
                shortcut=e.KeyData;
                field.Text=NameOf(shortcut);
            } else if (e.KeyCode!=Keys.ControlKey && e.KeyCode!=Keys.ShiftKey && e.KeyCode!=Keys.Menu) field.Text="不支持该组合，仍为 "+NameOf(shortcut);
        };
        Caption("Google Cloud Translation Basic v2   ·   API Key",128,26);
        var key=Put(new TextBox {UseSystemPasswordChar=true},22,158,446,30);
        try { key.Text=options.GetKey(); } catch { MessageBox.Show("无法解密旧密钥，请重新输入。"); }
        Caption("截图仅在本机识别。填入密钥后，框选的文字将发送到 Google，可能产生费用。留空仅检查识别状态。",194,54);
        Caption("译文字体",254,24);
        var fonts=Put(new ComboBox {Name="font",DropDownStyle=ComboBoxStyle.DropDownList,
            IntegralHeight=false,DropDownHeight=260},22,282,446,30);
        TranslationFonts.Populate(fonts,options.TranslationFont);
        var preview=Caption("山间的风吹过湖面。  SnapTrans 123",317,44);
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
        var reflow=Put(new CheckBox {Text="自动合并英文段落内的换行",Checked=options.Reflow},22,368,446,27);
        var status=Caption("测试连接会向 Google 发送 Hello world。",397,48);
        status.ForeColor=Accent;
        Action showLanguage=()=>{
            var selected=source.SelectedItem as OcrLanguage;
            reflow.Enabled=selected!=null && OcrLanguage.Code(selected.Tag)=="en";
            status.Text=selected==null ? OcrLanguage.Missing : "测试连接会向 Google 发送 Hello world。";
        };
        source.SelectedIndexChanged+=(s,e)=>showLanguage();
        showLanguage();
        ActionButton("测试连接",22,449,114,false,async (s,e)=>{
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
        ActionButton("保存并最小化到托盘",270,449,198,true,(s,e)=>{
            try {
                var next=new Options {Shortcut=(int)shortcut,Language=source.Enabled ? ((OcrLanguage)source.SelectedItem).Tag : options.Language,Reflow=reflow.Checked,
                    TranslationFont=((TranslationFonts.Choice)fonts.SelectedItem).Name};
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
