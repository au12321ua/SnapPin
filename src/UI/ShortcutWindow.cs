using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

sealed class ShortcutWindow : PanelWindow {
    readonly Options draft;
    readonly Dictionary<Shortcut,TextBox> fields=new Dictionary<Shortcut,TextBox>();
    readonly Label status,pasteHint;
    readonly Button save;
    public ShortcutWindow(Options options,Func<Options,string> apply) : base("SnapPin  ·  快捷键设置",724,548) {
        draft=options.Clone();
        Caption("快捷键设置",12,36).Font=new Font(Font.FontFamily,14,FontStyle.Bold);
        Caption("点击输入框，直接按下新快捷键。全局快捷键请用功能键，或搭配 Ctrl、Alt、Shift。",50,30);
        Group("全局",ShortcutScope.Global,22,96);
        Group("仅选区",ShortcutScope.Selection,22,246);
        Group("仅贴图",ShortcutScope.Pin,22,330);
        Group("选区和贴图",ShortcutScope.Images,374,96);
        Group("译文浮窗",ShortcutScope.Result,374,330);
        pasteHint=Put(new Label {ForeColor=Accent,AutoEllipsis=true,
            TextAlign=ContentAlignment.MiddleLeft},30,414,320,28);
        status=Caption("",458,30);
        status.AutoEllipsis=true;
        save=ActionButton("保存快捷键",558,494,144,true,(s,e)=>{
            try {
                var error=apply(draft);
                if (error==null) Close();
                else Error(error);
            } catch {Error("保存失败，请检查当前账户的配置目录权限。");}
        });
        ActionButton("取消",446,494,100,false,(s,e)=>Close());
        ActionButton("恢复默认",22,494,118,false,(s,e)=>{
            var defaults=new Options();
            foreach(var item in Shortcut.All) item.Set(draft,item.Get(defaults));
            RefreshKeys();
        });
        RefreshKeys();
        ScaleForDisplay();
        ActiveControl=save;
    }
    void Group(string title,ShortcutScope scope,int x,int y) {
        Put(new Label {Text=title,ForeColor=Accent,BackColor=Color.FromArgb(237,247,245),
            Padding=new Padding(8,0,0,0),TextAlign=ContentAlignment.MiddleLeft},x,y,328,28);
        foreach(var item in Shortcut.All) {
            if (item.Scope!=scope) continue;
            y+=33;
            Put(new Label {Text=item.Title,TextAlign=ContentAlignment.MiddleLeft},x+8,y,138,26);
            var field=Put(new TextBox {ReadOnly=true,ShortcutsEnabled=false,BackColor=Color.White,
                BorderStyle=BorderStyle.FixedSingle,Name=item.Title,AccessibleName=title+" "+item.Title,Tag=item,TextAlign=HorizontalAlignment.Center},x+146,y,182,28);
            field.Enter+=(s,e)=>field.ForeColor=Accent;
            field.Leave+=(s,e)=>field.ForeColor=Ink;
            fields.Add(item,field);
        }
    }
    void Error(string message) {
        status.ForeColor=Color.Firebrick;
        status.Text=message;
    }
    void RefreshKeys() {
        pasteHint.Text="框选后也可按 "+Shortcut.Name((Keys)draft.Paste)+" 贴出选区。";
        foreach(var pair in fields) {
            pair.Value.Text=Shortcut.Name(pair.Key.Get(draft));
            pair.Value.BackColor=pair.Key.Conflict(draft)==null ? Color.White : Color.MistyRose;
        }
        var problem=Shortcut.Validate(draft);
        save.Enabled=problem==null;
        if (problem!=null) Error(problem);
        else {
            status.ForeColor=Accent;
            status.Text="选区、贴图和译文浮窗支持单键。Esc 取消或关闭，回车复制选区。";
        }
    }
    void Record(Shortcut item,Keys key) {
        if (!item.Supports(key)) {Error("不支持此按键，原快捷键已保留。");return;}
        item.Set(draft,key);
        RefreshKeys();
    }
    public void RegisteredKey(Keys key) {
        // RegisterHotKey consumes a registered combination before the focused field sees it.
        if (ContainsFocus && ActiveControl!=null && ActiveControl.Tag is Shortcut)
            Record((Shortcut)ActiveControl.Tag,key);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key) {
        var code=key & Keys.KeyCode;
        if (ActiveControl!=null && ActiveControl.Tag is Shortcut && code!=Keys.Tab &&
            code!=Keys.Escape && key!=(Keys.Alt|Keys.F4)) {
            if (code!=Keys.ControlKey && code!=Keys.ShiftKey && code!=Keys.Menu)
                Record((Shortcut)ActiveControl.Tag,key);
            return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }
}
