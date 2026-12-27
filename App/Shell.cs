using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Windowing;
using Windows.Graphics;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Restore;
public partial class App
{
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    static FontIcon SymbolIcon(string glyph,int size=20)=>new(){Glyph=glyph,FontSize=size};
    static TextBlock Label(string value,int size=14,bool bold=false)=>new(){
        Text=value, FontSize=size,TextWrapping=TextWrapping.Wrap,
        FontWeight=bold?Microsoft.UI.Text.FontWeights.SemiBold:Microsoft.UI.Text.FontWeights.Normal
    };
    static StackPanel Group()=>new(){Spacing=4,Margin=new Thickness(0,0,0,14)};
    static TextBlock Heading(string text)=>new(){
        Text=text,FontWeight=Microsoft.UI.Text.FontWeights.SemiBold,Margin=new Thickness(0,4,0,5)
    };
    Grid Card(string glyph,string name,string description,FrameworkElement? action=null)
    {
        Grid g=new(){Padding=new Thickness(20,14,16,14),ColumnSpacing=18,MinHeight=68,
            Background=(Brush)Resources["CardBackgroundFillColorDefaultBrush"],
            BorderBrush=(Brush)Resources["CardStrokeColorDefaultBrush"],BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8)};
        g.ColumnDefinitions.Add(new(){Width=new GridLength(24)});
        g.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        g.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        g.Children.Add(SymbolIcon(glyph));
        var body=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Spacing=2};
        body.Children.Add(Label(name));
        var desc=Label(description,12);desc.Opacity=.72;body.Children.Add(desc);
        Grid.SetColumn(body,1);g.Children.Add(body);
        if(action!=null){
            action.VerticalAlignment=VerticalAlignment.Center;
            AutomationProperties.SetName(action,name);
            Grid.SetColumn(action,2);g.Children.Add(action);
        }
        return g;
    }
    void BuildShell()
    {
        window=new Window{Title="Restore WindowsOld",SystemBackdrop=new MicaBackdrop()};
        var handle=WinRT.Interop.WindowNative.GetWindowHandle(window);
        var scale=GetDpiForWindow(handle)/96d;
        var area=DisplayArea.GetFromWindowId(window.AppWindow.Id,DisplayAreaFallback.Primary).WorkArea;
        int w=Math.Min((int)(1110*scale),area.Width-28),h=Math.Min((int)(830*scale),area.Height-28);
        window.AppWindow.MoveAndResize(new RectInt32(area.X+(area.Width-w)/2,area.Y+(area.Height-h)/2,w,h));
        var nav=new NavigationView{
            IsBackButtonVisible=NavigationViewBackButtonVisible.Collapsed,
            PaneDisplayMode=NavigationViewPaneDisplayMode.Auto,
            ExpandedModeThresholdWidth=920,OpenPaneLength=246,CompactPaneLength=48,
            IsSettingsVisible=true,IsPaneOpen=w/scale>=920,IsTitleBarAutoPaddingEnabled=false
        };
        var shell=new Grid();
        window.Content=shell;
        window.ExtendsContentIntoTitleBar=true;
        var bar=new TitleBar{Title="Restore WindowsOld",IconSource=new FontIconSource{Glyph="\uE777"}};
        window.SetTitleBar(bar);
        shell.RowDefinitions.Add(new(){Height=GridLength.Auto});
        shell.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});
        shell.Children.Add(bar);
        Grid.SetRow(nav,1);shell.Children.Add(nav);
        NavigationViewItem Item(string label,string glyph)=>new(){Content=label,Icon=SymbolIcon(glyph,16)};
        var home=Item("Recovery","\uE777");
        var history=Item("Activity logs","\uE81C");
        var folders=Item("Recovered files","\uE8B7");
        nav.MenuItems.Add(home);nav.MenuItems.Add(folders);nav.MenuItems.Add(history);
        StackPanel Page(string label){
            var body=new StackPanel{Spacing=6,Padding=new Thickness(26,22,26,28),MaxWidth=1040};
            body.Children.Add(new TextBlock{Text=label,FontSize=28,FontWeight=Microsoft.UI.Text.FontWeights.SemiBold,Margin=new Thickness(0,0,0,12)});
            return body;
        }
        var recovery=Page("Recovery");
        var location=Group();
        location.Children.Add(Heading("Previous installation"));
        var select=Card("\uE838","Source folder","Choose a trusted folder containing Users or Program Files.",browse);
        select.RowDefinitions.Add(new(){Height=GridLength.Auto});
        select.RowDefinitions.Add(new(){Height=GridLength.Auto});
        source.Margin=new Thickness(0,12,0,2);
        AutomationProperties.SetName(source,"Previous installation path");
        Grid.SetRow(source,1);Grid.SetColumnSpan(source,3);select.Children.Add(source);
        location.Children.Add(select);
        var disk=new DriveInfo(target);
        location.Children.Add(Card("\uEDA2","Destination  ("+target+")",$"{disk.AvailableFreeSpace/1073741824d:N1} GB free  ·  Existing files and originals are kept."));
        recovery.Children.Add(location);
        var status=Group();
        status.Children.Add(Heading("Transfer status"));
        var surface=new StackPanel{Spacing=10,Padding=new Thickness(20,16,20,16),
            Background=(Brush)Resources["CardBackgroundFillColorDefaultBrush"],CornerRadius=new CornerRadius(8),
            BorderBrush=(Brush)Resources["CardStrokeColorDefaultBrush"],BorderThickness=new Thickness(1)};
        title.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
        title.FontSize=17;
        path.FontSize=12;counts.FontSize=13;
        path.Text="Scan to preview missing files before copying.";
        progress.ShowPaused=false;
        AutomationProperties.SetName(progress,"Recovery progress");
        foreach(var e in new UIElement[]{title,progress,path,counts})surface.Children.Add(e);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8,HorizontalAlignment=HorizontalAlignment.Right};
        scan.Style=(Style)Resources["AccentButtonStyle"];
        scan.IsEnabled=false;
        cancel.Visibility=go.Visibility=Visibility.Collapsed;
        var defaults=Path.Combine(target,"Windows.old");
        if(Directory.Exists(defaults)){source.Text=defaults;scan.IsEnabled=true;}
        foreach(var b in new[]{cancel,scan,go})actions.Children.Add(b);
        go.Style=(Style)Resources["AccentButtonStyle"];
        surface.Children.Add(actions);status.Children.Add(surface);
        notice.IsOpen=false;
        status.Children.Add(notice);recovery.Children.Add(status);
        var settings=Page("Settings");
        var rules=Group();rules.Children.Add(Heading("Recovery preferences"));
        rules.Children.Add(Card("\uE8B7","Skip existing folders","Leave existing app and personal subfolders untouched. Turn off to recover missing files inside them.",conservative));
        rules.Children.Add(Card("\uE72E","Retry protected items","Use Windows backup mode for access errors. Copies go to Review under Protected. These copies use Robocopy status instead of SHA-256.",backup));
        rules.Children.Add(Card("\uE896","Install UltimateWinUI","Download and verify the latest installer after a successful copy. Avoid Cleanup until your data is safe.",install));
        settings.Children.Add(rules);
        settings.Children.Add(Heading("About"));
        settings.Children.Add(Card("\uE946","Restore WindowsOld","Version 2.0.0  ·  Windows x64  ·  Administrator"));
        settings.Children.Add(Card("\uE72E","File protection","Originals stay in place. Standard copies use SHA-256. Windows, boot files and links are skipped."));
        var prefs=new Button{Content=SymbolIcon("\uE76C",14)};
        prefs.Click+=(_,_)=>nav.SelectedItem=nav.SettingsItem;
        recovery.Children.Add(Card("\uE713","Recovery preferences","Change how existing folders are handled or add UltimateWinUI.",prefs));
        var review=Page("Recovered files");
        review.Children.Add(Heading("File locations"));
        Button FolderButton(string p){
            var b=new Button{Content="Open folder"};
            b.Click+=(_,_)=>{try{Process.Start(new ProcessStartInfo(p){UseShellExecute=true});}catch(Exception e){b.Content=e.Message;}};
            return b;
        }
        review.Children.Add(Card("\uE77B","User profiles","Documents, pictures, desktop items and app data.",FolderButton(Path.Combine(target,"Users"))));
        review.Children.Add(Card("\uECAA","Programs","Applications may need to be reinstalled to restore services or licenses.",FolderButton(Path.Combine(target,"Program Files"))));
        var open=new Button{Content="Open folder"};open.Click+=(_,_)=>Open("Review");
        review.Children.Add(Card("\uE7BA","Review separately","Managed data, unknown profiles and Startup items stay outside their live paths.",open));
        review.Children.Add(Heading("Before clearing the old drive"));
        review.Children.Add(Label("Check the log for errors. Sign in to your cloud storage provider to download online-only files. Keep the old drive until you have verified the restored data."));
        var activity=Page("Activity logs");
        logs.Click+=(_,_)=>Open("Logs");
        activity.Children.Add(Card("\uE8A5","Local logs","Each scan creates a private log with file paths, verification hashes and errors.",logs));
        activity.Children.Add(Heading("Recent sessions"));
        var recent=Group();activity.Children.Add(recent);
        void Refresh(){
            recent.Children.Clear();
            try{
                var dir=new DirectoryInfo(Path.Combine(folder,"Logs")); Recovery.SafeTree(dir.FullName);
                if(dir.Exists)foreach(var entry in dir.EnumerateFiles("*.log").OrderByDescending(x=>x.LastWriteTimeUtc).Take(15)){
                    if(entry.Attributes.HasFlag(FileAttributes.ReparsePoint))continue;
                    var view=new Button{Content="View log"};
                    view.Click+=(_,_)=>{var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"notepad.exe")){UseShellExecute=false};start.ArgumentList.Add(entry.FullName);Process.Start(start);};
                    recent.Children.Add(Card("\uE8A5",entry.LastWriteTime.ToString("f"),$"{entry.Length/1024d:N1} KB",view));
                }
                if(recent.Children.Count==0)recent.Children.Add(Label("Your first scan will appear here."));
            }catch(Exception e){recent.Children.Add(Label(e.Message));}
        }
        var scroller=new ScrollViewer{HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        nav.Content=scroller;
        nav.SelectionChanged+=(_,e)=>{
            if(ReferenceEquals(e.SelectedItem,history))Refresh();
            scroller.Content=e.IsSettingsSelected?settings:ReferenceEquals(e.SelectedItem,history)?activity:ReferenceEquals(e.SelectedItem,folders)?review:recovery;
            scroller.ChangeView(null,0,null);
        };
        nav.SelectedItem=home;
        scroller.Content=recovery;
    }
}
