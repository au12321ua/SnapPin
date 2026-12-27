using System;
using System.Windows.Forms;

[Flags]
enum ShortcutScope { Selection=1, Pin=2, Result=4, Images=Selection|Pin, Global=Images|Result }

sealed class Shortcut {
    public readonly string Title;
    public readonly ShortcutScope Scope;
    public readonly Func<Options,Keys> Get;
    public readonly Action<Options,Keys> Set;
    Shortcut(string title,ShortcutScope scope,Func<Options,Keys> get,Action<Options,Keys> set) {
        Title=title; Scope=scope; Get=get; Set=set;
    }
    public static readonly Shortcut[] All={
        new Shortcut("截图",ShortcutScope.Global,o=>(Keys)o.Screenshot,(o,k)=>o.Screenshot=(int)k),
        new Shortcut("剪贴板贴图",ShortcutScope.Global,o=>(Keys)o.Paste,(o,k)=>o.Paste=(int)k),
        new Shortcut("显示 / 隐藏本组",ShortcutScope.Global,o=>(Keys)o.Toggle,(o,k)=>o.Toggle=(int)k),
        new Shortcut("翻译图片",ShortcutScope.Images,o=>o.Translate,(o,k)=>o.Translate=k),
        new Shortcut("复制图片",ShortcutScope.Images,o=>o.CopyImage,(o,k)=>o.CopyImage=k),
        new Shortcut("保存图片",ShortcutScope.Images,o=>o.SaveImage,(o,k)=>o.SaveImage=k),
        new Shortcut("复制为 PNG 文件",ShortcutScope.Images,o=>o.CopyFile,(o,k)=>o.CopyFile=k),
        new Shortcut("撤销标注",ShortcutScope.Images,o=>o.Undo,(o,k)=>o.Undo=k),
        new Shortcut("重做标注",ShortcutScope.Images,o=>o.Redo,(o,k)=>o.Redo=k),
        new Shortcut("贴出选区",ShortcutScope.Selection,o=>o.PinSelection,(o,k)=>o.PinSelection=k),
        new Shortcut("开关画笔",ShortcutScope.Pin,o=>o.Pen,(o,k)=>o.Pen=k),
        new Shortcut("复制译文",ShortcutScope.Result,o=>o.CopyText,(o,k)=>o.CopyText=k),
        new Shortcut("增大字号",ShortcutScope.Result,o=>o.ZoomIn,(o,k)=>o.ZoomIn=k),
        new Shortcut("减小字号",ShortcutScope.Result,o=>o.ZoomOut,(o,k)=>o.ZoomOut=k)
    };
    public static string Name(Keys keys) {
        return new KeysConverter().ConvertToString(keys).Replace("Oemplus","加号").Replace("OemMinus","减号");
    }
    public bool Supports(Keys keys) {
        var code=keys & Keys.KeyCode;
        var mods=keys & Keys.Modifiers;
        if ((mods & ~(Keys.Alt|Keys.Control|Keys.Shift))!=0 || keys==(Keys.Alt|Keys.F4)) return false;
        if (code>=Keys.F1 && code<=Keys.F24) return true;
        if (Scope==ShortcutScope.Global && mods==Keys.None) return false;
        return (code>=Keys.A && code<=Keys.Z) || (code>=Keys.D0 && code<=Keys.D9) ||
            (code>=Keys.NumPad0 && code<=Keys.Divide) || code==Keys.Space || code==Keys.PrintScreen ||
            (code>=Keys.OemSemicolon && code<=Keys.Oemtilde) ||
            (code>=Keys.OemOpenBrackets && code<=Keys.OemQuotes);
    }
    public static bool Matches(Keys binding,Keys key,ShortcutScope scope) {
        if (binding==key) return true;
        // Preserve numeric keypad equivalents for the original result window bindings.
        if (scope!=ShortcutScope.Result) return false;
        return (binding==(Keys.Control|Keys.Oemplus) && key==(Keys.Control|Keys.Add)) ||
            (binding==(Keys.Control|Keys.OemMinus) && key==(Keys.Control|Keys.Subtract));
    }
    public Shortcut Conflict(Options options) {
        var key=Get(options);
        foreach(var other in All) {
            if (other==this || (Scope & other.Scope)==0) continue;
            var previous=other.Get(options);
            if (Matches(previous,key,other.Scope) || Matches(key,previous,Scope)) return other;
        }
        return null;
    }
    public static string Validate(Options options) {
        foreach(var item in All) {
            if (!item.Supports(item.Get(options))) return "请重新设置「"+item.Title+"」的快捷键。";
            var other=item.Conflict(options);
            if (other!=null) return "「"+item.Title+"」与「"+other.Title+"」快捷键冲突，请更换其中一项。";
        }
        return null;
    }
}
