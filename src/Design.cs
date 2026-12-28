using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Windows.Input;
using System.Windows.Threading;

partial class RippleWindows {
    bool motion=SystemParameters.ClientAreaAnimation;
    string bg {get{return dark?"#0F1714":"#EFF7F3";}}
    string surface {get{return dark?"#1B2622":"#FAFFFC";}}
    string ink {get{return dark?"#E1F2EB":"#13241E";}}
    string sub {get{return dark?"#B6CDC3":"#4C635A";}}
    string primary {get{return dark?"#83E5C2":"#006B50";}}
    string onPrimary {get{return dark?"#003829":"#FFFFFF";}}
    string tone {get{return dark?"#144638":"#BDF4DF";}}
    string shade {get{return dark?"#2C3D37":"#E1EEE8";}}
    string warn {get{return dark?"#FFB59F":"#963622";}}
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
    TextBlock Text(string value,double size=15,string color=null,bool medium=false) {
        return new TextBlock{Text=value,FontSize=size,Foreground=B(color??ink),FontWeight=medium?FontWeights.Medium:FontWeights.Normal,
            TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
    }
    TextBlock Glyph(string glyph,double size=20,string color=null){
        var t=Text(glyph,size,color);t.FontFamily=new FontFamily("Segoe MDL2 Assets");
        t.HorizontalAlignment=HorizontalAlignment.Center;t.TextWrapping=TextWrapping.NoWrap;return t;
    }
    Border Box(string fill,int radius,UIElement child, double x=0,double y=0){
        return new Border{Background=B(fill),CornerRadius=new CornerRadius(radius),Padding=Pad(x,y),Child=child};
    }
    Button Btn(string label,Action click,string glyph="",bool solid=false,bool soft=false){
        string fg=solid?onPrimary:primary;
        var h=Stack(true);
        if(glyph!="") h.Children.Add(Gap(Glyph(glyph,18,fg),0,0,0,label==""?0:9));
        if(label!="")h.Children.Add(Text(label,14,fg,true));
        Button b=new Button{Content=h,Height=44,Background=B(solid?primary:soft?tone:"Transparent"),Foreground=B(fg),
            Padding=Pad(label==""?10:18,0)};
        if(label=="")b.Width=44;
        AutomationProperties.SetName(b,label);
        b.Click+=delegate {click();};return b;
    }
    Button Tool(string label,string icon,Action click){
        var b=Btn("",click,icon); b.ToolTip=label;AutomationProperties.SetName(b,label);return b;
    }
    static void Right(DockPanel p,UIElement b){DockPanel.SetDock(b,Dock.Right);p.Children.Add(b);}
    static void Bottom(DockPanel p,UIElement b){DockPanel.SetDock(b,Dock.Bottom);p.Children.Add(b);}
    static void DockTop(DockPanel p,UIElement b){DockPanel.SetDock(b,Dock.Top);p.Children.Add(b);}
    void Move(DependencyObject target,DependencyProperty property,double from,double to,int ms){
        if(!motion)return;
        var a=new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(ms)){
            EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
        ((IAnimatable)target).BeginAnimation(property,a);
    }
    void Enter(FrameworkElement el){
        if(!motion)return;
        var tr=new TranslateTransform();el.RenderTransform=tr;
        Move(tr,TranslateTransform.YProperty,14,0,280);
        Move(el,OpacityProperty,0,1,180);
    }
    FrameworkElement Switch(string label, bool value, Func<bool,bool> change,string enabled="",string disabled=""){
        var rail=new Border{Width=52,Height=32,CornerRadius=new CornerRadius(16),BorderThickness=new Thickness(2)};
        var dot=new Border{CornerRadius=new CornerRadius(12),HorizontalAlignment=HorizontalAlignment.Left};
        var slide=new TranslateTransform();dot.RenderTransform=slide;rail.Child=dot;
        var button=new Button{Style=(Style)Application.Current.Resources["SwitchButton"],Padding=new Thickness(0),Content=rail,Height=44,Width=58,Foreground=B(primary)};
        var caption=Text("",14,sub,true);
        Action<bool> render=animate=>{
            double end=value?22:6;
            rail.Background=B(value?primary:shade);rail.BorderBrush=B(value?primary:sub);
            dot.Background=B(value?onPrimary:sub);
            dot.Width=dot.Height=value?24:16;
            dot.Child=value?Glyph("\uE73E",13,primary):null;
            double start=slide.X;slide.X=end;
            if(animate)Move(slide,TranslateTransform.XProperty,start,end,230);
            caption.Text=value?enabled:disabled;
            caption.Foreground=B(value?primary:sub);
            AutomationProperties.SetName(button,label+(value?" on":" off"));
            button.ToolTip=label+(value?" • On":" • Off");
        };
        render(false);
        button.Click+=delegate {if(change(!value)){value=!value;render(true);}};
        if(enabled=="")return button;
        var group=Stack(true);
        group.Children.Add(Gap(caption,0,0,0,8));
        group.Children.Add(button);
        return group;
    }
    FrameworkElement Row(string title,string desc,FrameworkElement right,string icon="",int palette=0){
        var d=new DockPanel();
        if(right!=null) Right(d,Gap(right,0,0,16));
        if(icon!=""){
            string[] fills={"#C6F6E4","#C3EEDF","#FFDCC8","#D9E5FF","#FFDCED"};
            string[] colors={"#00553E","#165745","#863F20","#345188","#7F3456"};
            var badge=Box(fills[palette],19,Glyph(icon,21,colors[palette]));badge.Width=badge.Height=44;
            d.Children.Add(Gap(badge,0,0,0,16));
        }
        var s=Stack();s.Children.Add(Text(title,16,ink,true));
        if(desc!="")s.Children.Add(Gap(Text(desc,14,sub),5));
        d.Children.Add(s);
        return Gap(Box(surface,17,d,19,14),0,4);
    }
    void Label(StackPanel p,string text){p.Children.Add(Gap(Text(text,15,primary,true),20,10,5));}
    void Note(StackPanel p,string text){p.Children.Add(Gap(Text(text,15,sub),0,18,3));}
    void Toggle(StackPanel p,string name,string detail,bool selected,Action<bool> change){
        p.Children.Add(Row(name,detail,Switch(name,selected,v=>{change(v);return true;})));
    }
    static Path Shape(string path,string color){
        return new Path{Data=Geometry.Parse(path),Fill=B(color)};
    }
    // A ten-lobed Material shape built from a smooth polar curve.
    static Path Bloom(double cx,double cy,double r,string color){
        var points=new PointCollection();
        for(int i=0;i<240;i++){
            double a=i*Math.PI/120, radius=r*(1+0.069*Math.Cos(10*a));
            points.Add(new Point(cx+radius*Math.Cos(a),cy+radius*Math.Sin(a)));
        }
        var g=new StreamGeometry();
        using(var c=g.Open()){c.BeginFigure(points[0],true,true);c.PolyLineTo(points,true,true);}
        g.Freeze();return new Path{Data=g,Fill=B(color)};
    }
    static void Put(Canvas c,UIElement el,double x=0,double y=0){Canvas.SetLeft(el,x);Canvas.SetTop(el,y);c.Children.Add(el);}
    Viewbox Mark(bool large){
        var c=new Canvas{Width=large?300:100,Height=large?185:100};
        if(large){
            // Soft ripples behind the app icon.
            foreach(int width in new[]{286,228})
                Put(c,new Ellipse{Width=width,Height=width/2,Stroke=B(primary),StrokeThickness=3,Opacity=0.22},150-width/2,94-width/4);
        }
        var core=new Canvas{Width=100,Height=100};
        Put(core,Bloom(50,50,46,"#006B50"));
        Put(core,Shape("M50 17 A33 33 0 1 1 49.99 17 Z M50 24 A26 26 0 1 1 49.99 24 Z M50 30 A20 20 0 1 1 49.99 30 Z M50 37 A13 13 0 1 1 49.99 37 Z M50 43 A7 7 0 1 1 49.99 43 Z","#BDFFE3"));
        var spin=new RotateTransform(0,50,50);
        core.RenderTransform=spin;
        if(large){
            var v=new Viewbox{Width=160,Height=160,Child=core};
            Put(c,v,72,14);Move(spin,RotateTransform.AngleProperty,-16,0,520);
        }else Put(c,core);
        return new Viewbox{Child=c,Width=large?double.NaN:43,Height=large?double.NaN:43,Stretch=Stretch.Uniform};
    }
}


