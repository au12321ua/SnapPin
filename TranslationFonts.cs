using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

static class TranslationFonts {
    public static Font Create(string name,int points,Font fallback) {
        if (!String.IsNullOrWhiteSpace(name)) {
            try {
                using (var family=new FontFamily(name)) {
                    if (family.IsStyleAvailable(FontStyle.Regular))
                        return new Font(family,points,FontStyle.Regular);
                }
            } catch (ArgumentException) { } // Previously selected font was uninstalled.
        }
        return new Font(fallback.FontFamily,points);
    }

    public static void Populate(ComboBox list,string current) {
        var names=new SortedDictionary<string,string>(StringComparer.CurrentCultureIgnoreCase);
        foreach (var family in FontFamily.Families) {
            using (family) {
                if (!family.IsStyleAvailable(FontStyle.Regular) || family.Name.StartsWith("@")) continue;
                string label=family.GetName(2052);
                string id=family.GetName(1033);
                if (String.IsNullOrEmpty(label)) label=family.Name;
                if (String.IsNullOrEmpty(id)) id=family.Name;
                if (label!=id) label+="  ·  "+id;
                names[label]=id;
            }
        }
        list.BeginUpdate();
        try {
            list.Items.Add(new Choice("默认（微软雅黑 UI）",""));
            int index=0;
            foreach (var item in names) {
                int i=list.Items.Add(new Choice(item.Key,item.Value));
                if (String.Equals(current,item.Value,StringComparison.OrdinalIgnoreCase)) index=i;
            }
            list.SelectedIndex=index;
        } finally {list.EndUpdate();}
    }

    public sealed class Choice {
        readonly string title;
        public readonly string Name;
        public Choice(string label,string name) {title=label;Name=name;}
        public override string ToString() {return title;}
    }
}
