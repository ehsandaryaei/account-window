using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using AccountWindow;
class AdapterTests {
 static int failures;static void Test(string name,Action action){try{action();Console.WriteLine("PASS "+name);}catch(Exception e){failures++;Console.WriteLine("FAIL "+name+": "+e.GetType().Name);}}
 static void Assert(bool value){if(!value)throw new Exception("Assertion failed");}
 static string fixture;
 static void WriteZipEntry(ZipArchive zip,string name,string content){
  using(var writer=new StreamWriter(zip.CreateEntry(name).Open()))writer.Write(content);
 }
 static ReleaseCheck.Release Release(string version,string target,bool preview=false,bool draft=false,string state="uploaded"){
  return new ReleaseCheck.Release{
   tag_name="v"+version,prerelease=preview,draft=draft,
   assets=new[]{new ReleaseCheck.Asset{name="AccountWindow-"+version+"-"+target+".zip",state=state}}
  };
 }
 static string Token(object claims){
  return "test."+Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(LocalStore.Json().Serialize(claims))).TrimEnd('=').Replace('+','-').Replace('/','_')+".fixture";
 }
 static string WorkspaceLogin(string accessSubject,string accessWorkspace,string accessEmail="person@example.com"){
  var identity=Token(new Dictionary<string,object>{{"sub","user-a"},{"email","person@example.com"},{"https://api.openai.com/auth",new{chatgpt_account_id="a",user_id="u"}}});
  var access=Token(new Dictionary<string,object>{{"sub",accessSubject},{"https://api.openai.com/profile",new{email=accessEmail}},{"https://api.openai.com/auth",new{chatgpt_account_id=accessWorkspace,user_id="u"}}});
  return LocalStore.Json().Serialize(new{tokens=new{account_id="other-workspace",id_token=identity,access_token=access}});
 }
 static string Auth(string account,string email,string claim){
  string payload=Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(LocalStore.Json().Serialize(new Dictionary<string,object>{{"email",email},{"https://api.openai.com/auth",new Dictionary<string,object>{{"chatgpt_account_id",claim}}}}))).TrimEnd('=').Replace('+','-').Replace('/','_');
  return LocalStore.Json().Serialize(new{tokens=new{account_id=account,id_token="test."+payload+".fixture"}});
 }
 static int Main(){
  fixture=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixtures-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(fixture);
  try{
   var profile=new ProfileDefinition{Id="fixture",Name="Test",RootPath=Path.Combine(fixture,"profile"),ExpectedAccountId="a",ExpectedEmail="person@example.com"};Directory.CreateDirectory(profile.HomePath);Directory.CreateDirectory(profile.DesktopPath);
   Test("Chat archive reads numbered files and saves only the chosen original chat records",()=>{
    const string first="{\"id\":\"a\",\"title\":\"First\",\"current_node\":\"chosen\",\"mapping\":{\"chosen\":{\"parent\":null,\"message\":{\"author\":{\"role\":\"user\"},\"content\":{\"parts\":[\"visible text\"]}}},\"other\":{\"message\":{\"author\":{\"role\":\"assistant\"},\"content\":{\"parts\":[\"alternate branch\"]}}}}}";
    const string second="{\"id\":\"b\",\"title\":\"Second\",\"mapping\":{}}";
    string archive=Path.Combine(fixture,"export.zip");
    using(var zip=ZipFile.Open(archive,ZipArchiveMode.Create)){
     WriteZipEntry(zip,"data/conversations-001.json","["+first+"]");
     WriteZipEntry(zip,"data/conversations-002.json","["+first+","+second+"]");
     WriteZipEntry(zip,"user.json","private unrelated record");
    }
    var chats=ChatArchive.Read(archive);
    Assert(chats.Count==2&&chats[0].Transcript.Contains("visible text")&&!chats[0].Transcript.Contains("alternate branch"));
    string json=Path.Combine(fixture,"conversations.json");
    File.WriteAllText(json,"existing output");
    ChatArchive.Save(json,new[]{chats[0]});
    string saved=File.ReadAllText(json);
    Assert(saved.Contains("alternate branch")&&!saved.Contains("Second")&&!saved.Contains("private unrelated record"));
    var records=LocalStore.Json().DeserializeObject(saved) as object[];
    Assert(records!=null&&records.Length==1);
   });
   Test("Updates choose the highest published compatible version numerically",()=>{
    var releases=new[]{
     Release("0.1.11","macos-arm64"),Release("0.1.9","windows-x64"),Release("0.1.10","windows-x64",preview:true),
     Release("0.1.12","windows-x64",draft:true),Release("0.1.13","windows-x64",state:"new"),
     Release("0.1.14-rc.1","windows-x64")
    };
    var update=ReleaseCheck.Select(releases,new Version(0,1,8),true);
    Assert(update.Version==new Version(0,1,10)&&update.Preview);
    Assert(update.DownloadUrl=="https://github.com/ehsandaryaei/account-window/releases/download/v0.1.10/AccountWindow-0.1.10-windows-x64.zip");
    Assert(ReleaseCheck.Select(releases,new Version(0,1,8),false).Version==new Version(0,1,9));
    Assert(ReleaseCheck.Select(releases,new Version(0,1,10),true)==null);
   });
   Test("Windows command-line parsing preserves quoted spaces",()=>{var args=NativeWindows.Arguments("\"C:\\app\\ChatGPT.exe\" --user-data-dir=\"C:\\profile with spaces\\desktop\"");Assert(Policy.MatchesProfile(args,"C:\\profile with spaces\\desktop"));});
   Test("Stale native executable is replaced even if the old exe still exists",()=>{
    var previous=Path.Combine(fixture,"old","ChatGPT.exe");
    Directory.CreateDirectory(Path.GetDirectoryName(previous));File.WriteAllText(previous,"");
    var current=Path.Combine(fixture,"current","ChatGPT.exe");
    string resources=Path.Combine(Path.GetDirectoryName(current),"resources");
    Directory.CreateDirectory(resources);File.WriteAllText(current,"");
    File.WriteAllText(Path.Combine(resources,"codex.exe"),"");File.WriteAllText(Path.Combine(resources,"app.asar"),"");
    Assert(WindowsRuntime.ResolveExecutable(previous,()=>current)==current);
    Assert(WindowsRuntime.ResolveExecutable(current,()=>null)==current);
    Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(previous),"resources"));
    File.WriteAllText(Path.Combine(Path.GetDirectoryName(previous),"resources","codex.exe"),"");
    File.WriteAllText(Path.Combine(Path.GetDirectoryName(previous),"resources","app.asar"),"");
    Assert(WindowsRuntime.ResolveExecutable(previous,()=>current)==current);
    Assert(WindowsRuntime.ResolveExecutable("missing",()=>"missing")==null);
   });
   Test("Retired package can reopen without its removed backend but cannot start a fresh session",()=>{
    string exe=Path.Combine(fixture,"retired","ChatGPT.exe");
    Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(exe),"resources"));File.WriteAllText(exe,"");
    File.WriteAllText(Path.Combine(Path.GetDirectoryName(exe),"resources","app.asar"),"CODEX_ELECTRON_USER_DATA_PATH");
    var runtime=new WindowsRuntime(new LocalStore(fixture));runtime.ValidateExecutable(exe,true);
    try{runtime.ValidateExecutable(exe);throw new Exception("Not blocked");}catch(AppFailure){}
   });
   Test("Native process launch uses separate home, database and desktop",()=>{var start=WindowsRuntime.StartInfo("C:\\app\\ChatGPT.exe",profile);Assert(!start.UseShellExecute);Assert(start.EnvironmentVariables["CODEX_HOME"]==profile.HomePath);Assert(start.EnvironmentVariables["CODEX_SQLITE_HOME"]==profile.HomePath);Assert(start.EnvironmentVariables["CODEX_ELECTRON_USER_DATA_PATH"]==profile.DesktopPath);Assert(Policy.MatchesProfile(NativeWindows.Arguments("\""+start.FileName+"\" "+start.Arguments),profile.DesktopPath));});
   Test("Missing saved login is a signed-out state",()=>Assert(!IdentityReader.ReadSaved(profile.HomePath).Present));
   File.WriteAllText(Path.Combine(profile.HomePath,"auth.json"),Auth("a","person@example.com","a"));
   Test("Saved identity is read without returning tokens",()=>{var identity=IdentityReader.ReadSaved(profile.HomePath);Assert(identity.AccountId=="a"&&identity.Email=="person@example.com");Assert(identity.GetType().GetField("tokens")==null);});
   Test("Pinned identity mismatch blocks before launching",()=>{profile.ExpectedAccountId="b";try{new WindowsRuntime(new LocalStore(fixture)).ValidateIdentity(profile);throw new Exception("Not blocked");}catch(AppFailure){}finally{profile.ExpectedAccountId="a";}});
   Test("History-location overrides are preserved and blocked",()=>{string config=Path.Combine(profile.HomePath,"config.toml");File.WriteAllText(config,"sqlite_home = \"C:/another-account\"\n");try{new WindowsRuntime(new LocalStore(fixture)).ValidateIdentity(profile);throw new Exception("Not blocked");}catch(AppFailure){Assert(File.ReadAllText(config).Contains("another-account"));}finally{File.Delete(config);}});
   Test("Mismatched token account fields are rejected",()=>{File.WriteAllText(Path.Combine(profile.HomePath,"auth.json"),Auth("a","person@example.com","b"));try{IdentityReader.ReadSaved(profile.HomePath);throw new Exception("Not blocked");}catch(AppFailure){}finally{File.WriteAllText(Path.Combine(profile.HomePath,"auth.json"),Auth("a","person@example.com","a"));}});
   Test("Settings persist profile references without auth tokens",()=>{var local=new LocalStore(Path.Combine(fixture,"settings"));var settings=new AppSettings();settings.Profiles.Add(profile);local.Save(settings);string text=File.ReadAllText(Path.Combine(local.DirectoryPath,"settings.json"));Assert(!text.Contains("id_token")&&!text.Contains("access_token")&&!text.Contains("refresh_token"));Assert(local.Load().Profiles[0].RootPath==profile.RootPath);local.Save(settings);Assert(File.Exists(Path.Combine(local.DirectoryPath,"settings.json.bak")));});
   string loginPath=Path.Combine(profile.HomePath,"auth.json");
   Test("The same user can open a different workspace without changing the saved pin",()=>{
    File.WriteAllText(loginPath,WorkspaceLogin("user-a","other-workspace"));
    var identity=IdentityReader.ReadSaved(profile.HomePath);
    Assert(identity.AccountId=="a" && identity.ActiveWorkspaceId=="other-workspace");
    new WindowsRuntime(new LocalStore(fixture)).ValidateIdentity(profile);
   });
   Test("A different user or unconfirmed workspace still blocks switching",()=>{
    foreach(var login in new[]{WorkspaceLogin("user-b","other-workspace"),WorkspaceLogin("user-a","wrong-workspace"),WorkspaceLogin("user-a","other-workspace","different@example.com")}){
     File.WriteAllText(loginPath,login);
     try{IdentityReader.ReadSaved(profile.HomePath);throw new Exception("Not blocked");}catch(AppFailure){}
    }
    File.WriteAllText(loginPath,Auth("a","person@example.com","a"));
   });
   Test("Recovery copy is verified and leaves original login unchanged",()=>{var local=new LocalStore(Path.Combine(fixture,"backup"));string before=File.ReadAllText(Path.Combine(profile.HomePath,"auth.json"));local.BackupLogin(profile);Assert(Directory.GetFiles(local.DirectoryPath,"auth.json",SearchOption.AllDirectories).Length==1);Assert(File.ReadAllText(Path.Combine(profile.HomePath,"auth.json"))==before);});
   Test("Removing a profile persists and preserves its data and the other profiles",()=>{
    var local=new LocalStore(Path.Combine(fixture,"remove"));
    var other=new ProfileDefinition{Id="other",Name="Other",RootPath=Path.Combine(fixture,"other")};
    var settings=new AppSettings{Profiles=new List<ProfileDefinition>{profile,other}};
    local.Save(settings);
    string login=File.ReadAllText(loginPath);
    string history=Path.Combine(profile.DesktopPath,"history-fixture");
    File.WriteAllText(history,"sample history");

    Assert(local.RemoveProfile(settings,profile));
    Assert(!local.RemoveProfile(settings,profile));
    Assert(settings.Profiles.Count==1 && settings.Profiles[0]==other);
    var reloaded=local.Load();
    Assert(reloaded.Profiles.Count==1 && reloaded.Profiles[0].Id==other.Id);
    Assert(File.ReadAllText(loginPath)==login && File.ReadAllText(history)=="sample history");
    Assert(local.RemoveProfile(settings,other) && local.Load().Profiles.Count==0);
   });
   Test("A failed removal save keeps the profile in the current list",()=>{
    var local=new LocalStore(Path.Combine(fixture,"remove-fails"));
    var settings=new AppSettings{Profiles=new List<ProfileDefinition>{profile}};
    local.Save(settings);
    Directory.CreateDirectory(Path.Combine(local.DirectoryPath,"settings.json.tmp"));
    try{local.RemoveProfile(settings,profile);throw new Exception("Save should fail");}
    catch(UnauthorizedAccessException){}
    catch(IOException){}
    Assert(settings.Profiles.Count==1 && settings.Profiles[0]==profile);
    Assert(local.Load().Profiles.Count==1);
   });
  }finally{string parent=Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory);if(Path.GetFullPath(fixture).StartsWith(parent,StringComparison.OrdinalIgnoreCase))Directory.Delete(fixture,true);}
  Console.WriteLine("Adapter failures: "+failures);return failures==0?0:1;
 }
}
