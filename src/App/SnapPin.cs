using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;

using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

sealed class SnapPin : NativeWindow, IDisposable {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("dwmapi.dll")] static extern int DwmFlush();

    internal static readonly Icon AppIcon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    Options options;
    readonly NotifyIcon tray;
    readonly ToolStripItem[] commands=new ToolStripItem[3];
    readonly Pins pins;
    Settings settings;
    Result result;
    bool selecting;
    Selection active;
    Dictionary<Keys,int> registered=new Dictionary<Keys,int>();

    [STAThread]
    static void Main() {
        System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        bool first;
        // Share the lock with older builds so both versions cannot claim the same hotkeys.
        using (var mutex=new Mutex(true,@"Local\SnapTrans.Desktop",out first)) {
            if (!first) {MessageBox.Show("SnapPin 或旧版 SnapTrans 已在运行。请先从托盘退出原程序。");return;}
            using (var app=new SnapPin()) Application.Run();
        }
    }

    internal SnapPin(Options testOptions=null) {
        CreateHandle(new CreateParams());
        try {options=testOptions ?? Options.Load();}
        catch {options=new Options(); MessageBox.Show("设置文件无法读取，已暂时使用默认设置。");}
        var menu=new ContextMenuStrip();
        pins=new Pins(Translate);
        commands[0]=menu.Items.Add("截图",null,(s,e)=>SelectArea());
        commands[1]=menu.Items.Add("剪贴板贴图",null,(s,e)=>pins.Paste());
        commands[2]=menu.Items.Add("显示 / 隐藏本组",null,(s,e)=>pins.Toggle());
        var groups=new ToolStripMenuItem("贴图组");
        menu.Items.Add(groups);
        menu.Opening+=(s,e)=>{
            groups.Text="贴图组    "+pins.Current.Replace("&","&&")+(pins.Hidden ? "（隐藏）" : "");
            pins.Menu(groups);
        };
        menu.Items.Add(new ToolStripSeparator());
        var languages=new ToolStripMenuItem("识别语言");
        menu.Items.Add(languages);
        menu.Opening+=(s,e)=>RefreshLanguages(languages);
        menu.Items.Add("设置",null,(s,e)=>Configure());
        menu.Items.Add("退出",null,(s,e)=>Application.Exit());
        tray=new NotifyIcon { Icon=AppIcon,Visible=true,ContextMenuStrip=menu,Text="SnapPin" };
        tray.DoubleClick+=(s,e)=>Configure();
        var problem=Apply(options,false);
        if (testOptions!=null) {
            if (problem!=null) throw new Exception(problem);
            return;
        }
        if (problem!=null) {MessageBox.Show(problem);Configure();}
        else if (!Options.Configured) Configure();
    }

    void RefreshLanguages(ToolStripMenuItem menu) {
        while (menu.DropDownItems.Count>0) menu.DropDownItems[0].Dispose();
        var available=OcrLanguage.Installed();
        var selected=OcrLanguage.Choose(available,options.Language);
        menu.Text="识别语言    "+(selected==null ? "未安装" : selected.Tag);
        menu.Enabled=selected!=null && (settings==null || settings.IsDisposed);
        foreach (var language in available) {
            var item=new ToolStripMenuItem(language.ToString()) {Checked=language==selected};
            item.Click+=(s,e)=>{
                try {
                    var error=Apply(options.WithLanguage(language.Tag),true);
                    if (error!=null) MessageBox.Show(error);
                } catch {MessageBox.Show("无法保存识别语言，请检查配置目录权限。");}
            };
            menu.DropDownItems.Add(item);
        }
    }

    bool Register(int id,Keys keys) {
        uint mods=0x4000;
        if ((keys & Keys.Control)!=0) mods|=2;
        if ((keys & Keys.Alt)!=0) mods|=1;
        if ((keys & Keys.Shift)!=0) mods|=4;
        return RegisterHotKey(Handle,id,mods,(uint)(keys & Keys.KeyCode));
    }
    static Keys[] Bindings(Options next) {
        return new[]{(Keys)next.Screenshot,(Keys)next.Paste,(Keys)next.Toggle};
    }
    internal static string Duplicate(Options next) {
        var keys=Bindings(next);
        return keys.Distinct().Count()==keys.Length ? null : "快捷键重复，请为每项操作选择不同的组合。";
    }
    string Apply(Options next,bool persist) {
        var duplicate=Duplicate(next);
        if (persist && duplicate!=null) return duplicate;
        var keys=Bindings(next);
        var names=new[]{"截图","剪贴板贴图","显示 / 隐藏本组"};
        var errors=new List<string>();
        var pending=new Dictionary<Keys,int>();
        // Keep the old bindings live until all replacements are registered and saved.
        try {
            for(int i=0;i<keys.Length;i++) {
                var key=keys[i];
                if (key==(Keys.Control|Keys.T)) {errors.Add("Ctrl+T 用于在选区或贴图内翻译");continue;}
                if (pending.ContainsKey(key)) {errors.Add(names[i]+" 与其他快捷键重复");continue;}
                int id;
                if (registered.TryGetValue(key,out id)) {pending.Add(key,id);continue;}
                id=1;
                while(registered.ContainsValue(id) || pending.ContainsValue(id)) id++;
                if (Register(id,key)) pending.Add(key,id);
                else errors.Add(names[i]+" "+Settings.NameOf(key)+" 已被占用或不可用");
            }
            if (persist && errors.Count>0) return String.Join("，",errors);
            if (persist) next.Save();
            foreach(var id in registered.Values.Except(pending.Values)) UnregisterHotKey(Handle,id);
            registered=pending;
        } finally {
            foreach(var id in pending.Values.Except(registered.Values)) UnregisterHotKey(Handle,id);
        }
        options=next;
        for(int i=0;i<keys.Length;i++)
            commands[i].Text=names[i]+"    "+(registered.ContainsKey(keys[i]) && Array.IndexOf(keys,keys[i])==i ? Settings.NameOf(keys[i]) : "未注册");
        tray.Text="SnapPin  ·  截图、贴图与翻译";
        return errors.Count==0 ? null : String.Join("，",errors)+"。请在设置中更换。";
    }

    void Configure() {
        if (selecting) return;
        if (result!=null && !result.IsDisposed) result.Close();
        if (settings==null || settings.IsDisposed) settings=new Settings(options,next=>Apply(next,true));
        settings.Show();
        settings.Activate();
    }

    protected override void WndProc(ref Message msg) {
        if (msg.Msg!=0x312) {base.WndProc(ref msg);return;}
        int id=msg.WParam.ToInt32();
        var key=registered.FirstOrDefault(pair=>pair.Value==id).Key;
        if (key==Keys.None) return;
        if (settings!=null && !settings.IsDisposed) {settings.RegisteredKey(key);return;}
        if (selecting) {
            if (active!=null && (int)key==options.Paste) active.PinSelection();
            return;
        }
        if ((int)key==options.Paste) pins.Paste();
        else if ((int)key==options.Toggle) pins.Toggle();
        else SelectArea();
    }

    void SelectArea() {
        if (selecting) return;
        selecting=true;
        try {
            bool closing=result!=null && !result.IsDisposed;
            if (closing) result.Close();
            if (settings!=null && !settings.IsDisposed) { settings.Activate(); return; }
            if (closing || tray.ContextMenuStrip.Visible) DwmFlush();
            var screen=SystemInformation.VirtualScreen;
            Rectangle area;
            Bitmap crop;
            ShotAction action;
            Ink marks;
            using (var image=new Frame(screen)) {
                using (var select=new Selection(screen,image)) {
                    active=select;
                    if (select.ShowDialog()!=DialogResult.OK) return;
                    area=select.Area;
                    action=select.Action;
                    if (action!=ShotAction.Pin && action!=ShotAction.Translate) return;
                    marks=select.Marks;
                    crop=action==ShotAction.Pin ? image.Crop(area) : select.Output();
                }
            }
            area.Offset(screen.Location);
            if (action==ShotAction.Pin) pins.Add(crop,area,marks);
            else Translate(crop,area);
        } catch (Exception ex) {MessageBox.Show("截图失败，请重试。\n"+ex.Message);}
        finally {active=null;selecting=false;}
    }

    async void Translate(Bitmap image,Rectangle area) {
        try {
            var language=OcrLanguage.Choose(OcrLanguage.Installed(),options.Language);
            if (language==null) {MessageBox.Show(OcrLanguage.Missing,"SnapPin");return;}
            if (result!=null && !result.IsDisposed) result.Close();
            result=new Result(area,Configure,options.TranslationFont);
            result.Show();
            var task=result.Run(image,options.WithLanguage(language.Tag));
            image=null; // Result owns the bitmap during OCR.
            await task;
        } catch(Exception ex) {MessageBox.Show("翻译失败。\n"+ex.Message);}
        finally {if(image!=null) image.Dispose();}
    }

    public void Dispose() {
        foreach(var id in registered.Values) UnregisterHotKey(Handle,id);
        pins.Dispose();
        tray.Visible=false;
        tray.ContextMenuStrip.Dispose();
        tray.Dispose();
        DestroyHandle();
    }
}
