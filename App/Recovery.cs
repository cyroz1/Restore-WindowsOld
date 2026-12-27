using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Restore;
public record Status(string Phase, string Path, int Done, int Total, int Copied, int Existing, int Errors, long Bytes);
public sealed class Recovery
{
    readonly string source, target, archive;
    readonly CancellationToken stop;
    readonly bool skipExistingFolders,backupMode;
    readonly HashSet<string> retry=new(StringComparer.OrdinalIgnoreCase);
    public int BackupCount {get;private set;}
    readonly HashSet<string> unregistered = new(StringComparer.OrdinalIgnoreCase);
    public long PlannedBytes { get; private set; }
    readonly Action<Status> report;
    readonly TextWriter log;
    readonly List<(string From,string To)> queue = new();
    public int Errors => errors;
    int done, copied, existing, errors;
    long bytes;
    long last;
    const StringComparison CI = StringComparison.OrdinalIgnoreCase;
    public static readonly Regex Stage = new(@"^\.restore-[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$",RegexOptions.IgnoreCase);

    public Recovery(string from,string to,string review,TextWriter output,Action<Status> notify,CancellationToken token,bool skipFolders=false,bool retryDenied=false)
    {
        source=Path.TrimEndingDirectorySeparator(Path.GetFullPath(from));
        target=Path.TrimEndingDirectorySeparator(Path.GetFullPath(to));
        archive=Path.GetFullPath(review);
        skipExistingFolders=skipFolders;backupMode=retryDenied;
        log=output; report=notify; stop=token;
        if(!Path.IsPathFullyQualified(from) || source.StartsWith(@"\\") ||
           new DriveInfo(Path.GetPathRoot(source)!).DriveType is not (DriveType.Fixed or DriveType.Removable))
            throw new IOException("Choose a local installation.");
        SafeTree(source); SafeTree(target); SafeTree(archive);
        if(!Directory.Exists(Path.Combine(source,"Users")) && !Directory.Exists(Path.Combine(source,"Program Files")))
            throw new IOException("Select the folder containing Users or Program Files.");
        var top=Path.GetRelativePath(target,source).Split(Path.DirectorySeparatorChar)[0];
        if(Inside(target,source) || Inside(archive,source) || Inside(source,archive) ||
           (Inside(source,target) && Regex.IsMatch(top,@"^(Users|Windows|Program Files( \(x86\))?|ProgramData)$",RegexOptions.IgnoreCase)))
            throw new IOException("Source overlaps the live installation. Choose a separate drive or Windows.old.");
    }
    static bool Inside(string p,string root) => p.Equals(root,CI) || p.StartsWith(Path.TrimEndingDirectorySeparator(root).TrimEnd('\\')+"\\",CI);
    public static FileAttributes? Attr(string path)
    {
        try{return File.GetAttributes(path);}
        catch(FileNotFoundException){return null;}
        catch(DirectoryNotFoundException){return null;}
    }
    public static void SafeTree(string p)
    {
        for(DirectoryInfo? dir=new(p);dir!=null;dir=dir.Parent)
            if(Attr(dir.FullName)?.HasFlag(FileAttributes.ReparsePoint)==true)
                throw new IOException("Link or mount point: "+dir.FullName);
    }
    void Show(string phase,string p,bool force=false)
    {
        if(!force && Environment.TickCount64-last<150)return;
        last=Environment.TickCount64;
        report(new(phase,p,done,queue.Count+retry.Count,copied,existing,errors,bytes));
    }
    void Fail(string p,Exception e)
    {
        if(backupMode && e is UnauthorizedAccessException && Inside(p,source) && (File.Exists(p)||Directory.Exists(p)))
        {
            retry.Add(p);
            log.WriteLine($"BACKUP REQUEST\t{p}\t{e.Message}");
            return;
        }
        errors++;log.WriteLine($"ERROR\t{p}\t{e.Message}");
    }
    // Only inaccessible entries go into a separate local review tree.
    void RetryProtected(string p)
    {
        SafeTree(p);
        bool directory=Directory.Exists(p);
        string parent=directory?p:Path.GetDirectoryName(p)!;
        string dest=Path.Combine(archive,"Protected",Path.GetRelativePath(source,parent));
        SafeTree(dest);
        Directory.CreateDirectory(dest);
        var start=new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"robocopy.exe")){
            UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true
        };
        start.ArgumentList.Add(parent);
        start.ArgumentList.Add(dest);
        start.ArgumentList.Add(directory?"*":Path.GetFileName(p));
        foreach(string arg in new[]{"/B","/COPY:DAT","/DCOPY:DAT","/XJ","/XC","/XN","/XO","/R:0","/W:0","/NP","/NFL","/NDL"})
            start.ArgumentList.Add(arg);
        if(directory)start.ArgumentList.Add("/E");
        using var proc=System.Diagnostics.Process.Start(start)!;
        string result=proc.StandardOutput.ReadToEnd();
        proc.WaitForExit();
        log.WriteLine($"BACKUP\t{p}\t{dest}\t{proc.ExitCode}\n{result}");
        if(proc.ExitCode>=8)throw new IOException("Windows backup copy failed. Check the log.");
        BackupCount++;
    }
    static bool Review(string rel) => Regex.IsMatch(rel,
        @"^(?:WindowsApps|WpSystem|Program Files(?: \(x86\))?\\(?:WindowsApps|Windows Defender[^\\]*|Windows NT|WindowsPowerShell|ModifiableWindowsApps)|ProgramData\\(?:Packages|Package Cache|Microsoft|ssh|USO[^\\]*|SoftwareDistribution)|Users\\[^\\]+\\(?:NTUSER\.[^\\]+|\.codex|AppData\\(?:Local|Roaming|LocalLow)\\(?:Packages|Microsoft|Temp|ConnectedDevicesPlatform|Publishers|Comms)))($|\\)|\\Startup(\\|$)",RegexOptions.IgnoreCase)
        && (!rel.Contains(@"\Start Menu\",CI) || rel.Contains(@"\Startup\",CI) || rel.EndsWith(@"\Startup",CI));
    static bool Excluded(string name) => Regex.IsMatch(name,
        @"^(Windows|Windows\.old.*|Recovery|Boot|EFI|System Volume Information|\$Recycle\.Bin|\$Windows\..*|PerfLogs|Documents and Settings|Config\.Msi|bootmgr|BOOTNXT|.*\.sys|DumpStack\.log.*|System Recovery)$",RegexOptions.IgnoreCase);
    // These shared directories are traversed even in the conservative folder mode.
    static bool Container(string rel) => Regex.IsMatch(rel,
        @"^(Program Files( \(x86\))?|ProgramData(\\Microsoft(\\Windows(\\Start Menu(\\Programs)?)?)?)?|Users(\\[^\\]+(\\(Desktop|Documents|Downloads|Music|Pictures|Videos|Favorites|Links|Contacts|Saved Games|Searches|3D Objects|OneDrive|Public Desktop|Libraries|AccountPictures|AppData(\\(Local|LocalLow|Roaming(\\Microsoft(\\Windows(\\Start Menu(\\Programs)?)?)?)?))?))?)?)$",RegexOptions.IgnoreCase);
    void Walk(string path)
    {
        stop.ThrowIfCancellationRequested();
        try{
            string rel=Path.GetRelativePath(source,path), name=Path.GetFileName(path);
            if(name.EndsWith('.') || name.EndsWith(' ') || name.Contains(':'))throw new IOException("Ambiguous name");
            var flags=File.GetAttributes(path);
            if(flags.HasFlag(FileAttributes.ReparsePoint)||Stage.IsMatch(name)||Regex.IsMatch(name,@"^\.recover-[a-f0-9]+\.tmp$",RegexOptions.IgnoreCase)){
                log.WriteLine("SKIP LINK OR STAGE\t"+path);return;
            }
            string normal=Path.Combine(target,rel);
            if(Inside(normal,source)||Inside(normal,archive)) throw new IOException("Overlapping paths");
            var parts=rel.Split(Path.DirectorySeparatorChar);
            if(parts.Length==2 && parts[0].Equals("Users",CI) && flags.HasFlag(FileAttributes.Directory) && !Directory.Exists(normal))
                unregistered.Add(parts[1]);
            bool isolated=parts.Length>=2 && parts[0].Equals("Users",CI) && unregistered.Contains(parts[1]);
            string dest=isolated||Review(rel)?Path.Combine(archive,rel):normal;
            if((flags & (FileAttributes.Offline | (FileAttributes)0x400000))!=0 && !flags.HasFlag(FileAttributes.Directory))
                throw new IOException("Cloud placeholder. Download using the original sync provider first.");
            var a=Attr(dest);
            if(a?.HasFlag(FileAttributes.ReparsePoint)==true)throw new IOException("Destination link");
            if(flags.HasFlag(FileAttributes.Directory)){
                if(a!=null && !a.Value.HasFlag(FileAttributes.Directory))throw new IOException("Folder blocked by a file");
                if(a!=null && skipExistingFolders && !Container(rel)){existing++;log.WriteLine("SKIP FOLDER\t"+dest);return;}
                Show("Scanning",path);
                if(a==null)queue.Add((path,dest));
                foreach(string child in Directory.EnumerateFileSystemEntries(path))Walk(child);
            }else if(a!=null){existing++;log.WriteLine("EXISTS\t"+dest);}
            else {PlannedBytes+=new FileInfo(path).Length;queue.Add((path,dest));}
        }catch(Exception e) when(e is not OperationCanceledException){Fail(path,e);}
    }
    public void Scan(Func<string,bool>? select=null)
    {
        log.WriteLine($"SCAN\t{DateTimeOffset.Now:O}\t{source}\t{target}\tSkip existing folders={skipExistingFolders}");
        foreach(string path in Directory.EnumerateFileSystemEntries(source)){
            string name=Path.GetFileName(path);
            if(Excluded(name)||select?.Invoke(name)==false)continue;
            Walk(path);
        }
        foreach(var job in queue)log.WriteLine($"PLAN\t{job.From}\t{job.To}");
        log.Flush(); Show("Ready",source,true);
    }
    public static string Hash(string p) {using var stream=File.OpenRead(p);return Convert.ToHexString(SHA256.HashData(stream));}
    public void Copy()
    {
        foreach(var job in queue){
            stop.ThrowIfCancellationRequested();
            var (src,dst)=job;
            Show("Recovering",src);
            try{
                SafeTree(src); SafeTree(dst);
                if(Attr(dst)!=null){existing++;log.WriteLine("EXISTS\t"+dst);continue;}
                if(Directory.Exists(src)){Directory.CreateDirectory(dst);continue;}
                Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
                using var input=File.OpenRead(src);
                var key=Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(dst)));
                var tmp=Path.Combine(Path.GetDirectoryName(dst)!,".recover-"+key+".tmp");
                bool owned=false;
                SafeTree(tmp);
                try{
                    if (Attr(tmp)==null) {
                        log.WriteLine($"STAGE\t{tmp}\t{dst}");
                        File.Copy(src,tmp,false);
                        owned=true;
                    } else {
                        throw new IOException("Interrupted copy retained. Inspect before retrying: "+tmp);
                    }
                    var sha=Convert.ToHexString(SHA256.HashData(input));
                    if(Hash(tmp)!=sha)throw new IOException("SHA-256 mismatch");
                    stop.ThrowIfCancellationRequested();
                    File.Move(tmp,dst,false);
                    owned=false;
                    copied++;bytes+=input.Length;
                    log.WriteLine($"VERIFIED\t{src}\t{dst}\t{sha}");
                }finally{
                    if(owned && File.Exists(tmp)){File.SetAttributes(tmp,FileAttributes.Normal);File.Delete(tmp);}
                }
            }catch(Exception e) when(e is not OperationCanceledException){Fail(src,e);}
            finally{done++;if(done%1000==0)log.Flush();}
        }
        foreach(string path in retry){
            stop.ThrowIfCancellationRequested();
            Show("Backing up protected items",path,true);
            try{RetryProtected(path);}catch(Exception e){errors++;log.WriteLine($"ERROR\t{path}\t{e.Message}");}
            done++;
        }
        log.WriteLine($"DONE\t{copied} copied, {bytes} bytes, {existing} existing, {errors} errors");
        log.Flush(); Show(errors==0?"Complete":"Review errors",source,true);
    }
}
