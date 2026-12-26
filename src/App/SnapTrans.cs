using System;
using System.Drawing;

using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

sealed class SnapTrans : NativeWindow, IDisposable {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("dwmapi.dll")] static extern int DwmFlush();

    Options options;
    readonly NotifyIcon tray;
    readonly ToolStripItem capture;
    Settings settings;
    Result result;
    bool selecting;
    int registered;

    [STAThread]
    static void Main() {
        System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        bool first;
        using (var mutex=new Mutex(true,@"Local\SnapTrans.Desktop",out first)) {
            if (!first) {MessageBox.Show("SnapTrans 已经运行，双击托盘图标打开设置。");return;}
            using (var app=new SnapTrans()) Application.Run();
        }
    }

    internal SnapTrans(Options testOptions=null) {
        CreateHandle(new CreateParams());
        try {options=testOptions ?? Options.Load();}
        catch {options=new Options(); MessageBox.Show("设置文件无法读取，已暂时使用默认设置。");}
        var menu=new ContextMenuStrip();
        capture=menu.Items.Add("框选翻译",null,(s,e)=>SelectArea());
        var languages=new ToolStripMenuItem("识别语言");
        menu.Items.Add(languages);
        menu.Opening+=(s,e)=>RefreshLanguages(languages);
        menu.Items.Add("设置",null,(s,e)=>Configure());
        menu.Items.Add("退出",null,(s,e)=>Application.Exit());
        tray=new NotifyIcon { Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath),Visible=true,ContextMenuStrip=menu,Text="SnapTrans" };
        tray.DoubleClick+=(s,e)=>Configure();
        var problem=Apply(options,false);
        if (testOptions!=null) {
            if (problem!=null) throw new Exception(problem);
            return;
        }
        if (problem!=null) MessageBox.Show(problem);
        if (problem!=null || String.IsNullOrEmpty(options.Secret)) Configure();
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

    string Apply(Options next,bool persist) {
        bool change=registered==0 || next.Shortcut!=options.Shortcut;
        int id=registered==1 ? 2 : 1;
        var keys=(Keys)next.Shortcut;
        if (change) {
            uint mods=0x4000;
            if ((keys & Keys.Control)!=0) mods|=2;
            if ((keys & Keys.Alt)!=0) mods|=1;
            if ((keys & Keys.Shift)!=0) mods|=4;
            if (!RegisterHotKey(Handle,id,mods,(uint)(keys & Keys.KeyCode)))
                return "快捷键已被占用或不可用，请更换组合键。";
        }
        try { if (persist) next.Save(); }
        catch { if (change) UnregisterHotKey(Handle,id); throw; }
        if (change) {
            if (registered!=0) UnregisterHotKey(Handle,registered);
            registered=id;
        }
        options=next;
        capture.Text="框选翻译    "+Settings.NameOf(keys);
        tray.Text="SnapTrans  ·  "+Settings.NameOf(keys);
        return null;
    }

    void Configure() {
        if (selecting) return;
        if (result!=null && !result.IsDisposed) result.Close();
        if (settings==null || settings.IsDisposed) settings=new Settings(options,next=>Apply(next,true));
        settings.Show();
        settings.Activate();
    }

    protected override void WndProc(ref Message msg) {
        if (msg.Msg==0x312 && msg.WParam.ToInt32()==registered) SelectArea();
        else base.WndProc(ref msg);
    }

    async void SelectArea() {
        if (selecting) return;
        selecting=true;
        bool released=false;
        try {
            bool closing=result!=null && !result.IsDisposed;
            if (closing) result.Close();
            if (settings!=null && !settings.IsDisposed) { settings.Activate(); return; }
            var language=OcrLanguage.Choose(OcrLanguage.Installed(),options.Language);
            if (language==null) {MessageBox.Show(OcrLanguage.Missing,"SnapTrans");return;}
            var current=options.WithLanguage(language.Tag);
            if (closing || tray.ContextMenuStrip.Visible) DwmFlush();
            var screen=SystemInformation.VirtualScreen;
            Rectangle area;
            Bitmap crop;
            using (var image=new Frame(screen)) {
                using (var select=new Selection(screen,image)) {
                    if (select.ShowDialog()!=DialogResult.OK) return;
                    area=select.Area;
                    crop=image.Crop(area);
                }
            }
            area.Offset(screen.Location);
            result=new Result(area,Configure,options.TranslationFont);
            result.Show();
            released=true;
            selecting=false;
            await result.Run(crop,current);
        } catch (Exception ex) {MessageBox.Show("截图失败，请重试。\n"+ex.Message);}
        finally {if (!released) selecting=false;}
    }

    public void Dispose() {
        if (registered!=0) UnregisterHotKey(Handle,registered);
        tray.Visible=false;
        tray.ContextMenuStrip.Dispose();
        tray.Dispose();
        DestroyHandle();
    }
}
