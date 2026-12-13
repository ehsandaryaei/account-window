using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace AccountWindow {
 public static class NativeWindows {
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
  [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr window,int command);
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr window);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
  [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr window);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr window,out uint processId);
  [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr window,uint flags);
  delegate bool EnumCallback(IntPtr window,IntPtr parameter);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumCallback callback,IntPtr parameter);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr window,StringBuilder text,int count);
  public static IntPtr FindMainWindow(int processId){
   IntPtr found=IntPtr.Zero;
   EnumWindows((window,parameter)=>{
    if(Owner(window)!=processId||Root(window)!=window||!IsWindowVisible(window))return true;
    var title=new StringBuilder(512);
    GetWindowText(window,title,title.Capacity);
    if(title.ToString().IndexOf("ChatGPT",StringComparison.OrdinalIgnoreCase)<0)return true;
    found=window;
    return false;
   },IntPtr.Zero);
   return found;
  }
  [DllImport("shell32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CommandLineToArgvW(string commandLine,out int count);
  [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr pointer);
  public static string[] Arguments(string command){int count;IntPtr ptr=CommandLineToArgvW(command,out count);if(ptr==IntPtr.Zero)throw new AppFailure("Could not inspect a native process.");try{var args=new string[count];for(int i=0;i<count;i++)args[i]=Marshal.PtrToStringUni(Marshal.ReadIntPtr(ptr,i*IntPtr.Size));return args;}finally{LocalFree(ptr);}}
  public static int Owner(IntPtr window){uint id;GetWindowThreadProcessId(window,out id);return (int)id;}
  public static IntPtr Root(IntPtr window){return GetAncestor(window,3);}
 }
 public sealed class WindowsRuntime {
  readonly LocalStore store;
  string compatibilityKey;
  public WindowsRuntime(LocalStore local){store=local;}
  public static string ResolveExecutable(string savedPath,Func<string> discover){
   string discovered=discover();
   return HasLayout(discovered)?discovered:HasLayout(savedPath)?savedPath:null;
  }
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
  static extern int GetPackagesByPackageFamily(string family,ref uint count,IntPtr names,ref uint length,IntPtr buffer);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
  static extern int GetPackagePathByFullName(string name,ref uint length,StringBuilder path);
  static string DiscoverRegisteredExecutable(){
   const string family="OpenAI.Codex_2p2nqsd0c76g0";
   const int insufficientBuffer=122;
   uint count=0,length=0;
   if(GetPackagesByPackageFamily(family,ref count,IntPtr.Zero,ref length,IntPtr.Zero)!=insufficientBuffer)return null;
   IntPtr names=Marshal.AllocHGlobal(checked((int)count*IntPtr.Size));
   try{
    IntPtr buffer=Marshal.AllocHGlobal(checked((int)length*2));
    try{
     if(GetPackagesByPackageFamily(family,ref count,names,ref length,buffer)!=0)return null;
     string bestPath=null;
     Version bestVersion=null;
     for(int i=0;i<count;i++){
      string name=Marshal.PtrToStringUni(Marshal.ReadIntPtr(names,i*IntPtr.Size));
      var fields=name.Split('_');
      Version version;
      if(fields.Length<2||!Version.TryParse(fields[1],out version)||(bestVersion!=null&&version<=bestVersion))continue;
      uint size=0;
      if(GetPackagePathByFullName(name,ref size,null)!=insufficientBuffer)continue;
      var root=new StringBuilder(checked((int)size));
      if(GetPackagePathByFullName(name,ref size,root)!=0)continue;
      string path=Path.Combine(root.ToString(),"app","ChatGPT.exe");
      if(!HasLayout(path))continue;
      bestPath=path;
      bestVersion=version;
     }
     return bestPath;
    }finally{Marshal.FreeHGlobal(buffer);}
   }finally{Marshal.FreeHGlobal(names);}
  }
  public static string DiscoverExecutable(){
   string registered=DiscoverRegisteredExecutable();
   if(registered!=null)return registered;
   foreach(var p in Process.GetProcessesByName("ChatGPT")){using(p){try{string path=p.MainModule.FileName;if(HasLayout(path))return path;}catch{}}}
   string apps=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"WindowsApps");
   try{foreach(string dir in Directory.GetDirectories(apps,"OpenAI.Codex_*").OrderByDescending(x=>x)){
    string path=Path.Combine(dir,"app","ChatGPT.exe");if(HasLayout(path))return path;
   }}catch(UnauthorizedAccessException){}return null;
  }
  static bool HasLayout(string path){return !String.IsNullOrEmpty(path)&&Path.GetFileName(path).Equals("ChatGPT.exe",StringComparison.OrdinalIgnoreCase)&&File.Exists(path)&&File.Exists(Path.Combine(Path.GetDirectoryName(path),"resources","codex.exe"))&&File.Exists(Path.Combine(Path.GetDirectoryName(path),"resources","app.asar"));}
  public void ValidateExecutable(string path,bool reopening=false){
   if(!(reopening ? File.Exists(path)&&File.Exists(Path.Combine(Path.GetDirectoryName(path),"resources","app.asar")) : HasLayout(path)))throw new AppFailure("Could not locate a complete ChatGPT/Codex installation. Use Tools → Choose native app to select it.");
   string archive=Path.Combine(Path.GetDirectoryName(path),"resources","app.asar");var info=new FileInfo(archive);string key=path+info.Length+info.LastWriteTimeUtc.Ticks;
   if(key==compatibilityKey)return;
   bool found=false;using(var file=File.OpenRead(archive)){byte[] buffer=new byte[1024*1024];string tail="";int size;while((size=file.Read(buffer,0,buffer.Length))>0){string text=tail+Encoding.ASCII.GetString(buffer,0,size);if(text.Contains("CODEX_ELECTRON_USER_DATA_PATH")){found=true;break;}tail=text.Substring(Math.Max(0,text.Length-64));}}
   if(!found)throw new AppFailure("This native version does not expose the expected independent-profile startup option. Launch was blocked.");compatibilityKey=key;
  }
  public static ProcessStartInfo StartInfo(string executable,ProfileDefinition profile){
   var info=new ProcessStartInfo(executable){UseShellExecute=false,WorkingDirectory=profile.RootPath,Arguments="--user-data-dir=\""+profile.DesktopPath+"\""};
   var inherited=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);foreach(DictionaryEntry pair in Environment.GetEnvironmentVariables())inherited[(string)pair.Key]=(string)pair.Value;
   info.EnvironmentVariables.Clear();foreach(var pair in Policy.IsolatedEnvironment(inherited,profile.HomePath,profile.DesktopPath))info.EnvironmentVariables[pair.Key]=pair.Value;return info;
  }
  public List<int> MatchingProcesses(ProfileDefinition profile,string executable){
   var ids=new List<int>();using(var query=new ManagementObjectSearcher("SELECT ProcessId,CommandLine,ExecutablePath FROM Win32_Process WHERE Name='ChatGPT.exe'")){
    query.Options.Timeout=TimeSpan.FromSeconds(5);
    using(var results=query.Get())foreach(ManagementObject row in results){using(row){string cmd=row["CommandLine"] as string,path=row["ExecutablePath"] as string;if(String.IsNullOrEmpty(cmd)||String.IsNullOrEmpty(path))continue;
     if(!Policy.MatchesProfile(NativeWindows.Arguments(cmd),profile.DesktopPath))continue;
     if(!Policy.SameNativeApp(path,executable))throw new AppFailure("An unrecognized executable is using this profile. Nothing was launched or closed.");
     ids.Add(Convert.ToInt32(row["ProcessId"]));
    }}
   }return ids;
  }
  public void ValidateIdentity(ProfileDefinition profile){
   var identity=IdentityReader.ReadSaved(profile.HomePath);
   if(!String.IsNullOrEmpty(profile.ExpectedAccountId)&&!Policy.IdentityMatches(profile.ExpectedAccountId,identity.AccountId))throw new AppFailure("This folder's saved account differs from the profile. Nothing was switched. Check identity before continuing.");
   if(!String.IsNullOrEmpty(profile.ExpectedEmail)&&!String.Equals(identity.Email,profile.ExpectedEmail,StringComparison.OrdinalIgnoreCase))throw new AppFailure("The saved email does not match this profile. Nothing was switched.");
   string config=Path.Combine(profile.HomePath,"config.toml");
   if(File.Exists(config)&&Regex.IsMatch(File.ReadAllText(config),@"(?m)^\s*(?:sqlite_home|""sqlite_home""|'sqlite_home')\s*="))throw new AppFailure("A sqlite_home override is present. Review the existing configuration before using this profile; no file was changed.");
  }
  public PreparedWindow Prepare(ProfileDefinition profile,string executable){
   ValidateExecutable(executable);ValidateIdentity(profile);
   if(!Directory.Exists(profile.HomePath)||!Directory.Exists(profile.DesktopPath))throw new AppFailure("The profile folders are missing. No folder was recreated or replaced.");
   int selected=Policy.SelectProcess(MatchingProcesses(profile,executable).ToArray());if(selected<0)throw new AppFailure("More than one main process matches this profile. No duplicate window was opened.");
   bool created=false;
   using(var gate=new Mutex(false,"Local\\AccountWindow.Profile."+profile.Id)){
    if(!gate.WaitOne(0))throw new AppFailure("This account is already being opened. Try again when it is ready.");
    try{
     selected=Policy.SelectProcess(MatchingProcesses(profile,executable).ToArray());if(selected<0)throw new AppFailure("Duplicate native processes match this profile.");
     if(selected==0){store.BackupLogin(profile);using(var p=Process.Start(StartInfo(executable,profile)))selected=p.Id;created=true;store.Audit(profile.Id,"launch","started",selected);}
     else if(NativeWindows.FindMainWindow(selected)==IntPtr.Zero){
      // The app may keep a hidden window after Close. Let Electron reopen it
      // through its single-instance handler so its renderer regains input.
      string runningExecutable;
      using(var running=Process.GetProcessById(selected))runningExecutable=running.MainModule.FileName;
      if(!Policy.SameNativeApp(runningExecutable,executable))throw new AppFailure("The running profile executable changed. Try again.");
      // Reopen through that instance's version, never migrate a live profile.
      ValidateExecutable(runningExecutable,true);
      using(var request=Process.Start(StartInfo(runningExecutable,profile))){}store.Audit(profile.Id,"reopen","requested-existing-instance",selected);
     }
     DateTime end=DateTime.UtcNow.AddSeconds(35);IntPtr window=IntPtr.Zero;
     while(DateTime.UtcNow<end){using(var process=Process.GetProcessById(selected)){if(process.HasExited)throw new AppFailure("The native app closed before its window was ready.");window=NativeWindows.FindMainWindow(selected);}
      if(window!=IntPtr.Zero&&NativeWindows.IsWindow(window)&&NativeWindows.Owner(window)==selected)break;Thread.Sleep(200);
     }
     if(window==IntPtr.Zero)throw new TimeoutException("The account is still starting. Click again to select its existing window.");
     return new PreparedWindow{ProcessId=selected,Window=window,Created=created};
    }finally{gate.ReleaseMutex();}
   }
  }
  public bool Activate(ProfileDefinition profile,PreparedWindow prepared){
   IntPtr window=prepared.Window;
   if(!NativeWindows.IsWindow(window)||!NativeWindows.IsWindowVisible(window)||NativeWindows.Owner(window)!=prepared.ProcessId)throw new AppFailure("The selected window is no longer visible. Try switching again.");
   if(Policy.RequiresRestore(NativeWindows.IsWindowVisible(window),NativeWindows.IsIconic(window)))NativeWindows.ShowWindowAsync(window,9);
   bool already=NativeWindows.Root(NativeWindows.GetForegroundWindow())==window;
   bool accepted=already||NativeWindows.SetForegroundWindow(window);
   // Do not discard the return value or claim success based only on a PID.
   bool verified=false;for(int i=0;i<8;i++){
    IntPtr foreground=NativeWindows.Root(NativeWindows.GetForegroundWindow());verified=Policy.ActivationVerified(window,foreground,accepted)&&NativeWindows.Owner(foreground)==prepared.ProcessId;
    if(verified)break;Thread.Sleep(25);
   }
   store.Audit(profile.Id,"activation",verified?"foreground-verified":"foreground-denied",prepared.ProcessId);return verified;
  }
  public List<ProfileDefinition> ImportLegacy(){
   string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenAI","NativeCompanyProfiles"),file=Path.Combine(root,"profiles.json");
   if(!File.Exists(file))return new List<ProfileDefinition>();
   var data=IdentityReader.Map(LocalStore.Json().DeserializeObject(File.ReadAllText(file)));object value;
   if(!data.TryGetValue("Profiles",out value))return new List<ProfileDefinition>();
   var result=new List<ProfileDefinition>();foreach(object item in (object[])value){var profile=IdentityReader.Map(item);object removed;
    if(profile.TryGetValue("Removed",out removed)&&Object.Equals(removed,true))continue;
    string folder=IdentityReader.Text(profile,"Folder");if(folder==null||!Regex.IsMatch(folder,@"^(Company[1-9][0-9]*|profile-[a-f0-9]{32})$"))continue;
    string path=Path.Combine(root,folder);if(!Directory.Exists(Path.Combine(path,"codex"))||!Directory.Exists(Path.Combine(path,"desktop")))continue;
    var identity=IdentityReader.ReadSaved(Path.Combine(path,"codex"));string expected=IdentityReader.Text(profile,"ExpectedEmail");
    if(!String.IsNullOrEmpty(expected)&&!String.Equals(expected,identity.Email,StringComparison.OrdinalIgnoreCase))throw new AppFailure("An imported profile's expected email differs from its saved identity. Import stopped.");
    result.Add(new ProfileDefinition{Id=Guid.NewGuid().ToString("N"),Name=IdentityReader.Text(profile,"Name")??"Account",RootPath=path,ExpectedAccountId=identity.AccountId,ExpectedEmail=identity.Email});
   }return result;
  }
  public static ProfileDefinition NewProfile(string name,LocalStore local){
   string id=Guid.NewGuid().ToString("N"),root=Path.Combine(local.DirectoryPath,"Profiles",id);Directory.CreateDirectory(Path.Combine(root,"codex"));Directory.CreateDirectory(Path.Combine(root,"desktop"));
   File.WriteAllText(Path.Combine(root,"codex","config.toml"),"cli_auth_credentials_store = \"file\"\n",new UTF8Encoding(false));return new ProfileDefinition{Id=id,Name=name,RootPath=root};
  }
 }
}
