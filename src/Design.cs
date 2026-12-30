using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Shapes;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;

partial class RippleWindows {
    // Defaults: Sakura palette + Light mode.
    string paletteName="sakura";
    string themeMode="light"; // "light", "dark", or "system"

    void LoadLook(){
#if !TEST
        try {
            using(var key=Registry.CurrentUser.OpenSubKey(RepairKey)){
                if(key==null)return;
                string p=key.GetValue("LookPalette") as string;
                string m=key.GetValue("LookMode") as string;
                if(p=="sakura"||p=="mint"||p=="mono") paletteName=p;
                if(m=="light"||m=="dark"||m=="system") themeMode=m;
            }
        } catch(Exception){}
#endif
    }
    void SaveLook(){
#if !TEST
        try {
            using(var key=Registry.CurrentUser.CreateSubKey(RepairKey)){
                if(key==null)return;
                key.SetValue("LookPalette",paletteName);
                key.SetValue("LookMode",themeMode);
            }
        } catch(Exception){}
#endif
    }
    bool EffectiveDark(){
        if(themeMode=="dark")return true;
        if(themeMode=="light")return false;
        return WindowsDark();
    }
    void SetPalette(string name){
        if(name!="sakura"&&name!="mint"&&name!="mono")return;
        if(paletteName==name)return;
        paletteName=name;
        SaveLook();
        Background=B(bg);TintCaption(this);
        if(Content!=null)Draw(page,DrawReason.ThemeChange);
    }
    void SetThemeMode(string mode){
        if(mode!="light"&&mode!="dark"&&mode!="system")return;
        bool nextDark=mode=="dark"||(mode=="system"&&WindowsDark());
        if(themeMode==mode && dark==nextDark)return;
        themeMode=mode;
        dark=nextDark;
        SaveLook();
        Background=B(bg);TintCaption(this);
        if(Content!=null)Draw(page,DrawReason.ThemeChange);
    }

    // Palette-aware Material 3 tonal roles. Surface separation replaces harsh borders.
    string PickToken(string sL,string sD,string mL,string mD,string nL,string nD){
        if(paletteName=="mint")return dark?mD:mL;
        if(paletteName=="mono")return dark?nD:nL;
        return dark?sD:sL;
    }
    string bg {get{return PickToken("#F6ECEF","#120E10","#EAF2EE","#0C120F","#EFEFF2","#0E0E10");}}
    string surfaceLowest {get{return PickToken("#FFFFFF","#0C090B","#FFFFFF","#080D0B","#FFFFFF","#09090B");}}
    string surfaceLow {get{return PickToken("#FCF4F7","#191416","#F3F9F6","#121916","#F7F7F9","#151518");}}
    string surface {get{return PickToken("#FFFFFF","#211B1E","#FFFFFF","#18211D","#FFFFFF","#1B1B1F");}}
    string surfaceHigh {get{return PickToken("#F0E1E7","#2C2327","#E0ECE6","#222E28","#E6E6EA","#25252A");}}
    string surfaceHighest {get{return PickToken("#E7D4DC","#372D31","#D4E2DB","#2C3A34","#DCDCE2","#303036");}}
    string ink {get{return PickToken("#21171B","#F3E3E9","#12201A","#E2F1EA","#17171A","#F4F4F5");}}
    string sub {get{return PickToken("#604F56","#C4AEB6","#485E55","#A2BAB0","#52525B","#A7A7B2");}}
    string outline {get{return PickToken("#8A767E","#8E7A82","#6B8278","#70877D","#767680","#777782");}}
    string outlineVariant {get{return PickToken("#E1CED5","#3E3136","#C6D6CE","#2D3D36","#D2D2D8","#33333A");}}
    string primary {get{return PickToken("#9E335C","#FFB0CC","#006B50","#82E2BF","#27272A","#E4E4E7");}}
    string onPrimary {get{return PickToken("#FFFFFF","#630830","#FFFFFF","#003828","#FFFFFF","#18181B");}}
    string tone {get{return PickToken("#FFD8E6","#721A3D","#C0F1DA","#124938","#E2E2E7","#2F2F36");}}
    string onTone {get{return PickToken("#3B001B","#FFD8E6","#002116","#C2F2DC","#18181B","#F4F4F5");}}
    string secondaryContainer {get{return PickToken("#F3DFE7","#3A282F","#D5E8DF","#1F352D","#E8E8EE","#2A2A30");}}
    string onSecondaryContainer {get{return PickToken("#311E26","#F2D8E1","#102B21","#CCE6DC","#27272A","#E4E4E7");}}
    string shade {get{return surfaceHigh;}}
    string warn {get{return dark?"#FFB4A4":"#A33021";}}
    string warnContainer {get{return dark?"#3E201B":"#FDE3DF";}}
    string caution {get{return dark?"#FFD27D":"#7A4C00";}}
    string cautionContainer {get{return dark?"#3A2D16":"#FDF0D5";}}

    const int ShapeXS=4, ShapeS=8, ShapeM=12, ShapeL=16, ShapeXL=20, ShapeXXL=24;

    static readonly Dictionary<string,Brush> brushes=new Dictionary<string,Brush>();
    static Brush B(string color){
        if(!brushes.ContainsKey(color)){
            Brush b=(Brush)new BrushConverter().ConvertFromString(color);b.Freeze();brushes.Add(color,b);
        }
        return brushes[color];
    }
    static Thickness Pad(double x,double y){ return new Thickness(x,y,x,y); }
    static T Gap<T>(T el,double top=0,double bottom=0,double left=0,double right=0) where T:FrameworkElement {
        el.Margin=new Thickness(left,top,right,bottom); return el;
    }
    static StackPanel Stack(bool horizontal=false){
        return new StackPanel {Orientation=horizontal?Orientation.Horizontal:Orientation.Vertical,VerticalAlignment=VerticalAlignment.Center};
    }
    TextBlock Text(string value,double size=14,string color=null,bool medium=false,bool tabular=false) {
        var t=new TextBlock{Text=value,FontSize=size,Foreground=B(color??ink),FontWeight=medium?FontWeights.Medium:FontWeights.Normal,
            TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
        if(tabular)Typography.SetNumeralAlignment(t,FontNumeralAlignment.Tabular);
        return t;
    }
    Border Box(string fill,int radius,UIElement child, double x=0,double y=0){
        return new Border{Background=B(fill),CornerRadius=new CornerRadius(radius),Padding=Pad(x,y),Child=child};
    }
    Button Btn(string label,Action click,string glyph="",bool solid=false,bool soft=false){
        string fg=solid?onPrimary:soft?onSecondaryContainer:primary;
        string bgFill=solid?primary:soft?secondaryContainer:"Transparent";
        var h=Stack(true);
        if(glyph!="") h.Children.Add(Gap(Glyph(glyph,16,fg),0,0,0,label==""?0:7));
        if(label!="")h.Children.Add(Text(label,13,fg,true));
        Button b=new Button{Content=h,Height=36,Background=B(bgFill),Foreground=B(fg),
            Padding=Pad(label==""?0:16,0)};
        if(label==""){ b.Width=36; b.Height=36; b.Style=(Style)Application.Current.Resources["IconButton"]; }
        AutomationProperties.SetName(b,label);
        b.Click+=delegate {click();};return b;
    }
    Button Tool(string label,string icon,Action click,bool tonal=false){
        var b=Btn("",click,icon,false,tonal);
        b.ToolTip=label;
        AutomationProperties.SetName(b,label);
        return b;
    }
    Button Chip(string label,bool selected,Action click){
        string fg=selected?onTone:sub;
        string fill=selected?tone:surface;
        var h=Stack(true);
        if(selected)h.Children.Add(Gap(Glyph("\uE73E",12,fg),0,0,0,5));
        h.Children.Add(Text(label,12,fg,true));
        var b=new Button{
            Style=(Style)Application.Current.Resources["ChipButton"],
            Content=h,Height=30,Background=B(fill),Foreground=B(fg)
        };
        AutomationProperties.SetName(b,label);
        b.Click+=delegate {click();};
        return b;
    }
    // M3 Expressive connected button group: active item expands into a filled pill.
    FrameworkElement Segmented(string[] labels,int selected,Action<int> choose,string[] tintBg=null,string[] tintFg=null,string[] activeBg=null,string[] activeFg=null){
        var row=Stack(true);
        for(int i=0;i<labels.Length;i++){
            int index=i;
            bool active=i==selected;
            double tl=(i==0||active)?ShapeL:ShapeXS;
            double bl=(i==0||active)?ShapeL:ShapeXS;
            double tr=(i==labels.Length-1||active)?ShapeL:ShapeXS;
            double br=(i==labels.Length-1||active)?ShapeL:ShapeXS;
            string fg=active?((activeFg!=null && i<activeFg.Length)?activeFg[i]:onPrimary):((tintFg!=null && i<tintFg.Length)?tintFg[i]:onSecondaryContainer);
            string fill=active?((activeBg!=null && i<activeBg.Length)?activeBg[i]:primary):((tintBg!=null && i<tintBg.Length)?tintBg[i]:surfaceHigh);
            var h=Stack(true);
            if(active) h.Children.Add(Gap(Glyph("\uE73E",12,fg),0,0,0,6));
            h.Children.Add(Text(labels[i],13,fg,true));
            var b=new Button{
                Style=(Style)Application.Current.Resources["SegmentButton"],
                Content=h,Height=34,Background=B(fill),Foreground=B(fg),
                Tag=new CornerRadius(tl,tr,br,bl),Padding=Pad(active?16:14,0)
            };
            AutomationProperties.SetName(b,labels[i]);
            b.Click+=delegate {choose(index);};
            row.Children.Add(i==0?b:Gap(b,0,0,3));
        }
        return row;
    }
    static void Right(DockPanel p,UIElement b){DockPanel.SetDock(b,Dock.Right);p.Children.Add(b);}
    static void Bottom(DockPanel p,UIElement b){DockPanel.SetDock(b,Dock.Bottom);p.Children.Add(b);}
    static void DockTop(DockPanel p,UIElement b){DockPanel.SetDock(b,Dock.Top);p.Children.Add(b);}
    FrameworkElement Switch(string label, bool value, Func<bool,bool> change,string enabled="",string disabled=""){
        var railBg=new SolidColorBrush(ParseColor(value?primary:surfaceHigh));
        var railStroke=new SolidColorBrush(ParseColor(value?primary:outline));
        var dotFill=new SolidColorBrush(ParseColor(value?onPrimary:outline));
        var rail=new Border{Width=46,Height=26,CornerRadius=new CornerRadius(13),BorderThickness=new Thickness(1.8),Background=railBg,BorderBrush=railStroke};
        var dot=new Border{Width=value?18:12,Height=value?18:12,CornerRadius=new CornerRadius(9),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,Background=dotFill};
        var slide=new TranslateTransform(value?20:5,0);
        dot.RenderTransform=slide;rail.Child=dot;
        var button=new Button{Style=(Style)Application.Current.Resources["SwitchButton"],Padding=new Thickness(0),Content=rail,Height=34,Width=50,Foreground=B(primary)};
        var caption=Text("",12,sub,true);
        Action<bool> render=animate=>{
            double endX=value?20:5;
            double endSize=value?18:12;
            Color targetRailBg=ParseColor(value?primary:surfaceHigh);
            Color targetRailStroke=ParseColor(value?primary:outline);
            Color targetDot=ParseColor(value?onPrimary:outline);
            dot.Child=value?Glyph("\uE73E",10,primary):null;
            if(animate && motion){
                AnimateDouble(slide,slide,TranslateTransform.XProperty,endX,MotionShort,SwitchSpringEase);
                AnimateDouble(dot,dot,FrameworkElement.WidthProperty,endSize,MotionQuick,SpatialEase);
                AnimateDouble(dot,dot,FrameworkElement.HeightProperty,endSize,MotionQuick,SpatialEase);
                AnimateColor(railBg,targetRailBg,MotionQuick);
                AnimateColor(railStroke,targetRailStroke,MotionQuick);
                AnimateColor(dotFill,targetDot,MotionQuick);
            } else {
                slide.BeginAnimation(TranslateTransform.XProperty,null);
                slide.X=endX;
                dot.BeginAnimation(FrameworkElement.WidthProperty,null);
                dot.BeginAnimation(FrameworkElement.HeightProperty,null);
                dot.Width=dot.Height=endSize;
                railBg.BeginAnimation(SolidColorBrush.ColorProperty,null);
                railBg.Color=targetRailBg;
                railStroke.BeginAnimation(SolidColorBrush.ColorProperty,null);
                railStroke.Color=targetRailStroke;
                dotFill.BeginAnimation(SolidColorBrush.ColorProperty,null);
                dotFill.Color=targetDot;
            }
            caption.Text=value?enabled:disabled;
            caption.Foreground=B(value?primary:sub);
            AutomationProperties.SetName(button,label+(value?" on":" off"));
            button.ToolTip=label+(value?" | On":" | Off");
        };
        render(false);
        button.Click+=delegate {if(change(!value)){value=!value;render(true);}};
        if(enabled=="")return button;
        var group=Stack(true);
        group.Children.Add(Gap(caption,0,0,0,6));
        group.Children.Add(button);
        return group;
    }
    // Cohesive palette-matched icon badge.
    Border BadgeIcon(string icon,int palette,int size=36){
        bool primaryTone=palette%2==0;
        var b=Box(primaryTone?tone:secondaryContainer,ShapeM,Glyph(icon,size*0.48,primaryTone?onTone:onSecondaryContainer));
        b.Width=b.Height=size;
        return b;
    }
    FrameworkElement Row(string title,string desc,FrameworkElement right,string icon="",int palette=0){
        var d=new DockPanel();
        if(right!=null) Right(d,Gap(right,0,0,12));
        if(icon!="") d.Children.Add(Gap(BadgeIcon(icon,palette,36),0,0,0,12));
        var s=Stack();s.Children.Add(Text(title,14,ink,true));
        if(desc!="")s.Children.Add(Gap(Text(desc,12,sub),2));
        d.Children.Add(s);
        return Gap(Box(surface,ShapeL,d,16,11),0,2);
    }
    FrameworkElement StatChip(string value,string caption){
        var s=Stack();
        s.Children.Add(Text(value,20,onTone,true,true));
        var cap=Text(caption,11,onTone);cap.Opacity=0.76;
        s.Children.Add(cap);
        return Box(surfaceLowest,ShapeM,s,11,8);
    }
    // Shapes consecutive Border rows inside a panel into a connected M3 list group.
    void ApplyGroup(StackPanel group){
        var items=new List<Border>();
        for(int i=0;i<group.Children.Count;i++){
            var border=group.Children[i] as Border;
            if(border!=null) items.Add(border);
            else {
                var btn=group.Children[i] as Button;
                if(btn!=null && btn.Content is Border) items.Add((Border)btn.Content);
            }
        }
        for(int i=0;i<items.Count;i++){
            double top=(i==0)?ShapeL:ShapeXS;
            double bot=(i==items.Count-1)?ShapeL:ShapeXS;
            items[i].CornerRadius=new CornerRadius(top,top,bot,bot);
            items[i].Margin=new Thickness(0,0,0,i==items.Count-1?6:2);
            var parentBtn=items[i].Parent as Button;
            if(parentBtn!=null && parentBtn.Style==Application.Current.Resources["CardButton"])
                parentBtn.Tag=items[i].CornerRadius;
        }
    }
    void Label(StackPanel p,string text){p.Children.Add(Gap(Text(text,12,primary,true),p.Children.Count==0?0:14,7));}
    void Note(StackPanel p,string text){p.Children.Add(Gap(Text(text,13,sub),0,10));}
    void Toggle(StackPanel p,string name,string detail,bool selected,Action<bool> change){
        p.Children.Add(Row(name,detail,Switch(name,selected,v=>{change(v);return true;})));
    }
    static void Put(Canvas c,UIElement el,double x=0,double y=0){Canvas.SetLeft(el,x);Canvas.SetTop(el,y);c.Children.Add(el);}
    // Frozen Material You polar shape contours distorted by a directional ripple wave.
    static readonly Geometry LogoOuterL=RippledShape(50,50,41.5,6,0.065,0.2,3.8,4.4,0.45);
    static readonly Geometry LogoMidL=RippledShape(50,50,27.5,4,0.105,Math.PI/4.0,3.2,3.8,-0.55);
    static readonly Geometry LogoCoreL=RippledShape(50,50,13.2,3,0.085,-0.5,1.6,3.0,0.8);
    static readonly Geometry LogoOuterS=RippledShape(50,50,41.5,6,0.065,0.2,3.2,4.4,0.45);
    static readonly Geometry LogoMidS=RippledShape(50,50,27.5,4,0.105,Math.PI/4.0,2.6,3.8,-0.55);
    static readonly Geometry LogoCoreS=RippledShape(50,50,14.6,3,0.085,-0.5,1.2,3.0,0.8);
    static StreamGeometry RippledShape(double cx,double cy,double radius,int lobes,double lobeAmp,double lobePhase,double waveAmp,double waveFreq,double wavePhase){
        var pts=new PointCollection();
        int count=160;
        double waveAngle=-0.58;
        for(int i=0;i<count;i++){
            double a=i*Math.PI*2.0/count;
            double baseR=radius*(1.0+lobeAmp*Math.Cos(lobes*a+lobePhase));
            double proj=Math.Cos(a-waveAngle);
            double perp=Math.Sin(a-waveAngle);
            double ripple=waveAmp*Math.Sin(proj*waveFreq+wavePhase)*(0.55+0.45*Math.Abs(perp));
            double refract=waveAmp*0.32*Math.Sin(2.0*a+0.9);
            double r=Math.Max(2.0,baseR+ripple+refract);
            pts.Add(new Point(cx+r*Math.Cos(a),cy+r*Math.Sin(a)));
        }
        var g=new StreamGeometry();
        using(var c=g.Open()){
            c.BeginFigure(pts[0],true,true);
            c.PolyLineTo(pts,true,true);
        }
        g.Freeze();
        return g;
    }
    // Box-free Material You kinetic ripple logo using cached geometries.
    Viewbox Mark(bool large){
        string color=large?onTone:primary;
        var c=new Canvas{Width=100,Height=100};
        c.Children.Add(new Path{
            Data=large?LogoOuterL:LogoOuterS,Stroke=B(color),
            StrokeThickness=large?3.2:5.4,StrokeLineJoin=PenLineJoin.Round,Opacity=large?0.28:0.34
        });
        c.Children.Add(new Path{
            Data=large?LogoMidL:LogoMidS,Stroke=B(color),
            StrokeThickness=large?4.6:6.6,StrokeLineJoin=PenLineJoin.Round,Opacity=large?0.62:0.68
        });
        c.Children.Add(new Path{
            Data=large?LogoCoreL:LogoCoreS,Fill=B(color)
        });
        return new Viewbox{Child=c,Width=large?96:28,Height=large?96:28,Stretch=Stretch.Uniform};
    }
}
