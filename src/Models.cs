using System;
using System.IO;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Text;
using System.Security.AccessControl;
using System.Security.Principal;
namespace AccountWindow {
 public sealed class AppFailure : Exception {public AppFailure(string message):base(message){}}
 public sealed class ProfileDefinition {
  public string Id {get;set;} public string Name {get;set;} public string RootPath {get;set;}
  public string ExpectedAccountId {get;set;} public string ExpectedEmail {get;set;}
  [ScriptIgnore] public string HomePath {get{return Path.Combine(RootPath,"codex");}}
  [ScriptIgnore] public string DesktopPath {get{return Path.Combine(RootPath,"desktop");}}
 }
 public sealed class AppSettings {
  public int Version {get;set;} public string NativeExecutable {get;set;} public string Language {get;set;}
  public List<ProfileDefinition> Profiles {get;set;}
  public AppSettings(){Version=1;Language="en";Profiles=new List<ProfileDefinition>();}
 }
 public sealed class SavedIdentity {public string AccountId;public string ActiveWorkspaceId;public string Email;public bool Present;
  public bool HasDifferentWorkspace {get{return Present&&!String.Equals(AccountId,ActiveWorkspaceId,StringComparison.Ordinal)&&!String.IsNullOrEmpty(ActiveWorkspaceId);}}
 }
 public sealed class PreparedWindow {public int ProcessId;public bool Created;public IntPtr Window;}
 public sealed class LocalStore {
  public readonly string DirectoryPath;
  public LocalStore(){DirectoryPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AccountWindow");}
  public LocalStore(string path){DirectoryPath=path;}
  public static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=8*1024*1024,RecursionLimit=50};}
  static void ValidateProfile(ProfileDefinition profile){if(profile==null||String.IsNullOrEmpty(profile.Id)||!System.Text.RegularExpressions.Regex.IsMatch(profile.Id,@"^[A-Za-z0-9_-]{1,64}$")||String.IsNullOrWhiteSpace(profile.Name)||String.IsNullOrEmpty(profile.RootPath)||!Path.IsPathRooted(profile.RootPath))throw new AppFailure("The profile configuration is invalid. No account data was changed.");}
  static void PrivateDirectory(string path){Directory.CreateDirectory(path);var acl=new DirectorySecurity();acl.SetAccessRuleProtection(true,false);var flags=InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit;acl.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User,FileSystemRights.FullControl,flags,PropagationFlags.None,AccessControlType.Allow));acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null),FileSystemRights.FullControl,flags,PropagationFlags.None,AccessControlType.Allow));Directory.SetAccessControl(path,acl);}
  public AppSettings Load(){string p=Path.Combine(DirectoryPath,"settings.json");if(!File.Exists(p))return new AppSettings();var settings=Json().Deserialize<AppSettings>(File.ReadAllText(p));if(settings==null||settings.Version!=1||settings.Profiles==null)throw new AppFailure("Unsupported settings format.");foreach(var profile in settings.Profiles)ValidateProfile(profile);return settings;}
  public void Save(AppSettings settings){Directory.CreateDirectory(DirectoryPath);string p=Path.Combine(DirectoryPath,"settings.json"),tmp=p+".tmp";File.WriteAllText(tmp,Json().Serialize(settings),new UTF8Encoding(false));if(File.Exists(p))File.Replace(tmp,p,p+".bak");else File.Move(tmp,p);}
  public bool RemoveProfile(AppSettings settings,ProfileDefinition profile){
   int index=settings.Profiles.IndexOf(profile);
   if(index<0)return false;
   settings.Profiles.RemoveAt(index);
   try{Save(settings);}
   catch{settings.Profiles.Insert(index,profile);throw;}
   return true;
  }
  public void Audit(string profileId,string stage,string code,int processId){try{Directory.CreateDirectory(DirectoryPath);string p=Path.Combine(DirectoryPath,"activity.jsonl");if(File.Exists(p)&&new FileInfo(p).Length>1024*1024)File.Move(p,p+"."+DateTime.UtcNow.Ticks+".old");File.AppendAllText(p,Json().Serialize(new{utc=DateTime.UtcNow.ToString("o"),profileId=profileId,stage=stage,code=code,processId=processId})+Environment.NewLine);}catch{}}
  public void BackupLogin(ProfileDefinition profile){
   ValidateProfile(profile);
   string source=Path.Combine(profile.HomePath,"auth.json");if(!File.Exists(source))return;
   string target=Path.Combine(DirectoryPath,"Backups",profile.Id,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));PrivateDirectory(target);
   byte[] original=File.ReadAllBytes(source);File.WriteAllBytes(Path.Combine(target,"auth.json"),original);
   using(var hash=System.Security.Cryptography.SHA256.Create()){
    string expected=BitConverter.ToString(hash.ComputeHash(original));string actual=BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(Path.Combine(target,"auth.json"))));if(expected!=actual)throw new IOException("Login recovery backup could not be verified.");
   }
   string config=Path.Combine(profile.HomePath,"config.toml");if(File.Exists(config))File.Copy(config,Path.Combine(target,"config.toml"));
  }
 }
}
