using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Runtime.InteropServices;
namespace Restore;
static class Installer
{
    public static async Task Start()
    {
        using var http=new HttpClient{Timeout=TimeSpan.FromMinutes(15)};
        http.DefaultRequestHeaders.UserAgent.ParseAdd("RestoreWindowsOld/2.0");
        using var doc=JsonDocument.Parse(await http.GetStringAsync("https://api.github.com/repos/cyroz1/UltimateWinUI/releases/latest"));
        string arch=RuntimeInformation.OSArchitecture==Architecture.Arm64?"arm64":"x64";
        var item=doc.RootElement.GetProperty("assets").EnumerateArray().Single(a=>{
            var n=a.GetProperty("name").GetString()!;
            return n.StartsWith($"UltimateWinUI-{arch}-Setup-") && n.EndsWith(".exe");
        });
        string url=item.GetProperty("browser_download_url").GetString()!;
        if(!url.StartsWith("https://github.com/cyroz1/UltimateWinUI/releases/download/",StringComparison.Ordinal))throw new IOException("Unexpected installer URL.");
        var temp=Directory.CreateTempSubdirectory("UltimateSetup-");
        string path=Path.Combine(temp.FullName,"Setup.exe");
        try{
            await using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            await using(var data=await http.GetStreamAsync(url))await data.CopyToAsync(file);
            using var guard=File.OpenRead(path);
            if(!("sha256:"+Recovery.Hash(path)).Equals(item.GetProperty("digest").GetString(),StringComparison.OrdinalIgnoreCase))
                throw new IOException("Installer checksum failed.");
            using var setup=Process.Start(new ProcessStartInfo(path){UseShellExecute=false})!;
            await setup.WaitForExitAsync();
            if(setup.ExitCode!=0)throw new IOException($"Setup exit code {setup.ExitCode}");
        }finally{if(File.Exists(path))File.Delete(path);temp.Delete();}
    }
}
