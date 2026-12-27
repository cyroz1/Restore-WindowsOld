using Restore;
var root=Directory.CreateTempSubdirectory("RestoreTests-").FullName;
string src=Path.Combine(root,"backup"),dst=Path.Combine(root,"live"),review=Path.Combine(root,"review");
void Check(bool result,string label){
    if(!result)throw new InvalidOperationException(label);
    Console.WriteLine("PASS "+label);
}
string Put(string parent,string rel,string text="old"){
    string p=Path.Combine(parent,rel);Directory.CreateDirectory(Path.GetDirectoryName(p)!);File.WriteAllText(p,text);return p;
}
Recovery New(bool skip=false,CancellationToken token=default)=>new(src,dst,review,TextWriter.Null,_=>{},token,skip);
try{
    string existing=Put(dst,@"Users\Test\Documents\existing.txt","keep");
    Put(src,@"Users\Test\Documents\existing.txt");
    var missing=Put(src,@"Users\Test\Documents\sub\item.txt");
    Put(dst,@"Users\Test\Documents\sub\another.txt");
    Put(src,@"Users\Test\AppData\Local\Tools\tool.txt");
    Put(src,@"Users\Test\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup\shortcut.lnk");
    Put(src,@"Users\Other\Documents\private.txt");
    Put(src,@"Program Files\Tools\plugin.txt");
    Put(dst,@"Program Files\Tools\installed.txt");
    Put(src,@"Windows\ignored.txt");
    Put(src,@"Users\Test\Desktop\late.txt");
    Put(src,@"Users\Test\Desktop\zero.txt","");
    Put(src,@"Users\Test\.restore-"+Guid.NewGuid()+@"\old.dat");
    var r=New(true); r.Scan();
    Check(!Directory.Exists(Path.Combine(dst,@"Users\Test\Desktop")),"scan does not copy");
    var late=Put(dst,@"Users\Test\Desktop\late.txt","new");
    r.Copy();
    Check(r.Errors==0,"conservative copy");
    Check(File.ReadAllText(existing)=="keep" && File.ReadAllText(late)=="new","collisions before and after scan");
    Check(!File.Exists(Path.Combine(dst,@"Users\Test\Documents\sub\item.txt")) && !File.Exists(Path.Combine(dst,@"Program Files\Tools\plugin.txt")),"skip existing subfolders");
    Check(File.Exists(Path.Combine(review,@"Users\Test\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup\shortcut.lnk")),"isolate Startup");
    Check(File.Exists(Path.Combine(review,@"Users\Other\Documents\private.txt")),"isolate unknown profiles");
    Check(!Directory.Exists(Path.Combine(dst,"Windows")),"exclude Windows");
    var cancel=new CancellationTokenSource();r=New(false,cancel.Token);r.Scan();cancel.Cancel();
    try{r.Copy();throw new Exception("not cancelled");}catch(OperationCanceledException){Check(File.Exists(missing),"cancel preserves source");}
    r=New();r.Scan();r.Copy();
    Check(File.Exists(missing)&&Recovery.Hash(missing)==Recovery.Hash(Path.Combine(dst,@"Users\Test\Documents\sub\item.txt")),"merge missing files and retain originals");
    Check(File.Exists(Path.Combine(dst,@"Program Files\Tools\plugin.txt")),"missing plugin");
    r=New();r.Scan();r.Copy();
    Check(r.PlannedBytes==0&&r.Errors==0&&!Directory.EnumerateFileSystemEntries(dst,".recover-*",SearchOption.AllDirectories).Any(),"idempotent rerun and cleanup");
    try{new Recovery(src,src,review,TextWriter.Null,_=>{},default);throw new Exception("overlap");}catch(IOException){Check(true,"source guard");}
    var locked=Put(src,@"Users\Test\Documents\locked.txt");
    r=New();r.Scan();
    using(var stream=File.Open(locked,FileMode.Open,FileAccess.Read,FileShare.None)){r.Copy();}
    Check(r.Errors==1&&!File.Exists(Path.Combine(dst,@"Users\Test\Documents\locked.txt")),"locked file retained");
}finally{
    if(Path.GetDirectoryName(root)==Path.TrimEndingDirectorySeparator(Path.GetTempPath()) && Path.GetFileName(root).StartsWith("RestoreTests-"))Directory.Delete(root,true);
}
