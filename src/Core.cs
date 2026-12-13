using System;
using System.Collections.Generic;
using System.IO;
namespace AccountWindow {
 public static class Policy {
  public static bool ActivationVerified(IntPtr target,IntPtr foreground,bool accepted){return accepted && target!=IntPtr.Zero && target==foreground;}
  public static bool RequiresRestore(bool visible,bool minimized){return visible&&minimized;}
  public static string Canonical(string path){return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);}
  public static bool MatchesProfile(string[] args,string desktop){
   string found=null;int count=0;
   for(int i=1;i<args.Length;i++){
    string arg=args[i];if(arg.StartsWith("--type=",StringComparison.OrdinalIgnoreCase)||arg=="--type")return false;
    if(arg.StartsWith("--user-data-dir=",StringComparison.OrdinalIgnoreCase)){found=arg.Substring(16);count++;}
    else if(arg.Equals("--user-data-dir",StringComparison.OrdinalIgnoreCase)){if(++i>=args.Length)return false;found=args[i];count++;}
   }
   try{return count==1 && Path.IsPathRooted(found) && String.Equals(Canonical(found),Canonical(desktop),StringComparison.OrdinalIgnoreCase);}catch{return false;}
  }
  public static bool SameNativeApp(string running,string selected){
   try{
    if(String.Equals(Canonical(running),Canonical(selected),StringComparison.OrdinalIgnoreCase))return true;
    string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"WindowsApps")+Path.DirectorySeparatorChar;
    string pattern=@"^OpenAI\.Codex_[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+_x64__2p2nqsd0c76g0\\app\\ChatGPT\.exe$";
    foreach(string path in new[]{running,selected}){
     string full=Canonical(path);
     if(!full.StartsWith(root,StringComparison.OrdinalIgnoreCase)||!System.Text.RegularExpressions.Regex.IsMatch(full.Substring(root.Length),pattern,System.Text.RegularExpressions.RegexOptions.IgnoreCase))return false;
    }
    return true;
   }catch{return false;}
  }
  public static int SelectProcess(int[] ids){return ids.Length>1?-1:ids.Length==1?ids[0]:0;}
  public static bool IdentityMatches(string expected,string actual){return !String.IsNullOrWhiteSpace(expected) && !String.IsNullOrWhiteSpace(actual) && String.Equals(expected,actual,StringComparison.Ordinal);}
  public static Dictionary<string,string> IsolatedEnvironment(IDictionary<string,string> inherited,string home,string desktop){
   var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   foreach(var pair in inherited){string k=pair.Key.ToUpperInvariant();if(k.StartsWith("CODEX_")||k.StartsWith("ELECTRON_")||k.StartsWith("OPENAI_")||k.StartsWith("OAI_")||k=="CHATGPT_ACCESS_TOKEN")continue;result[pair.Key]=pair.Value;}
   result["CODEX_HOME"]=home;result["CODEX_SQLITE_HOME"]=home;result["CODEX_ELECTRON_USER_DATA_PATH"]=desktop;return result;
  }
 }
}
