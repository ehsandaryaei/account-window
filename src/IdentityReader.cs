using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
namespace AccountWindow {
 public static class IdentityReader {
  const string AuthClaim="https://api.openai.com/auth";
  const string ProfileClaim="https://api.openai.com/profile";
  internal static Dictionary<string,object> Map(object value){return value as Dictionary<string,object> ?? new Dictionary<string,object>();}
  internal static string Text(Dictionary<string,object> map,string key){object v;return map.TryGetValue(key,out v)?v as string:null;}
  static Dictionary<string,object> Claim(Dictionary<string,object> claims,string key){
   object value;
   return claims.TryGetValue(key,out value)?Map(value):new Dictionary<string,object>();
  }
  static Dictionary<string,object> ReadClaims(string token){
   if(String.IsNullOrEmpty(token))return new Dictionary<string,object>();
   string[] parts=token.Split('.');
   if(parts.Length!=3)throw new AppFailure("Unexpected saved identity format.");
   string body=parts[1].Replace('-','+').Replace('_','/');
   body=body.PadRight((body.Length+3)/4*4,'=');
   return Map(LocalStore.Json().DeserializeObject(Encoding.UTF8.GetString(Convert.FromBase64String(body))));
  }
  public static SavedIdentity ReadSaved(string home){
   string path=Path.Combine(home,"auth.json");if(!File.Exists(path))return new SavedIdentity();
   if(new FileInfo(path).Length>1024*1024)throw new AppFailure("Unexpected login file format.");
   var json=LocalStore.Json();var root=Map(json.DeserializeObject(File.ReadAllText(path)));object value;
   var tokens=root.TryGetValue("tokens",out value)?Map(value):new Dictionary<string,object>();
   string workspace=Text(tokens,"account_id");
   var identity=ReadClaims(Text(tokens,"id_token"));
   var identityAuth=Claim(identity,AuthClaim);
   string account=Text(identityAuth,"chatgpt_account_id");
   string email=Text(identity,"email");
   if(!String.IsNullOrEmpty(account)&&!String.Equals(workspace,account,StringComparison.Ordinal)){
    // The native client can select a different workspace for the same login.
    // Keep the original account pin, and require the access token to bind that user to the selected workspace.
    var access=ReadClaims(Text(tokens,"access_token"));
    var accessAuth=Claim(access,AuthClaim);
    string accessEmail=Text(Claim(access,ProfileClaim),"email");
    bool sameUser=Policy.IdentityMatches(Text(identity,"sub"),Text(access,"sub"))
      &&Policy.IdentityMatches(Text(identityAuth,"user_id"),Text(accessAuth,"user_id"))
      &&!String.IsNullOrEmpty(email)&&String.Equals(email,accessEmail,StringComparison.OrdinalIgnoreCase);
    if(!sameUser||!Policy.IdentityMatches(workspace,Text(accessAuth,"chatgpt_account_id")))
     throw new AppFailure("Saved identity fields disagree. Check this account's sign-in in the native app.");
   }
   return new SavedIdentity{AccountId=account??workspace,ActiveWorkspaceId=workspace,Email=email,Present=!String.IsNullOrEmpty(workspace)};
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
     Send(p,new{id=1,method="initialize",@params=new{clientInfo=new{name="account_window_identity_check",version="0.1.1"},capabilities=new{}}});Response(p,1);
     Send(p,new{method="initialized",@params=new{}});Send(p,new{id=2,method="account/read",@params=new{refreshToken=false}});
     var response=Response(p,2);object v;if(response.ContainsKey("error"))throw new AppFailure("The native identity check was not available. Open this account to finish signing in.");
     var result=response.TryGetValue("result",out v)?Map(v):new Dictionary<string,object>();var account=result.TryGetValue("account",out v)?Map(v):new Dictionary<string,object>();
     string email=Text(account,"email");return new SavedIdentity{Email=email,Present=!String.IsNullOrEmpty(email),AccountId=ReadSaved(profile.HomePath).AccountId};
    }finally{try{p.StandardInput.Close();if(!p.WaitForExit(1000))p.Kill();}catch{}}
   }
  }
 }
}
