using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System.Diagnostics;
using System.Security.Principal;

namespace Restore;
public partial class App : Application
{
    Window window = null!;
    readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Restore-WindowsOld");
    readonly string target=Path.GetPathRoot(Environment.SystemDirectory)!;
    TextBox source = null!;
    Button browse = null!;
    Button scan = null!;
    Button go = null!;
    Button cancel = null!;
    Button logs = null!;
    ProgressBar progress = null!;
    TextBlock title = null!;
    TextBlock path = null!;
    TextBlock counts = null!;
    ToggleSwitch conservative=null!;
    ToggleSwitch backup=null!;
    ToggleSwitch install = null!;
    InfoBar notice = null!;
    CancellationTokenSource? token;
    Recovery? run;
    StreamWriter? writer;
    bool busy;
    public App(){InitializeComponent();}
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        source=new(){PlaceholderText=@"D:\Windows.old or E:\",HorizontalAlignment=HorizontalAlignment.Stretch};
        browse=new(){Content="Browse…",VerticalAlignment=VerticalAlignment.Bottom};
        scan=new(){Content="Scan files"};
        go=new(){Content="Recover missing files",IsEnabled=false};
        cancel=new(){Content="Cancel",IsEnabled=false};
        logs=new(){Content="Open logs"};
        progress=new(){Minimum=0,Maximum=100};
        title=new(){FontSize=20,Text="Ready to scan"};
        path=new(){TextTrimming=TextTrimming.CharacterEllipsis,Opacity=.78};
        counts=new(){TextWrapping=TextWrapping.Wrap};
        conservative=new();backup=new();
        install=new();
        notice=new(){IsOpen=true,IsClosable=false,Severity=InfoBarSeverity.Informational,Message="Choose a trusted backup containing Users or Program Files. Scan first to see the plan."};
        BuildShell();
        browse.Click+=async (_,_)=>{
            try{
                var picker=new Microsoft.Windows.Storage.Pickers.FolderPicker(window.AppWindow.Id);
                var result=await picker.PickSingleFolderAsync();
                if(result!=null)source.Text=result.Path;
            }catch(Exception e){Message("Type the full folder path. "+e.Message,true);}
        };
        backup.Toggled+=(_,_)=>ResetPlan();
        conservative.Toggled+=(_,_)=>ResetPlan();
        source.TextChanged+=(_,_)=>ResetPlan();
        void ResetPlan(){go.Visibility=Visibility.Collapsed;scan.Style=(Style)Resources["AccentButtonStyle"];go.IsEnabled=false;writer?.Dispose();writer=null;run=null;title.Text="Ready to scan";counts.Text=path.Text="";progress.Value=0;notice.IsOpen=false;scan.IsEnabled=!string.IsNullOrWhiteSpace(source.Text);}
        scan.Click+=async (_,_)=>await Execute(false);
        go.Click+=async (_,_)=>await Execute(true);
        cancel.Click+=(_,_)=>{token?.Cancel();cancel.IsEnabled=false;title.Text="Stopping after the current file…";};
        window.AppWindow.Closing+=(_,e)=>{if(busy){e.Cancel=true;token?.Cancel();title.Text="Stopping… Close again after cancellation.";}else writer?.Dispose();};
        window.Activate();
    }
    void Open(string name){
        try{string p=Path.Combine(folder,name);Recovery.SafeTree(p);Directory.CreateDirectory(p);Process.Start(new ProcessStartInfo(p){UseShellExecute=true});}
        catch(Exception e){Message(e.Message,true);}
    }
    void Message(string message,bool error=false){
        notice.IsOpen=true;notice.Severity=error?InfoBarSeverity.Warning:InfoBarSeverity.Informational;notice.Message=message;
    }
    static string Size(long n)=>n switch{
        <1024=>$"{n:N0} bytes",
        <1048576=>$"{n/1024d:N1} KiB",
        <1073741824=>$"{n/1048576d:N1} MiB",
        _=>$"{n/1073741824d:N2} GiB"
    };
    void Update(Status s){
        title.Text=s.Phase;path.Text=s.Path;progress.IsIndeterminate=s.Phase=="Scanning";
        progress.Value=s.Total==0?0:100d*s.Done/s.Total;
        counts.Text=$"{s.Done:N0} / {s.Total:N0} items   •   {s.Copied:N0} copied   •   {Size(s.Bytes)}\n{s.Existing:N0} existing items skipped   •   {s.Errors:N0} errors";
    }
    async Task Execute(bool apply){
        if(busy)return;
        title.Text=apply?"Recovering":"Scanning";
        busy=true;backup.IsEnabled=conservative.IsEnabled=scan.IsEnabled=source.IsEnabled=browse.IsEnabled=go.IsEnabled=install.IsEnabled=false;
        cancel.IsEnabled=true;cancel.Visibility=Visibility.Visible;go.Visibility=scan.Visibility=Visibility.Collapsed;
        bool keep=false;
        try{
            if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))throw new IOException("Administrator approval required.");
            Status? latest=null;
            if(!apply){
                writer?.Dispose();token?.Dispose();token=new();
                string logDir=Path.Combine(folder,"Logs"); Recovery.SafeTree(logDir);Directory.CreateDirectory(logDir);
                writer=new StreamWriter(Path.Combine(logDir,$"Restore-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.log"));
                var dispatcher=window.DispatcherQueue;
                run=new Recovery(source.Text.Trim().Trim('"'),target,Path.Combine(folder,"Review"),writer,
                    s=>{latest=s;dispatcher.TryEnqueue(()=>Update(s));},token.Token,conservative.IsOn,backup.IsOn);
                Message("Scanning only. No source files will be changed.");
                await Task.Run(()=>run.Scan());
                keep=latest?.Total>0;
                if(latest!=null)Update(latest);
                Message(keep?$"Plan includes {Size(run.PlannedBytes)}. Check Logs for paths and errors before recovering.":"No missing items found. Check the log for skipped paths.",latest?.Errors>0);
            }else{
                if(run!.PlannedBytes>new DriveInfo(target).AvailableFreeSpace)throw new IOException("Insufficient space for the planned files.");
                Message("Copying and verifying files. You can cancel and scan again later.");
                await Task.Run(()=>run!.Copy());
                writer!.Flush();
                if(run!.Errors!=0) Message("Some paths could not be recovered. Open the log and look for ERROR.",true);
                else {
                    Message($"Recovery complete. {run.BackupCount} backup operations. Check the review folder before retiring the old drive.");
                    if(install.IsOn){cancel.IsEnabled=false;Message("Downloading and verifying UltimateWinUI. Avoid Cleanup until your data is safe.");await Installer.Start();Message("Recovery and installation complete.");}
                }
            }
        }catch(OperationCanceledException){writer?.WriteLine("CANCELLED");title.Text="Cancelled";Message("Completed files are safe. Scan again to continue.");}
        catch(Exception e){writer?.WriteLine("ERROR\t"+e.Message);Message(e.Message,true);title.Text="Review required";}
        finally{
            if(!keep){writer?.Dispose();writer=null;run=null;}
            cancel.Visibility=Visibility.Collapsed;scan.Visibility=Visibility.Visible;
            go.Visibility=keep?Visibility.Visible:Visibility.Collapsed;
            scan.Style=keep?null:(Style)Resources["AccentButtonStyle"];
            busy=false;cancel.IsEnabled=false;progress.IsIndeterminate=false;
            backup.IsEnabled=conservative.IsEnabled=source.IsEnabled=browse.IsEnabled=scan.IsEnabled=install.IsEnabled=true;go.IsEnabled=keep;
        }
    }
}
