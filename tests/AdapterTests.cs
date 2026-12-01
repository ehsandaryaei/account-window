using System;
using System.IO;
using System.Collections.Generic;
using AccountWindow;
class AdapterTests {
 static int failures;static void Test(string name,Action action){try{action();Console.WriteLine("PASS "+name);}catch(Exception e){failures++;Console.WriteLine("FAIL "+name+": "+e.GetType().Name);}}
 static void Assert(bool value){if(!value)throw new Exception("Assertion failed");}
 static string fixture;
 static string Auth(string account,string email,string claim){
  string payload=Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(LocalStore.Json().Serialize(new Dictionary<string,object>{{"email",email},{"https://api.openai.com/auth",new Dictionary<string,object>{{"chatgpt_account_id",claim}}}}))).TrimEnd('=').Replace('+','-').Replace('/','_');
  return LocalStore.Json().Serialize(new{tokens=new{account_id=account,id_token="test."+payload+".fixture"}});
 }
 static int Main(){
  fixture=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixtures-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(fixture);
  try{
   var profile=new ProfileDefinition{Id="fixture",Name="Test",RootPath=Path.Combine(fixture,"profile"),ExpectedAccountId="a",ExpectedEmail="person@example.com"};Directory.CreateDirectory(profile.HomePath);Directory.CreateDirectory(profile.DesktopPath);
   Test("Windows command-line parsing preserves quoted spaces",()=>{var args=NativeWindows.Arguments("\"C:\\app\\ChatGPT.exe\" --user-data-dir=\"C:\\profile with spaces\\desktop\"");Assert(Policy.MatchesProfile(args,"C:\\profile with spaces\\desktop"));});
   Test("Native process launch uses separate home, database and desktop",()=>{var start=WindowsRuntime.StartInfo("C:\\app\\ChatGPT.exe",profile);Assert(!start.UseShellExecute);Assert(start.EnvironmentVariables["CODEX_HOME"]==profile.HomePath);Assert(start.EnvironmentVariables["CODEX_SQLITE_HOME"]==profile.HomePath);Assert(start.EnvironmentVariables["CODEX_ELECTRON_USER_DATA_PATH"]==profile.DesktopPath);Assert(Policy.MatchesProfile(NativeWindows.Arguments("\""+start.FileName+"\" "+start.Arguments),profile.DesktopPath));});
   Test("Missing saved login is a signed-out state",()=>Assert(!IdentityReader.ReadSaved(profile.HomePath).Present));
   File.WriteAllText(Path.Combine(profile.HomePath,"auth.json"),Auth("a","person@example.com","a"));
   Test("Saved identity is read without returning tokens",()=>{var identity=IdentityReader.ReadSaved(profile.HomePath);Assert(identity.AccountId=="a"&&identity.Email=="person@example.com");Assert(identity.GetType().GetField("tokens")==null);});
   Test("Pinned identity mismatch blocks before launching",()=>{profile.ExpectedAccountId="b";try{new WindowsRuntime(new LocalStore(fixture)).ValidateIdentity(profile);throw new Exception("Not blocked");}catch(AppFailure){}finally{profile.ExpectedAccountId="a";}});
   Test("History-location overrides are preserved and blocked",()=>{string config=Path.Combine(profile.HomePath,"config.toml");File.WriteAllText(config,"sqlite_home = \"C:/another-account\"\n");try{new WindowsRuntime(new LocalStore(fixture)).ValidateIdentity(profile);throw new Exception("Not blocked");}catch(AppFailure){Assert(File.ReadAllText(config).Contains("another-account"));}finally{File.Delete(config);}});
   Test("Mismatched token account fields are rejected",()=>{File.WriteAllText(Path.Combine(profile.HomePath,"auth.json"),Auth("a","person@example.com","b"));try{IdentityReader.ReadSaved(profile.HomePath);throw new Exception("Not blocked");}catch(AppFailure){}finally{File.WriteAllText(Path.Combine(profile.HomePath,"auth.json"),Auth("a","person@example.com","a"));}});
   Test("Settings persist profile references without auth tokens",()=>{var local=new LocalStore(Path.Combine(fixture,"settings"));var settings=new AppSettings();settings.Profiles.Add(profile);local.Save(settings);string text=File.ReadAllText(Path.Combine(local.DirectoryPath,"settings.json"));Assert(!text.Contains("id_token")&&!text.Contains("access_token")&&!text.Contains("refresh_token"));Assert(local.Load().Profiles[0].RootPath==profile.RootPath);local.Save(settings);Assert(File.Exists(Path.Combine(local.DirectoryPath,"settings.json.bak")));});
   Test("Recovery copy is verified and leaves original login unchanged",()=>{var local=new LocalStore(Path.Combine(fixture,"backup"));string before=File.ReadAllText(Path.Combine(profile.HomePath,"auth.json"));local.BackupLogin(profile);Assert(Directory.GetFiles(local.DirectoryPath,"auth.json",SearchOption.AllDirectories).Length==1);Assert(File.ReadAllText(Path.Combine(profile.HomePath,"auth.json"))==before);});
  }finally{string parent=Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory);if(Path.GetFullPath(fixture).StartsWith(parent,StringComparison.OrdinalIgnoreCase))Directory.Delete(fixture,true);}
  Console.WriteLine("Adapter failures: "+failures);return failures==0?0:1;
 }
}
