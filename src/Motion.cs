using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

// Centralized Material 3 Expressive motion tokens, easing curves,
// interruptible helpers, and minimal linear loading/progress indicator.
partial class RippleWindows {
    // Semantic durations (milliseconds).
    const int MotionInstant  = 0;
    const int MotionFeedback = 80;
    const int MotionQuick    = 120;
    const int MotionShort    = 180;
    const int MotionMedium   = 240;
    const int MotionLong     = 320;
    const int MotionExtended = 420;

    enum DrawReason {
        Initial,
        Navigate,
        ThemeChange,
        RailToggle,
        StateUpdate,
        LocalControl
    }

    static readonly IEasingFunction SpatialEase = FreezeEase(new CubicEase{EasingMode=EasingMode.EaseOut});
    static readonly IEasingFunction SwitchSpringEase = FreezeEase(new BackEase{EasingMode=EasingMode.EaseOut,Amplitude=0.16});
    static readonly IEasingFunction EffectsEase = FreezeEase(new CubicEase{EasingMode=EasingMode.EaseOut});
    static readonly IEasingFunction EnterEase = FreezeEase(new QuarticEase{EasingMode=EasingMode.EaseOut});
    static readonly IEasingFunction ExitEase = FreezeEase(new QuadraticEase{EasingMode=EasingMode.EaseIn});

    static IEasingFunction FreezeEase(Freezable ease){
        ease.Freeze();
        return (IEasingFunction)ease;
    }

    bool motion = SystemParameters.ClientAreaAnimation;
    string lastPage = "";
    ScrollViewer pageScroller;
    Border railBorder;
    FrameworkElement mainColumn;
    Button railToggleBtn;
    FrameworkElement railWordmark;
    FrameworkElement railFootExpanded;
    FrameworkElement railFootCollapsed;
    ScrollViewer railScroller;
    readonly System.Collections.Generic.List<Button> railNavButtons = new System.Collections.Generic.List<Button>();
    readonly System.Collections.Generic.List<FrameworkElement> railLabels = new System.Collections.Generic.List<FrameworkElement>();
    readonly System.Collections.Generic.List<FrameworkElement> railHeaders = new System.Collections.Generic.List<FrameworkElement>();
    readonly System.Collections.Generic.List<FrameworkElement> railDividers = new System.Collections.Generic.List<FrameworkElement>();
    int railAnimGen;
    double lastRailWidth = 224;
    LinearProgressBar activeProgress;
    bool updateBarVisible;

    void RefreshMotionPreference(){
        bool enabled = SystemParameters.ClientAreaAnimation;
        if(enabled == motion) return;
        motion = enabled;
        if(activeProgress != null) activeProgress.SetMotionEnabled(motion);
    }

    // In-place rail expand/collapse: keeps page tree mounted, never jumps icons,
    // fades labels before width clips them, and caches main content only mid-flight.
    void ApplyRailState(bool animate){
        if(railBorder == null) return;
        bool useAnim = animate && motion;
        int gen = ++railAnimGen;
        double targetW = railCollapsed ? 64 : 224;
        double targetBtnW = railCollapsed ? 32 : 192;
        int dur = 200;

        if(railToggleBtn != null){
            var offset=(TranslateTransform)railToggleBtn.RenderTransform;
            double x=targetW-64;
            if(useAnim)AnimateDouble(offset,offset,TranslateTransform.XProperty,x,dur,SpatialEase);
            else { offset.BeginAnimation(TranslateTransform.XProperty,null); offset.X=x; }
            string tip = railCollapsed ? "Expand menu" : "Collapse menu";
            railToggleBtn.ToolTip = tip;
            System.Windows.Automation.AutomationProperties.SetName(railToggleBtn, tip);
        }
        if(railScroller != null){
            railScroller.VerticalScrollBarVisibility = railCollapsed ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Auto;
        }

        // Crossfade labels/headers/dividers with faster exit so text never clips mid-letter.
        double lblTo = railCollapsed ? 0.0 : 1.0;
        double divTo = railCollapsed ? 1.0 : 0.0;
        int lblDur = railCollapsed ? MotionFeedback : MotionShort;
        int divDur = railCollapsed ? MotionQuick : MotionFeedback;
        IEasingFunction lblEase = railCollapsed ? ExitEase : EffectsEase;
        IEasingFunction divEase = railCollapsed ? EffectsEase : ExitEase;

        if(railWordmark != null){
            if(useAnim) AnimateDouble(railWordmark, railWordmark, OpacityProperty, lblTo, lblDur, lblEase);
            else { railWordmark.BeginAnimation(OpacityProperty, null); railWordmark.Opacity = lblTo; }
            railWordmark.IsHitTestVisible = !railCollapsed;
        }
        for(int i = 0; i < railLabels.Count; i++){
            var el = railLabels[i];
            if(useAnim) AnimateDouble(el, el, OpacityProperty, lblTo, lblDur, lblEase);
            else { el.BeginAnimation(OpacityProperty, null); el.Opacity = lblTo; }
        }
        for(int i = 0; i < railHeaders.Count; i++){
            var el = railHeaders[i];
            if(useAnim) AnimateDouble(el, el, OpacityProperty, lblTo, lblDur, lblEase);
            else { el.BeginAnimation(OpacityProperty, null); el.Opacity = lblTo; }
        }
        for(int i = 0; i < railDividers.Count; i++){
            var el = railDividers[i];
            if(useAnim) AnimateDouble(el, el, OpacityProperty, divTo, divDur, divEase);
            else { el.BeginAnimation(OpacityProperty, null); el.Opacity = divTo; }
        }

        // Footer crossfade with Visibility cleanup so collapsed 480px layout stays uncrowded.
        if(railFootCollapsed != null){
            railFootCollapsed.Visibility = Visibility.Visible;
            railFootCollapsed.IsHitTestVisible = railCollapsed;
            if(useAnim){
                AnimateDouble(railFootCollapsed, railFootCollapsed, OpacityProperty, divTo, divDur, divEase, delegate {
                    if(gen == railAnimGen && !railCollapsed) railFootCollapsed.Visibility = Visibility.Collapsed;
                });
            } else {
                railFootCollapsed.BeginAnimation(OpacityProperty, null);
                railFootCollapsed.Opacity = divTo;
                railFootCollapsed.Visibility = railCollapsed ? Visibility.Visible : Visibility.Collapsed;
            }
        }
        if(railFootExpanded != null){
            railFootExpanded.Visibility = Visibility.Visible;
            railFootExpanded.IsHitTestVisible = !railCollapsed;
            if(useAnim){
                AnimateDouble(railFootExpanded, railFootExpanded, OpacityProperty, lblTo, lblDur, lblEase, delegate {
                    if(gen == railAnimGen && railCollapsed) railFootExpanded.Visibility = Visibility.Collapsed;
                });
            } else {
                railFootExpanded.BeginAnimation(OpacityProperty, null);
                railFootExpanded.Opacity = lblTo;
                railFootExpanded.Visibility = railCollapsed ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        // Animate pill/button widths in lockstep around the stationary x=32 icon center.
        for(int i = 0; i < railNavButtons.Count; i++){
            var btn = railNavButtons[i];
            btn.MinHeight=railCollapsed ? 32 : 0;
            if(useAnim) AnimateDouble(btn, btn, FrameworkElement.WidthProperty, targetBtnW, dur, SpatialEase);
            else { btn.BeginAnimation(FrameworkElement.WidthProperty, null); btn.Width = targetBtnW; }
        }

        if(useAnim){
            if(mainColumn != null && mainColumn.CacheMode == null){
                mainColumn.CacheMode = new BitmapCache(1.0);
            }
            AnimateDouble(railBorder, railBorder, FrameworkElement.WidthProperty, targetW, dur, SpatialEase, delegate {
                if(gen == railAnimGen && mainColumn != null){
                    mainColumn.CacheMode = null;
                }
            });
        } else {
            railBorder.BeginAnimation(FrameworkElement.WidthProperty, null);
            railBorder.Width = targetW;
            if(mainColumn != null) mainColumn.CacheMode = null;
        }
        lastRailWidth = targetW;
    }

    // Interruptible double animation starting from the currently rendered value.
    void AnimateDouble(IAnimatable target, DependencyObject obj, DependencyProperty property, double to, int ms, IEasingFunction easing=null, Action onComplete=null){
        double current = (double)obj.GetValue(property);
        if(!motion || ms <= 0 || Math.Abs(current - to) < 0.01){
            target.BeginAnimation(property, null);
            obj.SetValue(property, to);
            if(onComplete != null) onComplete();
            return;
        }
        var anim = new DoubleAnimation(current, to, TimeSpan.FromMilliseconds(ms)){
            EasingFunction = easing ?? SpatialEase,
            FillBehavior = FillBehavior.Stop
        };
        obj.SetValue(property, to);
        if(onComplete != null){
            anim.Completed += delegate { onComplete(); };
        }
        target.BeginAnimation(property, anim, HandoffBehavior.SnapshotAndReplace);
    }

    // Smooth monotonic color interpolation for mutable SolidColorBrush instances.
    void AnimateColor(SolidColorBrush brush, Color to, int ms){
        if(!motion || ms <= 0 || brush.Color == to){
            brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
            brush.Color = to;
            return;
        }
        var anim = new ColorAnimation(brush.Color, to, TimeSpan.FromMilliseconds(ms)){
            EasingFunction = EffectsEase,
            FillBehavior = FillBehavior.Stop
        };
        brush.Color = to;
        brush.BeginAnimation(SolidColorBrush.ColorProperty, anim, HandoffBehavior.SnapshotAndReplace);
    }

    static Color ParseColor(string hex){
        return (Color)ColorConverter.ConvertFromString(hex);
    }

    // Subtle non-flashing settle used only for deliberate workspace changes.
    void EnterWorkspace(FrameworkElement el){
        if(!motion) return;
        el.Opacity = 0.88;
        AnimateDouble(el, el, OpacityProperty, 1.0, MotionQuick, EffectsEase);
    }

    void EnterDialog(FrameworkElement el){
        if(!motion) return;
        var sc = new ScaleTransform(0.96, 0.96);
        el.RenderTransformOrigin = new Point(0.5, 0.5);
        el.RenderTransform = sc;
        el.Opacity = 0.0;
        AnimateDouble(sc, sc, ScaleTransform.ScaleXProperty, 1.0, MotionShort, EnterEase);
        AnimateDouble(sc, sc, ScaleTransform.ScaleYProperty, 1.0, MotionShort, EnterEase);
        AnimateDouble(el, el, OpacityProperty, 1.0, MotionQuick, EffectsEase);
    }

    // Reusable measured-height expandable section with interruptible open/close.
    FrameworkElement Accordion(string title, string subtitle, FrameworkElement body, bool initiallyOpen=false){
        bool open = initiallyOpen;
        var outer = Stack();
        var clip = new Border{
            ClipToBounds = true,
            Height = open ? Double.NaN : 0,
            IsEnabled = open,
            Opacity = open ? 1.0 : 0.0,
            Child = body
        };
        var chevron = Glyph("\uE76C", 13, sub);
        var rotate = new RotateTransform(open ? 90 : 0);
        chevron.RenderTransformOrigin = new Point(0.5, 0.5);
        chevron.RenderTransform = rotate;

        var header = new DockPanel();
        Right(header, Gap(chevron, 0, 0, 10));
        var text = Stack();
        text.Children.Add(Text(title, 14, ink, true));
        if(subtitle != "") text.Children.Add(Gap(Text(subtitle, 12, sub), 2));
        header.Children.Add(text);
        var triggerCard = Box(surface, ShapeL, header, 16, 12);
        var trigger = new Button{
            Style = (Style)Application.Current.Resources["CardButton"],
            Content = triggerCard,
            Padding = new Thickness(0),
            Foreground = B(primary),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Tag = new CornerRadius(ShapeL)
        };

        trigger.Click += delegate {
            open = !open;
            if(open){
                clip.IsEnabled = true;
                body.Measure(new Size(Math.Max(1, clip.ActualWidth > 0 ? clip.ActualWidth : 640), Double.PositiveInfinity));
                double target = body.DesiredSize.Height;
                if(Double.IsNaN(clip.Height)) clip.Height = clip.ActualHeight;
                AnimateDouble(rotate, rotate, RotateTransform.AngleProperty, 90, MotionShort, SpatialEase);
                AnimateDouble(clip, clip, OpacityProperty, 1.0, MotionQuick, EffectsEase);
                AnimateDouble(clip, clip, HeightProperty, target, MotionMedium, SpatialEase, delegate {
                    if(open) clip.Height = Double.NaN;
                });
            } else {
                clip.IsEnabled = false;
                if(Double.IsNaN(clip.Height)) clip.Height = clip.ActualHeight;
                AnimateDouble(rotate, rotate, RotateTransform.AngleProperty, 0, MotionShort, SpatialEase);
                AnimateDouble(clip, clip, OpacityProperty, 0.0, MotionQuick, EffectsEase);
                AnimateDouble(clip, clip, HeightProperty, 0, MotionMedium, SpatialEase);
            }
        };

        outer.Children.Add(trigger);
        outer.Children.Add(clip);
        return outer;
    }

    // Minimal Material linear bar:
    // - Loading (indeterminate): expands forward, glides, and contracts cleanly into the right end.
    // - Progress (determinate): progressive rounded fill from 0 to target percentage.
    sealed class LinearProgressBar : FrameworkElement {
        const double TrackHeight = 4.0;
        const double IndeterminateSpeed = 0.72; // sweeps per second
        const double ProgressEaseRate = 12.0;   // per second

        Brush activeBrush;
        Brush trackBrush;
        bool motionEnabled;
        bool playing;
        bool hooked;
        bool minimized;
        Window hostWindow;

        double targetProgress = -1; // < 0 means indeterminate loading
        double shownProgress = 0;
        double windowCycle;
        readonly Stopwatch clock = new Stopwatch();
        long lastTicks;

        public bool IsRenderHooked { get { return hooked; } }

        public LinearProgressBar(Brush active, Brush track, bool allowMotion){
            Height = 10;
            ClipToBounds = true;
            IsHitTestVisible = false;
            motionEnabled = allowMotion;
            SetBrushes(active, track);
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            IsVisibleChanged += OnVisibleChanged;
        }

        public static void ComputeIndeterminateSpan(double cycle, out double startFrac, out double endFrac){
            double c = cycle - Math.Floor(cycle);
            // Lead edge eases out swiftly to the right end (0.00 -> 0.65), then holds at 1.0.
            if(c < 0.65){
                double p = c / 0.65;
                endFrac = 1.0 - Math.Pow(1.0 - p, 2.3);
            } else {
                endFrac = 1.0;
            }
            // Trail edge starts after a brief delay (0.24) so the bar expands, then catches up
            // so the bar contracts smoothly into the right edge (0.24 -> 0.92).
            if(c < 0.24){
                startFrac = 0.0;
            } else if(c < 0.92){
                double p = (c - 0.24) / 0.68;
                startFrac = p * p * (3.0 - 2.0 * p);
            } else {
                startFrac = 1.0;
            }
            if(endFrac < startFrac) endFrac = startFrac;
        }

        public void SetBrushes(Brush active, Brush track){
            activeBrush = active;
            trackBrush = track;
            InvalidateVisual();
        }

        public void SetMotionEnabled(bool enabled){
            motionEnabled = enabled;
            UpdateRenderLoop();
            InvalidateVisual();
        }

        public void SetState(int percent, bool isPlaying){
            double next = percent < 0 ? -1 : Math.Max(0, Math.Min(1, percent / 100.0));
            bool modeChanged = (next < 0) != (targetProgress < 0);
            bool resetBackward = next >= 0 && targetProgress >= 0 && next < targetProgress;
            targetProgress = next;
            if(resetBackward || (next >= 0 && (modeChanged || !motionEnabled))){
                shownProgress = next;
            }
            playing = isPlaying;
            if(!motionEnabled && next >= 0){
                shownProgress = next;
            }
            UpdateRenderLoop();
            InvalidateVisual();
        }

        // Deterministic state helper for tests.
        public void ForceSample(double cycle, int percent){
            windowCycle = cycle;
            targetProgress = percent < 0 ? -1 : Math.Max(0, Math.Min(1, percent / 100.0));
            if(targetProgress >= 0) shownProgress = targetProgress;
            InvalidateVisual();
        }

        void OnLoaded(object sender, RoutedEventArgs e){
            hostWindow = Window.GetWindow(this);
            if(hostWindow != null){
                minimized = hostWindow.WindowState == WindowState.Minimized;
                hostWindow.StateChanged += OnWindowStateChanged;
            }
            UpdateRenderLoop();
        }

        void OnUnloaded(object sender, RoutedEventArgs e){
            if(hostWindow != null){
                hostWindow.StateChanged -= OnWindowStateChanged;
                hostWindow = null;
            }
            DetachLoop();
        }

        void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e){
            UpdateRenderLoop();
        }

        void OnWindowStateChanged(object sender, EventArgs e){
            minimized = hostWindow != null && hostWindow.WindowState == WindowState.Minimized;
            UpdateRenderLoop();
        }

        void UpdateRenderLoop(){
            bool needsIndeterminate = targetProgress < 0 && playing;
            bool needsSmoothing = targetProgress >= 0 && Math.Abs(targetProgress - shownProgress) > 0.002;
            bool needsLoop = motionEnabled && IsLoaded && IsVisible && !minimized && (needsIndeterminate || needsSmoothing);
            if(needsLoop && !hooked){
                lastTicks = clock.ElapsedTicks;
                if(!clock.IsRunning) clock.Start();
                CompositionTarget.Rendering += OnRenderFrame;
                hooked = true;
            } else if(!needsLoop && hooked){
                DetachLoop();
            }
        }

        void DetachLoop(){
            if(hooked){
                CompositionTarget.Rendering -= OnRenderFrame;
                hooked = false;
            }
            clock.Stop();
        }

        void OnRenderFrame(object sender, EventArgs e){
            long now = clock.ElapsedTicks;
            double dt = (now - lastTicks) / (double)Stopwatch.Frequency;
            lastTicks = now;
            if(dt <= 0) return;
            if(dt > 0.05) dt = 0.05;

            if(targetProgress < 0 && playing){
                windowCycle = (windowCycle + IndeterminateSpeed * dt) % 1.0;
            } else if(targetProgress >= 0){
                double diff = targetProgress - shownProgress;
                if(Math.Abs(diff) < 0.001) shownProgress = targetProgress;
                else shownProgress += diff * Math.Min(1.0, ProgressEaseRate * dt);
            }

            InvalidateVisual();
            UpdateRenderLoop();
        }

        protected override void OnRender(DrawingContext dc){
            double w = ActualWidth;
            double h = ActualHeight;
            if(w <= 4 || h <= 4) return;
            double y = (h - TrackHeight) / 2.0;
            double r = TrackHeight / 2.0;

            dc.DrawRoundedRectangle(trackBrush, null, new Rect(0, y, w, TrackHeight), r, r);

            double winStart, winEnd;
            if(targetProgress < 0){
                double s, e;
                ComputeIndeterminateSpan(windowCycle, out s, out e);
                winStart = w * s;
                winEnd = w * e;
            } else {
                winStart = 0;
                winEnd = Math.Max(0, Math.Min(w, w * shownProgress));
            }

            if(winEnd - winStart > 0.75){
                dc.DrawRoundedRectangle(activeBrush, null, new Rect(winStart, y, winEnd - winStart, TrackHeight), r, r);
            }
        }
    }
}
