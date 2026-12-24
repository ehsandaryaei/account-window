using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using System.Reflection;
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly:AssemblyTitle("AccountWindow")]
[assembly:AssemblyDescription("Independent Windows account window switcher")]
namespace AccountWindow {
 static class Program {
  [STAThread] static int Main(string[] args){
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   bool demo=args.Contains("--demo");
   try{
    var store=new LocalStore();var settings=demo?new AppSettings():store.Load();
    if(demo){settings.Profiles.Add(new ProfileDefinition{Id="demo-work",Name="Work account",ExpectedEmail="work@example.com",ExpectedAccountId="demo-work"});settings.Profiles.Add(new ProfileDefinition{Id="demo-personal",Name="Personal account",ExpectedEmail="personal@example.com",ExpectedAccountId="demo-personal"});}
    else {settings.NativeExecutable=WindowsRuntime.ResolveExecutable(settings.NativeExecutable,WindowsRuntime.DiscoverExecutable);
     if(args.Contains("--import-existing")){var runtime=new WindowsRuntime(store);foreach(var profile in runtime.ImportLegacy())if(!settings.Profiles.Any(p=>String.Equals(Policy.Canonical(p.RootPath),Policy.Canonical(profile.RootPath),StringComparison.OrdinalIgnoreCase)))settings.Profiles.Add(profile);}
    }
    if(args.Contains("--fa"))settings.Language="fa";
    if(args.Contains("--diagnose")){
     Console.WriteLine(LocalStore.Json().Serialize(new{version=ReleaseCheck.CurrentVersion.ToString(3),profileCount=settings.Profiles.Count,nativeFound=!String.IsNullOrEmpty(settings.NativeExecutable),cachedIdentitiesMatch=settings.Profiles.All(p=>Policy.IdentityMatches(p.ExpectedAccountId,IdentityReader.ReadSaved(p.HomePath).AccountId))}));return 0;
    }
    bool first;using(var mutex=new Mutex(true,demo?"Local\\AccountWindow.Demo":"Local\\AccountWindow.Main",out first))using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,demo?"Local\\AccountWindow.Demo.Show":"Local\\AccountWindow.Main.Show")){
     if(!first){show.Set();return 0;}
     if(!demo)store.Save(settings);
     using(var form=new MainForm(store,settings,demo)){
      RegisteredWaitHandle handler=ThreadPool.RegisterWaitForSingleObject(show,(state,timedOut)=>{try{form.BeginInvoke((Action)(()=>form.Reveal()));}catch{}},null,Timeout.Infinite,false);
      Application.Run(form);handler.Unregister(null);
     }
    }return 0;
   }catch{MessageBox.Show("AccountWindow could not start. Check the local settings file or rebuild from source. No account data was deleted.","AccountWindow",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
  }
 }
}
