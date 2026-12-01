using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
namespace AccountWindow {
 public static class IdentityReader {
  internal static Dictionary<string,object> Map(object value){return value as Dictionary<string,object> ?? new Dictionary<string,object>();}
  internal static string Text(Dictionary<string,object> map,string key){object v;return map.TryGetValue(key,out v)?v as string:null;}
  public static SavedIdentity ReadSaved(string home){
   string path=Path.Combine(home,"auth.json");if(!File.Exists(path))return new SavedIdentity();
   if(new FileInfo(path).Length>1024*1024)throw new AppFailure("Unexpected login file format.");
   var json=LocalStore.Json();var root=Map(json.DeserializeObject(File.ReadAllText(path)));object value;
   var tokens=root.TryGetValue("tokens",out value)?Map(value):new Dictionary<string,object>();
   string account=Text(tokens,"account_id"),email=null,idToken=Text(tokens,"id_token");
   if(!String.IsNullOrEmpty(idToken)){
    string[] parts=idToken.Split('.');if(parts.Length!=3)throw new AppFailure("Unexpected saved identity format.");
    string body=parts[1].Replace('-','+').Replace('_','/');body=body.PadRight((body.Length+3)/4*4,'=');
    var claims=Map(json.DeserializeObject(Encoding.UTF8.GetString(Convert.FromBase64String(body))));email=Text(claims,"email");
    if(claims.TryGetValue("https://api.openai.com/auth",out value)){
     string claimed=Text(Map(value),"chatgpt_account_id");if(!String.IsNullOrEmpty(claimed)&&!String.Equals(account,claimed,StringComparison.Ordinal))throw new AppFailure("Saved identity fields disagree.");
    }
   }
   return new SavedIdentity{AccountId=account,Email=email,Present=!String.IsNullOrEmpty(account)};
  }
  static Dictionary<string,object> Response(Process p,int id){
   DateTime end=DateTime.UtcNow.AddSeconds(15);
   while(DateTime.UtcNow<end){
    var line=p.StandardOutput.ReadLineAsync();if(!line.Wait(Math.Max(1,(int)(end-DateTime.UtcNow).TotalMilliseconds)))throw new TimeoutException("The identity check timed out.");
    if(line.Result==null)throw new AppFailure("The native identity service stopped.");
    var map=Map(LocalStore.Json().DeserializeObject(line.Result));object value;if(map.TryGetValue("id",out value)&&Convert.ToString(value)==id.ToString())return map;
   }throw new TimeoutException("The identity check timed out.");
  }
  static void Send(Process p,object message){p.StandardInput.WriteLine(LocalStore.Json().Serialize(message));p.StandardInput.Flush();}
  public static SavedIdentity ReadBackend(string executable,ProfileDefinition profile){
   var info=WindowsRuntime.StartInfo(Path.Combine(Path.GetDirectoryName(executable),"resources","codex.exe"),profile);
   info.Arguments="app-server";info.CreateNoWindow=true;info.RedirectStandardInput=true;info.RedirectStandardOutput=true;info.RedirectStandardError=true;
   using(var p=Process.Start(info)){
    p.ErrorDataReceived+=(s,e)=>{};p.BeginErrorReadLine();
    try{
     Send(p,new{id=1,method="initialize",@params=new{clientInfo=new{name="account_window_identity_check",version="0.1.0"},capabilities=new{}}});Response(p,1);
     Send(p,new{method="initialized",@params=new{}});Send(p,new{id=2,method="account/read",@params=new{refreshToken=false}});
     var response=Response(p,2);object v;if(response.ContainsKey("error"))throw new AppFailure("The native identity check was not available. Open this account to finish signing in.");
     var result=response.TryGetValue("result",out v)?Map(v):new Dictionary<string,object>();var account=result.TryGetValue("account",out v)?Map(v):new Dictionary<string,object>();
     string email=Text(account,"email");return new SavedIdentity{Email=email,Present=!String.IsNullOrEmpty(email),AccountId=ReadSaved(profile.HomePath).AccountId};
    }finally{try{p.StandardInput.Close();if(!p.WaitForExit(1000))p.Kill();}catch{}}
   }
  }
 }
}
