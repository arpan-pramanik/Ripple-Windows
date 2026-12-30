using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media.Animation;
using System.Windows.Input;

partial class RippleWindows {
    readonly string[] features={"Transparency","News and weather","Built-in Copilot","Search artwork","Web suggestions","Windows tips","Game Bar tips","Feedback requests"};
    readonly string[] explanations={
        "Make see-through menus and the taskbar solid.",
        "Hide the Widgets or news button on the taskbar.",
        "Hide the older Windows Copilot shortcut. The separate app is listed under Apps.",
        "Remove illustrations and daily highlights from the search box.",
        "Reduce Bing results and recent search suggestions.",
        "Hide suggested apps and tips in Start and Settings.",
        "Hide the welcome panel when you start a game.",
        "Stop Windows asking you to rate features."};
    string Summary(long n,string one,string many){return n+" "+(n==1?one:many);}
    FrameworkElement ProgressIndicator(){
        var outer=new Grid{Height=10,ClipToBounds=true};
        activeProgress=new LinearProgressBar(B(primary),B(surfaceHighest),motion);
        activeProgress.SetState(percent,busy || authBusy || updating);
        outer.Children.Add(activeProgress);
        // Logical width mirror stays aligned with layout for deterministic diagnostics and tests.
        track=new Border{Height=4,CornerRadius=new CornerRadius(2),Background=B(primary),Opacity=0,Width=110,HorizontalAlignment=HorizontalAlignment.Left,IsHitTestVisible=false};
        outer.Children.Add(track);
        outer.SizeChanged+=delegate {
            if(track!=null && track.Parent==outer) ProgressWidth();
        };
        return outer;
    }
    void Draw(string name,DrawReason reason=DrawReason.Navigate){
        if(repairing || restartPending)name="Repair";
        string prevPage=page;
        double restoreScroll=(pageScroller!=null && name==prevPage && reason!=DrawReason.Navigate)?pageScroller.VerticalOffset:0;
        if(activeProgress!=null) activeProgress.SetState(percent,false);
        page=name; stageLabel=null;consoleBox=null;track=null;activeProgress=null;updateBar=null;pageScroller=null;
        railBorder=null;mainColumn=null;railToggleBtn=null;railWordmark=null;railFootExpanded=null;railFootCollapsed=null;railScroller=null;
        railNavButtons.Clear();railLabels.Clear();railHeaders.Clear();railDividers.Clear();
        if(page=="Repair"){RepairPage();lastPage=page;return;}
        if(page=="Welcome"){ DrawWelcome();lastPage=page;return; }
        var root=new DockPanel{Background=B(bg)};
        // Persistent rail layout: icon center is always at x=32px in both collapsed (64px) and expanded (224px) states.
        var leftInner=new DockPanel{Width=224,HorizontalAlignment=HorizontalAlignment.Left};
        // Line up the brand and menu with the page title.
        var railTop=new Grid{Height=40,Margin=new Thickness(0,16,0,6)};
        var brand=Stack(true);
        brand.HorizontalAlignment=HorizontalAlignment.Left;
        brand.Margin=new Thickness(18,0,0,0);
        var logo=Mark(false);logo.Width=28;logo.Height=28;
        brand.Children.Add(logo);
        var wordText=Text("Ripple Windows",15,ink,true);
        wordText.TextWrapping=TextWrapping.NoWrap;
        brand.Children.Add(Gap(wordText,0,0,8));
        railWordmark=brand;
        railTop.Children.Add(brand);
        var toggle=Tool(railCollapsed?"Expand menu":"Collapse menu","\uE700",ToggleRail);
        toggle.Width=32;toggle.Height=32;
        toggle.HorizontalAlignment=HorizontalAlignment.Left;
        toggle.Margin=new Thickness(16,0,0,0);
        toggle.RenderTransform=new TranslateTransform();
        railToggleBtn=toggle;
        railTop.Children.Add(toggle);
        DockTop(leftInner,railTop);
        // Pinned footer: collapsed icon button and expanded card share bottom slot and crossfade without clipping.
        var footHost=new Grid{Margin=new Thickness(0,12,0,12)};
        string accTip=account.IsSignedIn?(account.DisplayName+" ("+account.email+")"):"Offline mode. Click to sign in.";
        var accIconBtn=Tool(accTip,"\uE77B",()=>{ if(account.IsSignedIn) SignOut(); else OpenSignIn(); },account.IsSignedIn);
        accIconBtn.Width=32;accIconBtn.Height=32;
        accIconBtn.HorizontalAlignment=HorizontalAlignment.Left;
        accIconBtn.VerticalAlignment=VerticalAlignment.Bottom;
        accIconBtn.Margin=new Thickness(16,0,0,0);
        accIconBtn.IsEnabled=!changing;
        railFootCollapsed=accIconBtn;
        footHost.Children.Add(accIconBtn);
        var footExp=Stack();
        footExp.Margin=new Thickness(16,0,16,0);
        footExp.Children.Add(Gap(AccountCard(false),0,8));
        footExp.Children.Add(Gap(LinkBtn("Terms and conditions",ShowTerms,12,sub),0,2,4));
        var meta=new DockPanel{Margin=new Thickness(4,0,4,0)};
        var web=LinkBtn("arpanpramanik.in",()=>Open("https://arpanpramanik.in"),12,primary);
        Right(meta,web);
        meta.Children.Add(Text("v1.0.5",11,sub));
        footExp.Children.Add(meta);
        railFootExpanded=footExp;
        footHost.Children.Add(footExp);
        Bottom(leftInner,footHost);
        // Keep group spacing independent of how tall the rows are.
        var nav=Stack();nav.VerticalAlignment=VerticalAlignment.Top;
        const int headingHeight=22,sectionGap=8;
        Button selectedPage=null;
        int[] order={0,2,3,1,7,4,8,12,13,9,10,11,5,6};
        foreach(int i in order) {
            if(i==0 || i==8 || i==5){
                string sectionTitle=i==0?"OPTIMIZE":i==8?"TOOLS":"SYSTEM";
                var secGrid=new Grid{Height=headingHeight,Margin=new Thickness(0,i==0?0:sectionGap,0,0)};
                var div=new Border{Background=B(outlineVariant),Height=1,Width=22,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(21,0,0,0)};
                var hdr=Text(sectionTitle,11,sub,true);
                hdr.TextWrapping=TextWrapping.NoWrap;
                hdr.HorizontalAlignment=HorizontalAlignment.Left;
                hdr.VerticalAlignment=VerticalAlignment.Center;
                hdr.Margin=new Thickness(20,0,0,0);
                secGrid.Children.Add(div);
                secGrid.Children.Add(hdr);
                railDividers.Add(div);
                railHeaders.Add(hdr);
                nav.Children.Add(secGrid);
            }
            string dest=navNames[i]; bool active=dest==page;
            string fg=active?onTone:sub;
            var rowGrid=new Grid();
            var iconSlot=RailIcon(dest,fg,active,reason==DrawReason.Navigate&&prevPage!=name);
            iconSlot.Width=18;iconSlot.Height=18;
            iconSlot.HorizontalAlignment=HorizontalAlignment.Left;
            iconSlot.VerticalAlignment=VerticalAlignment.Center;
            iconSlot.Margin=new Thickness(7,0,0,0);
            rowGrid.Children.Add(iconSlot);
            var lbl=Text(dest,14,fg,active);
            lbl.TextWrapping=TextWrapping.NoWrap;
            lbl.HorizontalAlignment=HorizontalAlignment.Left;
            lbl.VerticalAlignment=VerticalAlignment.Center;
            lbl.Margin=new Thickness(38,0,16,0);
            railLabels.Add(lbl);
            rowGrid.Children.Add(lbl);
            var b=new Button{
                Style=(Style)Application.Current.Resources["NavButton"],
                Content=rowGrid,Background=B(active?tone:"Transparent"),Foreground=B(fg),
                HorizontalAlignment=HorizontalAlignment.Left,
                HorizontalContentAlignment=HorizontalAlignment.Left,
                Padding=new Thickness(0),Width=railCollapsed?32:192,Height=30,
                Margin=new Thickness(16,1,0,1),
                Tag=new CornerRadius(16),ToolTip=dest
            };
            b.SizeChanged+=(sender,e)=>{
                if(e.HeightChanged)b.Tag=new CornerRadius(Math.Min(32,e.NewSize.Height)/2);
            };
            AutomationProperties.SetName(b,dest);
            b.Click+=delegate{Draw(dest);};
            b.IsEnabled=(!changing||dest=="Activity") && (!busy||i<7);
            if(active)selectedPage=b;
            railNavButtons.Add(b);
            nav.Children.Add(b);
        }
        railScroller=new ScrollViewer{
            Template=(ControlTemplate)Application.Current.Resources["PageScroll"],Content=nav,
            VerticalScrollBarVisibility=railCollapsed?ScrollBarVisibility.Hidden:ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled
        };
        int headings=railHeaders.Count*headingHeight+(railHeaders.Count-1)*sectionGap;
        railScroller.SizeChanged+=(sender,e)=>{
            if(!e.HeightChanged || sender!=railScroller)return;
            double height=Math.Floor((e.NewSize.Height-headings)/order.Length)-2;
            foreach(var button in railNavButtons)button.Height=Math.Max(28,Math.Min(40,height));
        };
        leftInner.Children.Add(railScroller);
        if(selectedPage!=null)selectedPage.Loaded+=delegate{selectedPage.BringIntoView();};
        double targetRailW=railCollapsed?64:224;
        var rail=new Border{
            Width=targetRailW,Background=B(surfaceLow),Child=leftInner,ClipToBounds=true
        };
        railBorder=rail;
        lastRailWidth=targetRailW;
        root.Children.Add(rail);
        ApplyRailState(false);
        // Main workspace column with header action bar.
        var main=new DockPanel{Margin=new Thickness(20,16,20,14)};
        mainColumn=main;
        var top=new DockPanel{MinHeight=40};
        var headerActions=Stack(true);
        if(busy)headerActions.Children.Add(StopButton());
        bool showReview=page!="Overview" && page!="Review" && page!="Restore" && page!="Get apps" &&
            page!="Alternatives" && page!="Uninstall" && page!="Components" && page!="Setup media";
        if(!busy && showReview && (needsScan||!scanned)){
            headerActions.Children.Add(Btn("Scan again",()=>Run("scan"),"\uE72C",true));
        }else if(!busy){
            if(showReview)headerActions.Children.Add(Gap(Btn("Review changes",()=>Draw("Review"),"\uE72A",true),0,0,0,8));
            headerActions.Children.Add(Tool("Scan again","\uE72C",()=>Run("scan"),true));
        }
        headerActions.Children.Add(Gap(CoffeeButton(),0,0,12));
        Right(top,headerActions);
        var titleBlock=Stack();
        titleBlock.Children.Add(Text(page=="Review"?"Review changes":page,25,ink,true));
        string subStatus=page=="Review"?"Confirm your selected changes before applying":
            page=="Activity"?(busy?(stopSignal.WaitOne(0)?"Stopping safely":"In progress"):cancelled?"Cancelled":complete?"Run complete":blocked||error!=""?"Needs attention":"Log history"):
            "";
        if(subStatus!="") titleBlock.Children.Add(Text(subStatus,12,sub));
        top.Children.Add(titleBlock);
        DockTop(main,Gap(top,0,12));
        updateBar=new Border{Visibility=Visibility.Collapsed};
        DockTop(main,updateBar);
        var content=Stack();content.VerticalAlignment=VerticalAlignment.Top;
        content.Margin=new Thickness(0,0,0,8);
        switch(page){
            case "Overview":Overview(content);break;
            case "Tune":Preferences(content);break;
            case "Get apps":GetApps(content);break;
            case "Components":Components(content);break;
            case "Alternatives":Alternatives(content);break;
            case "Uninstall":UninstallPage(content);break;
            case "Profiles":Profiles(content);break;
            case "Setup media":SetupPage(content);break;
            case "Appearance":
                Label(content,"Look");
                var lookGroup=Stack();
                string[] paletteIds={"sakura","mint","mono"};
                string[] paletteLabels={"Sakura","Mint","Mono"};
                string[] paletteTintBg=dark?new[]{"#4A2032","#143B2E","#2C2C33"}:new[]{"#FCE4EE","#D7F3E4","#E5E5EA"};
                string[] paletteTintFg=dark?new[]{"#FFD8E6","#C2F2DC","#E4E4E7"}:new[]{"#5B1735","#0B3B2C","#27272A"};
                string[] paletteActiveBg=dark?new[]{"#FFB0CC","#82E2BF","#E4E4E7"}:new[]{"#9E335C","#006B50","#27272A"};
                string[] paletteActiveFg=dark?new[]{"#630830","#003828","#18181B"}:new[]{"#FFFFFF","#FFFFFF","#FFFFFF"};
                int pIdx=Math.Max(0,Array.IndexOf(paletteIds,paletteName));
                lookGroup.Children.Add(Row("Color palette","Choose the accent color for Ripple Windows.",Segmented(paletteLabels,pIdx,i=>SetPalette(paletteIds[i]),paletteTintBg,paletteTintFg,paletteActiveBg,paletteActiveFg),"\uE790",0));
                string[] modeIds={"light","dark","system"};
                string[] modeLabels={"Light","Dark","System"};
                int mIdx=Math.Max(0,Array.IndexOf(modeIds,themeMode));
                lookGroup.Children.Add(Row("Theme mode","Keep light, dark, or match Windows.",Segmented(modeLabels,mIdx,i=>SetThemeMode(modeIds[i])),"\uE706",1));
                ApplyGroup(lookGroup);
                content.Children.Add(lookGroup);
                Label(content,"Windows effects");
                Note(content,"Keep leaves current settings alone. Choose Disable to turn off a Windows effect.");
                var appearanceGroup=Stack();
                for(int i=0;i<features.Length;i++){
                    int j=i;
                    appearanceGroup.Children.Add(Row(features[i],explanations[i],Switch("Disable "+features[i],hide[i],v=>{hide[j]=v;return true;},"Disable","Keep")));
                }
                ApplyGroup(appearanceGroup);
                content.Children.Add(appearanceGroup);
                break;
            case "Apps":Apps(content);break;
            case "Cleanup":
                Note(content,"Choose which temporary files to clear. Locked files and linked folders are skipped.");
                if(scanned)content.Children.Add(Gap(Box(tone,ShapeL,Text(SizeText()+" estimated across "+Summary(files,"file","files"),13,onTone,true,true),16,10),0,10));
                var cacheGroup=Stack();
                Toggle(cacheGroup,"User caches and temporary files","Old .tmp, .temp and .cache files, thumbnails, Direct3D and closed Chrome or Edge caches. Browser history and passwords stay.",user,v=>user=v);
                Toggle(cacheGroup,"Windows temporary files","Stale temporary files and unpinned Windows download cache. Requires administrator approval.",system,v=>system=v);
                Toggle(cacheGroup,"Prefetch traces","Windows uses these to open apps faster. Clearing them can slow the next few launches, especially on a hard drive.",prefetch,v=>prefetch=v);
                ApplyGroup(cacheGroup);
                content.Children.Add(cacheGroup);
                Label(content,"File safety");
                Note(content,"Only temporary files at least seven days old are eligible in Temp. Close apps and save your work first. Downloads, Documents and the Recycle Bin are skipped.");
                break;
            case "Windows":
                var winGroup=Stack();
                RepairChoice(winGroup);
                Toggle(winGroup,"Reduce background activity","Limit selected background apps, game recording, personalized suggestions and automatic app installs.",tune,v=>tune=v);
                winGroup.Children.Add(Row("Need to undo a change?","Restore preferences or open Windows recovery tools.",Btn("Restore",()=>Draw("Restore"),"",false,true),"\uE7A7",1));
                ApplyGroup(winGroup);
                content.Children.Add(winGroup);
                break;
            case "Restore":RestorePage(content);break;
            case "Review":Review(content);break;
            case "Activity":Activity(content);break;
        }
        pageScroller=new ScrollViewer{
            Template=(ControlTemplate)Application.Current.Resources["PageScroll"],Margin=new Thickness(0,0,-16,0),
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            Content=content
        };
        main.Children.Add(pageScroller);root.Children.Add(main);ShowBody(root);
        if(restoreScroll>0){
            double targetOffset=restoreScroll;
            pageScroller.ScrollToVerticalOffset(targetOffset);
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(delegate {
                if(pageScroller!=null) pageScroller.ScrollToVerticalOffset(targetOffset);
            }));
        }
        if(reason==DrawReason.Navigate && prevPage!=name && (name=="Review" || name=="Restore" || prevPage=="Welcome")){
            EnterWorkspace(content);
        }
        lastPage=name;
        if(consoleBox!=null)consoleBox.ScrollToEnd();
    }
    void Overview(StackPanel p){
        // Asymmetric 2-column M3 Expressive bento hero.
        var heroGrid=new Grid();
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.65,GridUnitType.Star)});
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(12)});
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition{MinWidth=224,Width=new GridLength(1,GridUnitType.Star)});
        // Left: Readiness + stats + primary action.
        var heroInner=new DockPanel();
        var art=Mark(true);art.Width=84;art.Height=84;art.VerticalAlignment=VerticalAlignment.Top;
        Right(heroInner,Gap(art,4,0,12,2));
        // The sidebar can expand without rebuilding Overview.
        heroInner.SizeChanged+=delegate{
            art.Visibility=heroInner.ActualWidth>=400?Visibility.Visible:Visibility.Collapsed;
        };
        var heroText=Stack();
        string title=waitingForEngine?"Setup needed":busy?"Scanning your PC":error!=""?"Scan interrupted":needsScan?stage:"Ready to review";
        heroText.Children.Add(Text(title,24,onTone,true));
        string info=waitingForEngine?"Finish setup before the first scan.":busy?stage:error!=""?"Open Activity to check what went wrong.":needsScan?"Check Activity for results.":
            "Review your cleanup plan before applying.";
        stageLabel=Gap(Text(info,13,onTone),4,14);
        stageLabel.Opacity=0.80;
        heroText.Children.Add(stageLabel);
        if(waitingForEngine){
            var retry=Btn("Check again",()=>Run("scan"),"\uE72C",true);
            retry.HorizontalAlignment=HorizontalAlignment.Left;
            heroText.Children.Add(retry);
        }else if(busy){
            heroText.Children.Add(Gap(ProgressIndicator(),0,10,0,12));
        } else {
            var stats=new WrapPanel();
            stats.Children.Add(Gap(StatChip(SizeText(),"user cache"),0,6,0,8));
            stats.Children.Add(Gap(StatChip(apps.Count.ToString(),"optional apps"),0,6,0,8));
            int plannedCount=hide.Count(x=>x)+picks.Count+apps.Count(x=>x.chosen);
            stats.Children.Add(Gap(StatChip(plannedCount.ToString(),"selected"),0,6));
            heroText.Children.Add(Gap(stats,0,8));
            var action=Btn(scanned?"Review changes":"Scan again",()=>{if(scanned) Draw("Review");else Run("scan");},scanned?"\uE72A":"\uE72C",true);
            action.HorizontalAlignment=HorizontalAlignment.Left;
            heroText.Children.Add(action);
        }
        heroInner.Children.Add(heroText);
        var heroCard=Box(tone,ShapeXXL,heroInner,20,20);
        heroCard.VerticalAlignment=VerticalAlignment.Stretch;
        Grid.SetColumn(heroCard,0);
        heroGrid.Children.Add(heroCard);
        // Right: Quick actions & system access card.
        var sideStack=Stack();
        sideStack.VerticalAlignment=VerticalAlignment.Stretch;
        sideStack.Children.Add(Text("System access",13,primary,true));
        if(AdminReady){
            sideStack.Children.Add(Gap(Text("Admin maintenance enabled",14,ink,true),6,2));
            sideStack.Children.Add(Text("Restore points and system cleanup are ready.",12,sub));
        } else {
            sideStack.Children.Add(Gap(Text("Account access only",14,ink,true),6,2));
            sideStack.Children.Add(Gap(Text("Windows maintenance is off.",12,sub),0,10));
            var adminBtn=Btn("Allow admin access",RequestAdmin,"\uE7EF",false,true);
            adminBtn.HorizontalAlignment=HorizontalAlignment.Left;
            adminBtn.IsEnabled=!busy;
            sideStack.Children.Add(adminBtn);
        }
        sideStack.Children.Add(Gap(new Border{Height=1,Background=B(outlineVariant)},12,12));
        var repairRow=new DockPanel();
        var repairBtn=Btn("Repair Windows",OpenRepair,"\uE90F",false,true);
        repairBtn.IsEnabled=!busy && !updating;
        repairBtn.HorizontalAlignment=HorizontalAlignment.Left;
        var rText=Stack();
        rText.Children.Add(Text(afterRepair?"Windows restarted":"Windows acting up?",13,ink,true));
        rText.Children.Add(Text(afterRepair?"Review your cleanup choices.":"Run DISM and SFC first.",12,sub));
        sideStack.Children.Add(Gap(rText,0,8));
        sideStack.Children.Add(repairBtn);
        var sideCard=Box(surface,ShapeXXL,sideStack,20,18);
        Grid.SetColumn(sideCard,2);
        heroGrid.Children.Add(sideCard);
        p.Children.Add(heroGrid);
        // Symmetric 2x3 interactive plan grid.
        Label(p,"Your plan");
        int count=hide.Count(x=>x);
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(10)});
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(10)});
        grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(10)});
        grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        var tiles=new FrameworkElement[]{
            PlanTile(1,"Appearance",count==0?"Look & Windows effects":Summary(count,"effect","effects")+" set to turn off",0),
            PlanTile(2,"Optional apps",scanned?apps.Count(x=>x.chosen)+" selected"+(apps.Any(x=>x.Used)?" | Review used":""):"Review installed apps",1),
            PlanTile(3,"Cache cleanup",Summary((user?1:0)+(system?1:0)+(prefetch?1:0),"category","categories")+" selected",0),
            PlanTile(7,"Tune",picks.Count==0?"Privacy, gaming, power and taskbar":Summary(picks.Count,"change","changes")+" selected",1),
            PlanTile(4,"Windows",tune?"Background activity reduced":"No Windows tasks selected",0),
            PlanTile(6,"Restore","Undo settings or open recovery",1)
        };
        int[] cols={0,2,0,2,0,2}, rows={0,0,2,2,4,4};
        for(int i=0;i<tiles.Length;i++){
            Grid.SetColumn(tiles[i],cols[i]);
            Grid.SetRow(tiles[i],rows[i]);
            grid.Children.Add(tiles[i]);
        }
        p.Children.Add(grid);
        if(issues>0) p.Children.Add(Gap(Text("Check Activity for "+Summary(issues,"warning","warnings")+".",13,warn,true),8));
    }
    Button PlanTile(int n,string title,string desc,int color){
        var body=new DockPanel();
        Right(body,Gap(Glyph("\uE76C",13,sub),0,0,10));
        body.Children.Add(Gap(BadgeIcon(navIcons[n],color,40),0,0,0,12));
        var txt=Stack();
        txt.Children.Add(Text(title,14,ink,true));
        txt.Children.Add(Gap(Text(desc,12,sub),2));
        body.Children.Add(txt);
        var card=Box(surface,ShapeXL,body,16,14);
        var b=new Button{
            Style=(Style)Application.Current.Resources["CardButton"],
            Content=card,Padding=new Thickness(0),Foreground=B(primary),
            HorizontalContentAlignment=HorizontalAlignment.Stretch,
            Tag=new CornerRadius(ShapeXL)
        };
        AutomationProperties.SetName(b,title+"   "+desc);
        b.Click+=delegate{Draw(navNames[n]);};
        return b;
    }
    void Apps(StackPanel p){
        if(!scanned){Note(p,busy?"Checking installed apps.":"Scan again to see installed apps.");return;}
        Note(p,"Choose apps to uninstall. Apps with signs of past use start off. Removing an app can erase local files and settings.");
        if(!apps.Any())Note(p,"No matching apps found. Check Activity for scan details.");
        Browser(p,"Search installed apps",new[]{"All","Selected","Used","Available"},"All",x=>{},(list,group,q)=>{
            var items=Stack();
            foreach(var item in apps){
                if(!Matches(item.name,q) || (group=="Selected"&&!item.chosen) || (group=="Used"&&!item.Used) || (group=="Available"&&item.state!="Remove"&&item.state!="Optional"))continue;
                AppItem app=item;
                string info=app.state=="Running"?"Open now. Close it before applying changes.":app.Used?"Local data found. You may have used this app.":app.state=="Optional"?"Optional. Keep this if you use it.":app.state=="Remove"?"No signs of use found.":"Protected or unavailable.";
                FrameworkElement control;
                if(app.state=="Keep")control=Text("Kept",13,sub,true);
                else control=Switch("Remove "+app.name,app.chosen,chosen=>{
                    if(chosen && app.Used) {
                        Confirm("Remove "+app.name+"?","You may have used this app before. Removing it can free space and reduce background activity. Windows may erase its settings, offline files and unsynced data.","Select for removal",()=>{app.chosen=true;Draw("Apps",DrawReason.LocalControl);});
                        return false;
                    }
                    app.chosen=chosen;return true;
                },"Remove","Keep");
                items.Children.Add(Row(app.name,info,control));
            }
            if(items.Children.Count==0) Note(list,"No apps match.");
            else { ApplyGroup(items); list.Children.Add(items); }
        });
        p.Children.Add(Gap(Btn("Get more apps",()=>Draw("Get apps"),"\uE896",false,true),8));
    }
    void Review(StackPanel p){
        if(apps.Any(x=>x.Used&&!x.chosen)) {
            var kept=String.Join(", ",apps.Where(x=>x.Used&&!x.chosen).Select(x=>x.name));
            p.Children.Add(Gap(Row("Keep apps you may have used?",kept+". Review them to choose which to remove.",Btn("Review apps",()=>Draw("Apps"),"",false,true),"\uE71D",2),0,10));
        }
        if(!Any()) {Note(p,"Nothing selected. Choose an option in the sidebar.");return;}
        var plan=Stack();
        if(hide.Any(x=>x))plan.Children.Add(Row("Turn off",String.Join(", ",features.Where((s,i)=>hide[i])),null,navIcons[1],0));
        if(picks.Count>0)plan.Children.Add(Row("Tune",String.Join(", ",choices.Where(c=>picks.Contains(c[0])).Select(c=>c[2]))+". Some changes need a sign-out.",null,navIcons[7],3));
        if(tune)plan.Children.Add(Row("Reduce background activity","Limit game recording, selected background apps, suggested installs and personalization.",null,navIcons[4],1));
        if(apps.Any(x=>x.chosen)){
            plan.Children.Add(Row("Uninstall for this account",String.Join(", ",apps.Where(x=>x.chosen).Select(x=>x.name)),null,navIcons[2],2));
        }
        var caches=new List<string>();
        if(user)caches.Add("Old temporary files and user caches ("+SizeText()+" estimated)");
        if(system)caches.Add("Windows temporary files and download cache");
        if(prefetch)caches.Add("Prefetch traces. Apps may open more slowly at first.");
        if(caches.Count>0)plan.Children.Add(Row("Clear caches",String.Join("\n",caches),null,navIcons[3],1));
        ApplyGroup(plan);
        p.Children.Add(plan);
        if(apps.Any(x=>x.chosen)){
            p.Children.Add(Gap(Box(warnContainer,ShapeM,Text("App settings and locally stored data may be permanently lost.",13,warn,true),14,8),2,6));
        }
        Label(p,"Before you apply");
        var before=Stack();
        if(!AdminReady && (protect||system||prefetch))
            before.Children.Add(Row("Account access only","Enable Windows maintenance for restore points and system cleanup. Your choices will stay here.",Btn("Allow admin access",RequestAdmin,"\uE7EF",false,true),"\uE7EF",2));
        Toggle(before,"Create a Windows restore point","If approval is declined or Windows cannot create one, Ripple logs a warning and continues with your other changes.",protect,v=>protect=v);
        ApplyGroup(before);
        p.Children.Add(before);
        if(system||prefetch)p.Children.Add(Gap(Text(AdminReady?"Windows maintenance runs separately. Account changes stay under your Windows user.":"Without admin approval, account changes, app removals and user caches still run.",13,sub),6,4,4));
        var bar=Stack(true);bar.HorizontalAlignment=HorizontalAlignment.Right;
        bar.Children.Add(Btn("Back",()=>Draw("Overview")));
        bar.Children.Add(Gap(Btn("Apply changes",()=>{
            if(!AdminReady && (protect || system || prefetch)){
                if(picks.Count==0 && !user && !tune && !hide.Any(x=>x) && !apps.Any(x=>x.chosen)){RequestAdmin();return;}
                Confirm("Apply account changes only?","Windows cleanup and restore points will be skipped. Selected app removals, account settings and user cache cleanup will still run. Removed app data cannot be recovered by Ripple.","Apply to my account",()=>Run("apply"));
            } else if(protect)Run("apply");
            else Confirm("Continue without a new restore point?","Ripple Windows will still save your preference settings. Removed app data and cleared caches cannot be recovered.","Continue",()=>Run("apply"));
        },"\uE73E",true),0,0,8));
        p.Children.Add(Gap(bar,14));
    }
    void RestorePage(StackPanel p){
        Note(p,"Start with preferences if a Windows setting changed. For wider issues, use a restore point from before the change.");
        var mainGroup=Stack();
        if(!AdminReady) mainGroup.Children.Add(Row("Account access only","Allow admin access to create Windows restore points.",Btn("Allow admin access",RequestAdmin,"\uE7EF",false,true),"\uE7EF",2));
        var undo=Btn("Undo settings",()=>Confirm("Undo Ripple Windows settings?","Restore saved preferences for this account across Ripple runs. Settings changed since then are left alone. This does not reinstall apps or recover files.","Restore",()=>Run("restore")),"",true);
        undo.IsEnabled=!busy;
        mainGroup.Children.Add(Row("Ripple Windows preferences","Restore saved appearance and background settings.",undo,"\uE7A7",0));
        ApplyGroup(mainGroup);
        p.Children.Add(mainGroup);
        Label(p,"Windows recovery");
        var recovery=Stack();
        var create=Btn("Create point",()=>{if(!AdminReady)RequestAdmin();if(AdminReady)Run("checkpoint");},"",false,true);
        create.IsEnabled=!busy;
        recovery.Children.Add(Row("Save the current system state","Windows may limit new restore points to one per day. Requires administrator approval.",create));
        recovery.Children.Add(Row("System Protection","Check whether Windows can save restore points for your system drive.",Btn("Check settings",()=>Open(Path.Combine(Environment.SystemDirectory,"SystemPropertiesProtection.exe")),"",false,true)));
        recovery.Children.Add(Row("Windows System Restore","Choose a point in the Windows wizard. Restoring can affect drivers, settings and installed programs.",Btn("Open wizard",()=>Open(Path.Combine(Environment.SystemDirectory,"rstrui.exe")),"",false,true)));
        ApplyGroup(recovery);
        p.Children.Add(recovery);
        Label(p,"Removed apps");
        Note(p,"Look for removed apps in Microsoft Store. Availability varies and local app data cannot be guaranteed.");
        var history=Stack();
        p.Children.Add(history);
        history.Children.Add(Text("Reading recent logs…",13,sub));
        System.Threading.ThreadPool.QueueUserWorkItem(delegate{
            SortedSet<string> names;
            try {names=RemovedApps();}catch(Exception){names=new SortedSet<string>();}
            Dispatcher.BeginInvoke(new Action(()=>{
                if(page!="Restore"||!history.IsLoaded)return;
                history.Children.Clear();
                foreach(string name in names){
                    string query=Uri.EscapeDataString(name);
                    history.Children.Add(Row(name,"Previously removed by Ripple Windows",Btn("Find in Store",()=>Open("ms-windows-store://search/?query="+query),"",false,true)));
                }
                if(names.Count>0)ApplyGroup(history);
                else history.Children.Add(Btn("Open Microsoft Store",()=>Open("ms-windows-store://home"),"\uE719",false,true));
            }));
        });
    }
    static ImageBrush coffeeBadge;
    Button CoffeeButton(){
        if(coffeeBadge==null){
            var badge=new System.Windows.Media.Imaging.BitmapImage();
            using(var stream=typeof(RippleWindows).Assembly.GetManifestResourceStream("coffee-button")){
                badge.BeginInit();
                badge.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                badge.StreamSource=stream;
                badge.EndInit();
            }
            coffeeBadge=new ImageBrush(badge){Stretch=Stretch.Uniform};
            coffeeBadge.Freeze();
        }
        var button=new Button{
            Width=128,Height=36,Background=coffeeBadge,Foreground=Brushes.Black,
            Style=(Style)Application.Current.Resources["SegmentButton"],Tag=new CornerRadius(6),
            ToolTip="Support Arpan on Buy Me a Coffee"
        };
        RenderOptions.SetBitmapScalingMode(button,BitmapScalingMode.HighQuality);
        AutomationProperties.SetName(button,"Buy me a coffee");
        button.Click+=delegate{Open("https://buymeacoffee.com/arpanpramaz");};
        return button;
    }
    Button LinkBtn(string label,Action click,double size,string color){
        var b=new Button{
            Style=(Style)Application.Current.Resources["LinkButton"],
            Content=Text(label,size,color,true),
            Foreground=B(color),
            Height=22,
            Padding=new Thickness(0)
        };
        AutomationProperties.SetName(b,label);
        b.Click+=delegate {click();};
        return b;
    }
    FrameworkElement AccountCard(bool allowCompact=true){
        if(allowCompact && railCollapsed){
            string tip=account.IsSignedIn?(account.DisplayName+" ("+account.email+")"):"Offline mode. Click to sign in.";
            var b=Tool(tip,"\uE77B",()=>{ if(account.IsSignedIn) SignOut(); else OpenSignIn(); },account.IsSignedIn);
            b.Width=28;b.Height=28;
            b.HorizontalAlignment=HorizontalAlignment.Center;
            b.IsEnabled=!changing;
            return b;
        }
        var inner=Stack();
        if(account.IsSignedIn){
            var nameText=Text(account.DisplayName,13,onTone,true);
            nameText.TextWrapping=TextWrapping.NoWrap;nameText.TextTrimming=TextTrimming.CharacterEllipsis;
            var emailText=Text(account.email,11,sub);
            emailText.TextWrapping=TextWrapping.NoWrap;emailText.TextTrimming=TextTrimming.CharacterEllipsis;
            inner.Children.Add(nameText);
            inner.Children.Add(Gap(emailText,1,6));
            var outBtn=LinkBtn("Sign out",()=>SignOut(),12,primary);
            outBtn.HorizontalAlignment=HorizontalAlignment.Left;
            outBtn.IsEnabled=!changing;
            inner.Children.Add(outBtn);
            return Box(tone,ShapeL,inner,12,10);
        }
        var row=new DockPanel();
        var inBtn=Btn("Sign in",()=>OpenSignIn(),"\uE77B",false,true);
        inBtn.Style=(Style)Application.Current.Resources["SegmentButton"];
        inBtn.Tag=new CornerRadius(ShapeS);
        inBtn.Height=30;inBtn.Padding=Pad(11,0);
        inBtn.IsEnabled=!changing;
        Right(row,inBtn);
        row.Children.Add(Text("Offline",12,sub,true));
        return Box(surfaceHigh,ShapeL,row,12,8);
    }
    bool welcomeSettings;
    void DrawWelcome(){
        var root=new Grid{Background=B(bg)};
        // Split 2-column Material 3 Expressive welcome card.
        var split=new Grid();
        split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.05,GridUnitType.Star)});
        split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        var brandSide=Stack();
        brandSide.VerticalAlignment=VerticalAlignment.Center;
        var art=Mark(true);art.Width=92;art.Height=92;art.HorizontalAlignment=HorizontalAlignment.Left;
        brandSide.Children.Add(Gap(art,0,16));
        brandSide.Children.Add(Text("Ripple Windows",28,onTone,true));
        var tagline=Text("Clean, tune and repair Windows.",14,onTone);tagline.Opacity=0.82;
        brandSide.Children.Add(Gap(tagline,6,0));
        var leftPanel=Box(tone,ShapeXL,brandSide,34,36);
        Grid.SetColumn(leftPanel,0);
        split.Children.Add(leftPanel);
        var authSide=Stack();
        authSide.VerticalAlignment=VerticalAlignment.Center;
        authSide.HorizontalAlignment=HorizontalAlignment.Stretch;
        if(authBusy){
            authSide.Children.Add(Text("Signing in",18,ink,true));
            authSide.Children.Add(Gap(ProgressIndicator(),12,12));
            stageLabel=Text(authStatus,13,sub);
            authSide.Children.Add(Gap(stageLabel,0,18));
            var cancel=Btn("Cancel",()=>CancelSignIn(),"",false,true);
            cancel.HorizontalAlignment=HorizontalAlignment.Left;cancel.MinWidth=130;
            authSide.Children.Add(cancel);
        } else {
            var heading=new DockPanel();
            var options=Btn(welcomeSettings?"Back":"Settings",()=>{
                welcomeSettings=!welcomeSettings;
                Draw("Welcome",DrawReason.LocalControl);
            },welcomeSettings?"\uE72B":"\uE713");
            options.Padding=Pad(8,0);
            Right(heading,options);
            heading.Children.Add(Text(welcomeSettings?"Settings":"Get started",20,ink,true));
            authSide.Children.Add(heading);
            if(welcomeSettings){
                var modes=new[]{"light","dark","system"};
                authSide.Children.Add(Gap(Text("Theme",13,sub,true),8,7));
                authSide.Children.Add(Segmented(new[]{"Light","Dark","System"},Array.IndexOf(modes,themeMode),i=>SetThemeMode(modes[i])));
                var palettes=new[]{"sakura","mint","mono"};
                authSide.Children.Add(Gap(Segmented(new[]{"Sakura","Mint","Mono"},Array.IndexOf(palettes,paletteName),i=>SetPalette(palettes[i])),7,6));
            }
            authSide.Children.Add(Gap(Text("Back up first. Removing apps or clearing files can permanently erase data.",13,sub),6,8));
            var google=Btn("Sign in with Google",()=>StartSignIn(),"\uE77B",true);
            google.Height=44;google.HorizontalContentAlignment=HorizontalAlignment.Center;
            var offline=LinkBtn("Continue offline",ContinueOffline,12,sub);
            offline.Height=30;offline.HorizontalContentAlignment=HorizontalAlignment.Center;
            ConsentRow(authSide,google,offline);
            authSide.Children.Add(google);
            if(welcomeSettings)authSide.Children.Add(Gap(offline,8,0));
            if(authError!=""){
                authSide.Children.Add(Gap(Text(authError,12,warn,true),14,0));
            }
            var logNote=Text(welcomeSettings?"Offline mode skips Google sign-in.":"Logs stay on this PC.",12,sub);
            authSide.Children.Add(Gap(logNote,22,0));
        }
        var rightPanel=Box(surface,ShapeXL,authSide,34,36);
        Grid.SetColumn(rightPanel,1);
        split.Children.Add(rightPanel);
        var shell=new Border{
            Background=B(surface),CornerRadius=new CornerRadius(ShapeXXL),
            Padding=new Thickness(8),Child=split,MaxWidth=780,MinHeight=340,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            Margin=new Thickness(24)
        };
        root.Children.Add(new ScrollViewer{Content=shell,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        ShowBody(root);
        EnterDialog(shell);
    }
    static SortedSet<string> RemovedApps(){
        var names=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var folders=new List<string>{
            LogFolderCandidates()[0],
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Ripple Windows","Logs"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Ripple Windows")
        };
        foreach(string dirPath in folders){
            var folder=new DirectoryInfo(dirPath);
            try {
                if(!folder.Exists || (folder.Attributes&FileAttributes.ReparsePoint)!=0)continue;
                var files=folder.GetFiles("ripple-windows-*.log").Concat(folder.GetFiles("run-*.log"))
                    .OrderByDescending(x=>x.LastWriteTimeUtc).Take(50);
                foreach(var f in files){
                    if((f.Attributes&FileAttributes.ReparsePoint)!=0 || f.Length>2*1024*1024)continue;
                    foreach(string line in File.ReadLines(f.FullName)){
                        string msg=line;
                        int marker=line.IndexOf("] [INFO] ",StringComparison.Ordinal);
                        if(marker>=0) msg=line.Substring(marker+9);
                        if(msg.StartsWith("Removed ",StringComparison.Ordinal) && msg.Length>8 && msg.Length<100)
                            names.Add(msg.Substring(8));
                        if(names.Count>=30)return names;
                    }
                }
            } catch(IOException){} catch(UnauthorizedAccessException){}
        }
        return names;
    }
    string CurrentLogFolder(){
        if(!String.IsNullOrEmpty(logPath)){
            string d=Path.GetDirectoryName(logPath);
            if(!String.IsNullOrEmpty(d) && Directory.Exists(d)) return d;
        }
        foreach(string dir in LogFolderCandidates()){
            if(Directory.Exists(dir)) return dir;
        }
        string legacy=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Ripple Windows");
        return Directory.Exists(legacy)?legacy:"";
    }
    void Activity(StackPanel p){
        if(busy){
            stageLabel=Text(stage,18,ink,true,true);p.Children.Add(Gap(stageLabel,2,10,2));
            p.Children.Add(Gap(ProgressIndicator(),0,14));
            if(repairing)p.Children.Add(StopButton());
            Note(p,stopSignal.WaitOne(0)?"Stopping after the current step. Leave the app open.":repairing?"Cancel finishes the current Windows tool and prevents an automatic restart.":changing?"Cancel stops at a safe point. Completed installs, removals and file cleanup can’t be undone automatically.":"You can cancel this scan at any time.");
        } else if(cancelled){
            p.Children.Add(Gap(Box(tone,ShapeXL,Text("Cancelled. Check the log for completed steps and any restored settings.",15,onTone,true),16,14),0,12));
        } else if(blocked || error!=""){
            string badgeBg=dark?"#5A2D26":"#FFC7BF";
            string heading=blocked?"Restore point unavailable":"Failed";
            string detail=error!=""?error:"Ripple Windows could not finish. Check the activity log below for details.";
            var row=new DockPanel();
            var badge=Box(badgeBg,ShapeM,Glyph("\uEA39",19,warn));badge.Width=badge.Height=40;
            row.Children.Add(Gap(badge,0,0,0,14));
            var text=Stack();
            text.Children.Add(Text(heading,16,ink,true));
            text.Children.Add(Gap(Text(detail,13,sub),2));
            row.Children.Add(text);
            stageLabel=null;
            p.Children.Add(Gap(Box(warnContainer,ShapeXL,row,16,14),0,12));
            if(blocked) p.Children.Add(Gap(Row("No settings or apps changed","Windows may already have a recent point. Check protection or return to Review.",Btn("Restore options",()=>Draw("Restore"),"",false,true)),0,8));
        } else if(issues>0){
            string badgeBg=dark?"#5B4824":"#FFE0A8";
            var row=new DockPanel();
            var badge=Box(badgeBg,ShapeM,Glyph("\uE7BA",19,caution));badge.Width=badge.Height=40;
            row.Children.Add(Gap(badge,0,0,0,14));
            var text=Stack();
            text.Children.Add(Text("Completed with "+Summary(issues,"warning","warnings"),16,ink,true));
            text.Children.Add(Gap(Text("Review the activity log below for details.",13,sub),2));
            row.Children.Add(text);
            stageLabel=null;
            p.Children.Add(Gap(Box(cautionContainer,ShapeXL,row,16,14),0,12));
        } else if(complete || scanned || checkpoint){
            string detail=auxiliary?stage:complete?(restore?stage+".":"Selected changes finished. Restart when convenient."):(stage!=""?stage+".":"Ready.");
            var row=new DockPanel();
            var badge=Box(surfaceLowest,ShapeM,Glyph("\uE73E",19,primary));badge.Width=badge.Height=40;
            row.Children.Add(Gap(badge,0,0,0,14));
            var text=Stack();
            text.Children.Add(Text("Completed",16,ink,true));
            text.Children.Add(Gap(Text(detail,13,sub),2));
            row.Children.Add(text);
            stageLabel=null;
            p.Children.Add(Gap(Box(tone,ShapeXL,row,16,14),0,12));
        } else {
            stageLabel=Text(stage!=""?stage:"No runs yet",18,ink,true);p.Children.Add(Gap(stageLabel,2,10,2));
        }
        // Floating pill toolbar for log actions.
        var toolbar=new DockPanel();
        var acts=Stack(true);
        acts.Children.Add(Tool("Copy output","\uE8C8",()=>{try{Clipboard.SetText(transcript.ToString());}catch(Exception ex){MessageBox.Show(ex.Message);}},true));
        if(logPath!="") acts.Children.Add(Gap(Btn("Open log",()=>Open(logPath),"",false,true),0,0,6));
        string dir=CurrentLogFolder();
        if(!String.IsNullOrEmpty(dir)) acts.Children.Add(Gap(Btn("Open log folder",()=>Open(dir),"\uE838",false,true),0,0,6));
        if(!repairing && !AdminReady && transcript.ToString().IndexOf("administrator",StringComparison.OrdinalIgnoreCase)>=0)
            acts.Children.Add(Gap(Btn("Allow admin access",RequestAdmin,"\uE7EF",false,true),0,0,6));
        Right(toolbar,acts);
        toolbar.Children.Add(Text("Activity log",14,ink,true));
        p.Children.Add(Gap(toolbar,2,8,2));
        consoleBox=new TextBox{IsReadOnly=true,Height=290,FontFamily=new FontFamily("Consolas"),FontSize=13,
            Background=B("#121114"),Foreground=B("#ECE7EA"),BorderThickness=new Thickness(0),TextWrapping=TextWrapping.Wrap,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Text=transcript.ToString()};
        p.Children.Add(Box("#121114",ShapeL,consoleBox,16,14));
        if(!String.IsNullOrEmpty(logPath)) p.Children.Add(Gap(Text("Log file: "+logPath,11,sub),8,0,4));
    }
    void Confirm(string heading,string detail,string yes,Action apply){
        var dialog=new Window{Owner=this,Title="Ripple Windows",Width=440,SizeToContent=SizeToContent.Height,ShowInTaskbar=false,
            FontFamily=FontFamily,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Background=B(surface)};
        dialog.SourceInitialized+=delegate{TintCaption(dialog);};
        var s=Stack();s.Margin=new Thickness(24);
        s.Children.Add(Text(heading,20,ink,true));
        s.Children.Add(Gap(new ScrollViewer{Content=Text(detail,14,sub),MaxHeight=Math.Min(300,SystemParameters.WorkArea.Height*0.45),VerticalScrollBarVisibility=ScrollBarVisibility.Auto},10,22));
        var bar=Stack(true);bar.HorizontalAlignment=HorizontalAlignment.Right;
        var cancel=Btn("Cancel",()=>dialog.DialogResult=false);cancel.IsCancel=true;
        bar.Children.Add(cancel);bar.Children.Add(Gap(Btn(yes,()=>dialog.DialogResult=true,"",true),0,0,8));s.Children.Add(bar);
        dialog.Content=s;EnterDialog(s);if(dialog.ShowDialog()==true)apply();
    }
}
