using System;
using System.Collections.Generic;
using AccountWindow;
class CoreTests {
 static int failures;
 static void Test(string name, Action test) { try {test(); Console.WriteLine("PASS "+name);} catch(Exception e){failures++;Console.WriteLine("FAIL "+name+": "+e.Message);} }
 static void Eq(object actual,object expected) {if(!Object.Equals(actual,expected))throw new Exception("Expected "+expected+", got "+actual);}
 static int Main() {
  Test("Denied foreground activation is never success",()=>Eq(Policy.ActivationVerified(new IntPtr(10),new IntPtr(10),false),false));
  Test("A different foreground window is never success",()=>Eq(Policy.ActivationVerified(new IntPtr(10),new IntPtr(11),true),false));
  Test("A zero window is never success",()=>Eq(Policy.ActivationVerified(IntPtr.Zero,IntPtr.Zero,true),false));
  Test("Accepted activation with matching foreground succeeds",()=>Eq(Policy.ActivationVerified(new IntPtr(10),new IntPtr(10),true),true));
  Test("Hidden tray windows must not be restored directly by Windows",()=>Eq(Policy.RequiresRestore(false,false),false));
  Test("Even hidden iconic windows must reopen through the native app",()=>Eq(Policy.RequiresRestore(false,true),false));
  Test("Minimized windows must be restored",()=>Eq(Policy.RequiresRestore(true,true),true));
  Test("Visible normal windows need no restore",()=>Eq(Policy.RequiresRestore(true,false),false));
  Test("Exact quoted profile path matches",()=>Eq(Policy.MatchesProfile(new[]{"app.exe","--user-data-dir=C:\\profiles\\account one\\desktop"},"C:\\profiles\\account one\\desktop"),true));
  Test("A profile path prefix cannot select another account",()=>Eq(Policy.MatchesProfile(new[]{"app.exe","--user-data-dir=C:\\profiles\\one-extra\\desktop"},"C:\\profiles\\one\\desktop"),false));
  Test("Separated argument syntax matches",()=>Eq(Policy.MatchesProfile(new[]{"app.exe","--user-data-dir","C:\\profiles\\one\\desktop"},"C:\\profiles\\one\\desktop"),true));
  Test("Renderer process cannot be a profile main process",()=>Eq(Policy.MatchesProfile(new[]{"app.exe","--type=renderer","--user-data-dir=C:\\profiles\\one\\desktop"},"C:\\profiles\\one\\desktop"),false));
  Test("Multiple profile arguments are rejected",()=>Eq(Policy.MatchesProfile(new[]{"app.exe","--user-data-dir=C:\\a","--user-data-dir=C:\\b"},"C:\\b"),false));
  Test("Duplicate matching main processes block activation",()=>Eq(Policy.SelectProcess(new[]{5,6}),-1));
  Test("One existing process is reused",()=>Eq(Policy.SelectProcess(new[]{5}),5));
  Test("No process requests a new window",()=>Eq(Policy.SelectProcess(new int[0]),0));
  Test("Pinned account mismatch is rejected",()=>Eq(Policy.IdentityMatches("account-a","account-b"),false));
  Test("Pinned account requires a known current identity",()=>Eq(Policy.IdentityMatches("account-a",null),false));
  Test("Matching pinned identity is accepted",()=>Eq(Policy.IdentityMatches("account-a","account-a"),true));
  Test("Inherited account and runtime credentials are stripped",()=>{
    var env=Policy.IsolatedEnvironment(new Dictionary<string,string>{{"PATH","normal"},{"CODEX_ACCESS_TOKEN","secret"},{"ELECTRON_RUN_AS_NODE","1"},{"OPENAI_API_KEY","secret"},{"OPENAI_ACCESS_TOKEN","secret"}},"C:\\private\\codex","C:\\private\\desktop");
    Eq(env.ContainsKey("CODEX_ACCESS_TOKEN"),false);Eq(env.ContainsKey("OPENAI_API_KEY"),false);Eq(env.ContainsKey("OPENAI_ACCESS_TOKEN"),false);Eq(env.ContainsKey("ELECTRON_RUN_AS_NODE"),false);Eq(env["CODEX_HOME"],"C:\\private\\codex");Eq(env["CODEX_SQLITE_HOME"],"C:\\private\\codex");Eq(env["CODEX_ELECTRON_USER_DATA_PATH"],"C:\\private\\desktop");Eq(env["PATH"],"normal");
  });
  Test("Updates reuse only the same Windows package family",()=>{
   string root=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"WindowsApps");
   string old=System.IO.Path.Combine(root,@"OpenAI.Codex_26.1201.5006.0_x64__2p2nqsd0c76g0\app\ChatGPT.exe");
   string current=System.IO.Path.Combine(root,@"OpenAI.Codex_26.1209.5187.0_x64__2p2nqsd0c76g0\app\ChatGPT.exe");
   Eq(Policy.SameNativeApp(old,current),true);
   Eq(Policy.SameNativeApp(old,old),true);
   Eq(Policy.SameNativeApp(@"C:\untrusted\ChatGPT.exe",current),false);
   Eq(Policy.SameNativeApp(old.Replace("2p2nqsd0c76g0","otherpublisher"),current),false);
   Eq(Policy.SameNativeApp(old.Replace("WindowsApps", "WindowsApps-copy"),current),false);
  });
  Console.WriteLine("Failures: "+failures);return failures==0?0:1;
 }
}
