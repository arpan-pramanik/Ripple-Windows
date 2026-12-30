using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

partial class RippleWindows {
    static readonly Dictionary<string,Geometry> iconCache=new Dictionary<string,Geometry>();

    // Material-inspired rounded 24x24 icon paths, frozen once to keep rendering fast.
    static readonly Dictionary<string,string> iconPaths=new Dictionary<string,string>{
        // Navigation destinations
        {"Overview",   "M4 10.5 L12 4 L20 10.5 V19 A1.5 1.5 0 0 1 18.5 20.5 H14.5 V14.5 H9.5 V20.5 H5.5 A1.5 1.5 0 0 1 4 19 Z"},
        {"Apps",       "M4 6 A2 2 0 0 1 6 4 H9 A2 2 0 0 1 11 6 V9 A2 2 0 0 1 9 11 H6 A2 2 0 0 1 4 9 Z M13 6 A2 2 0 0 1 15 4 H18 A2 2 0 0 1 20 6 V9 A2 2 0 0 1 18 11 H15 A2 2 0 0 1 13 9 Z M4 15 A2 2 0 0 1 6 13 H9 A2 2 0 0 1 11 15 V18 A2 2 0 0 1 9 20 H6 A2 2 0 0 1 4 18 Z M13 15 A2 2 0 0 1 15 13 H18 A2 2 0 0 1 20 15 V18 A2 2 0 0 1 18 20 H15 A2 2 0 0 1 13 18 Z"},
        {"Cleanup",    "M5 7 H19 M9.5 4.5 H14.5 M7 7 L7.8 18.2 A1.8 1.8 0 0 0 9.6 19.8 H14.4 A1.8 1.8 0 0 0 16.2 18.2 L17 7 M10.2 11 V16 M13.8 11 V16"},
        {"Appearance", "M12 4 C7.58 4 4 7.58 4 12 C4 16.42 7.58 20 12 20 C13.2 20 14.1 19.1 14.1 17.9 C14.1 17.3 13.9 16.8 13.5 16.4 C13.2 16.1 13 15.7 13 15.2 C13 14.3 13.8 13.5 14.7 13.5 H16.5 C18.5 13.5 20 11.9 20 10 C20 6.6 16.4 4 12 4 Z M8 12.8 A0.5 0.5 0 1 1 7.99 12.8 M8.6 8.8 A0.5 0.5 0 1 1 8.59 8.8 M12.2 7.4 A0.5 0.5 0 1 1 12.19 7.4 M15.8 9.2 A0.5 0.5 0 1 1 15.79 9.2"},
        {"Tune",       "M4 7 H10 M14 7 H20 M12 5.2 A1.8 1.8 0 1 1 11.99 5.2 M4 12 H6 M10 12 H20 M8 10.2 A1.8 1.8 0 1 1 7.99 10.2 M4 17 H14 M18 17 H20 M16 15.2 A1.8 1.8 0 1 1 15.99 15.2"},
        {"Windows",    "M4.5 5.5 A1.5 1.5 0 0 1 6 4 H18 A1.5 1.5 0 0 1 19.5 5.5 V14 A1.5 1.5 0 0 1 18 15.5 H6 A1.5 1.5 0 0 1 4.5 14 Z M9 19.5 H15 M12 15.5 V19.5"},
        {"Get apps",   "M12 4.5 V14.5 M8 10.5 L12 14.5 L16 10.5 M5 16.5 V18.2 A1.8 1.8 0 0 0 6.8 20 H17.2 A1.8 1.8 0 0 0 19 18.2 V16.5"},
        {"Components", "M12 3.8 L19.2 7.8 L12 11.8 L4.8 7.8 Z M4.8 12 L12 16 L19.2 12 M4.8 16.2 L12 20.2 L19.2 16.2"},
        {"Profiles",   "M6.5 4.8 A1.8 1.8 0 0 1 8.3 3 H15.7 A1.8 1.8 0 0 1 17.5 4.8 V20 L12 16.2 L6.5 20 Z"},
        {"Setup media","M5 5.8 A1.8 1.8 0 0 1 6.8 4 H14.5 L19 8.5 V18.2 A1.8 1.8 0 0 1 17.2 20 H6.8 A1.8 1.8 0 0 1 5 18.2 Z M9 4 V8.5 H15 M9 14 H15"},
        {"Activity",   "M12 4.5 A7.5 7.5 0 1 1 11.99 4.5 M12 8 V12.2 L15 14"},
        {"Restore",    "M6.5 9.5 H14 A4.5 4.5 0 1 1 14 18.5 H10 M9.5 6.5 L6.5 9.5 L9.5 12.5"},
        // Common UI glyphs mapped from legacy MDL2 codes
        {"\uE700", "M4.5 7 H19.5 M4.5 12 H19.5 M4.5 17 H19.5"},                                         // Menu
        {"\uE72C", "M19 8.5 A7.5 7.5 0 1 0 19.5 12.5 M19.5 4.5 V8.5 H15.5"},                            // Refresh
        {"\uE72A", "M5 12 H18.5 M13 6.5 L18.5 12 L13 17.5"},                                            // ArrowRight
        {"\uE73E", "M5.5 12.5 L10 17 L18.5 7.5"},                                                       // Check
        {"\uE711", "M6.5 6.5 L17.5 17.5 M17.5 6.5 L6.5 17.5"},                                          // Close
        {"\uE76C", "M9.5 6.5 L15 12 L9.5 17.5"},                                                        // ChevronRight
        {"\uE77B", "M12 4.5 A3.5 3.5 0 1 1 11.99 4.5 M5.5 19.5 C5.5 15.8 8.4 13.5 12 13.5 C15.6 13.5 18.5 15.8 18.5 19.5"}, // Account
        {"\uE7EF", "M12 3.8 L18.5 6.5 V11.5 C18.5 15.8 15.8 18.8 12 20.2 C8.2 18.8 5.5 15.8 5.5 11.5 V6.5 Z"}, // Shield
        {"\uE90F", "M14.8 4.8 A4.2 4.2 0 0 0 9.6 10.6 L4.8 15.4 A2 2 0 0 0 7.6 18.2 L12.4 13.4 A4.2 4.2 0 0 0 18.2 8.2 L15.6 10.8 L12.2 7.4 Z"}, // Wrench
        {"\uE721", "M10.5 4.5 A6 6 0 1 1 10.49 4.5 M15 15 L19.5 19.5"},                                 // Search
        {"\uE8C8", "M9 9 H18.2 A1.3 1.3 0 0 1 19.5 10.3 V18.7 A1.3 1.3 0 0 1 18.2 20 H9.8 A1.3 1.3 0 0 1 8.5 18.7 V10.3 A1.3 1.3 0 0 1 9.8 9 Z M15.5 9 V6 A1.5 1.5 0 0 0 14 4.5 H6 A1.5 1.5 0 0 0 4.5 6 V14 A1.5 1.5 0 0 0 6 15.5 H8.5"}, // Copy
        {"\uE838", "M4.5 7 A1.8 1.8 0 0 1 6.3 5.2 H9.8 L11.5 7 H17.7 A1.8 1.8 0 0 1 19.5 8.8 V17.2 A1.8 1.8 0 0 1 17.7 19 H6.3 A1.8 1.8 0 0 1 4.5 17.2 Z"}, // Folder
        {"\uE74E", "M5.5 6 A1.5 1.5 0 0 1 7 4.5 H15.5 L19 8 V18 A1.5 1.5 0 0 1 17.5 19.5 H7 A1.5 1.5 0 0 1 5.5 18 Z M8.5 4.5 V9 H14.5 V4.5 M8.5 19.5 V14 H15.5 V19.5"}, // Save
        {"\uE81E", "M12 4 L20 8.5 L12 13 L4 8.5 Z M4 13 L12 17.5 L20 13"},                              // Capture/Layers
        {"\uE8B7", "M4.5 7 A1.8 1.8 0 0 1 6.3 5.2 H9.8 L11.5 7 H17.7 A1.8 1.8 0 0 1 19.5 8.8 V17.2 A1.8 1.8 0 0 1 17.7 19 H6.3 A1.8 1.8 0 0 1 4.5 17.2 Z M12 10.5 V15.5 M9.5 13 L12 10.5 L14.5 13"}, // Load
        {"\uE896", "M12 4.5 V14.5 M8 10.5 L12 14.5 L16 10.5 M5 16.5 V18.2 A1.8 1.8 0 0 0 6.8 20 H17.2 A1.8 1.8 0 0 0 19 18.2 V16.5"}, // Download
        {"\uE777", "M19 12 A7 7 0 1 1 16.8 6.9 M19 4.5 V8.5 H15"},                                      // Restart
        {"\uE719", "M5 8 H19 L18 18.5 A1.5 1.5 0 0 1 16.5 20 H7.5 A1.5 1.5 0 0 1 6 18.5 Z M9 8 V6.5 A3 3 0 0 1 15 6.5 V8"}, // Store
        {"\uE706", "M12 4.5 V6.2 M12 17.8 V19.5 M4.5 12 H6.2 M17.8 12 H19.5 M6.7 6.7 L7.9 7.9 M16.1 16.1 L17.3 17.3 M17.3 6.7 L16.1 7.9 M7.9 16.1 L6.7 17.3 M12 8.2 A3.8 3.8 0 1 1 11.99 8.2"}, // Sun
        {"\uE7BA", "M12 4.5 L20.2 19 H3.8 Z M12 9.5 V13.5 M12 16.5 V16.6"},                             // Warning
        {"\uEA39", "M12 4 A8 8 0 1 1 11.99 4 M9 9 L15 15 M15 9 L9 15"}                                 // Error
    };

    // Map old MDL2 nav glyphs when callers pass navIcons[i].
    static string ResolveIconKey(string key){
        switch(key){
            case "\uE80F": return "Overview";
            case "\uE71D": return "Apps";
            case "\uE74D": return "Cleanup";
            case "\uE790": return "Appearance";
            case "\uE9E9": return "Tune";
            case "\uE770": return "Windows";
            case "\uE74C": return "Components";
            case "\uE7F1": return "Setup media";
            case "\uE81C": return "Activity";
            case "\uE7A7": return "Restore";
            default: return key;
        }
    }

    static Geometry GetIconGeometry(string key){
        string resolved=ResolveIconKey(key);
        Geometry g;
        if(!iconCache.TryGetValue(resolved,out g)){
            string data;
            if(!iconPaths.TryGetValue(resolved,out data)) return null;
            g=Geometry.Parse(data);
            g.Freeze();
            iconCache[resolved]=g;
        }
        return g;
    }

    FrameworkElement Glyph(string key,double size=18,string color=null,bool filled=false){
        Geometry data=GetIconGeometry(key);
        if(data==null){
            var t=Text(key,size,color);
            t.FontFamily=new FontFamily("Segoe MDL2 Assets");
            t.HorizontalAlignment=HorizontalAlignment.Center;
            t.TextWrapping=TextWrapping.NoWrap;
            return t;
        }
        var p=new Path{
            Data=data,
            Width=24,Height=24,
            Stroke=B(color??ink),
            StrokeThickness=filled?1.5:1.85,
            StrokeStartLineCap=PenLineCap.Round,
            StrokeEndLineCap=PenLineCap.Round,
            StrokeLineJoin=PenLineJoin.Round,
            Fill=filled?B(color??ink):Brushes.Transparent
        };
        if(filled && (ResolveIconKey(key)=="Overview" || ResolveIconKey(key)=="Profiles")){
            p.Opacity=1;
        } else {
            p.Fill=Brushes.Transparent;
        }
        var view=new System.Windows.Controls.Viewbox{
            Width=size,Height=size,
            Child=p,
            HorizontalAlignment=HorizontalAlignment.Center,
            VerticalAlignment=VerticalAlignment.Center,
            Stretch=Stretch.Uniform
        };
        return view;
    }
}
