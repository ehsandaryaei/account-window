using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace AccountWindow {
 sealed class ArchivedChat {
  public readonly IDictionary<string,object> Data;
  public readonly string Title;
  public readonly string Transcript;

  public ArchivedChat(IDictionary<string,object> data) {
   Data=data;
   Title=Text(data,"title");
   if(String.IsNullOrWhiteSpace(Title))Title=null;
   var mapping=Get(data,"mapping") as IDictionary<string,object>;
   var messages=new List<IDictionary<string,object>>();
   if(mapping!=null){
    object node;
    string key=Text(data,"current_node");
    if(key!=null&&mapping.ContainsKey(key)){
     var seen=new HashSet<string>();
     while(key!=null&&seen.Add(key)&&mapping.TryGetValue(key,out node)){
      var item=node as IDictionary<string,object>;
      messages.Add(Get(item,"message") as IDictionary<string,object>);
      key=Text(item,"parent");
     }
     messages.Reverse();
    }else{
     messages.AddRange(mapping.Values.Select(item=>Get(item as IDictionary<string,object>,"message") as IDictionary<string,object>));
    }
   }
   var transcript=new StringBuilder();
   foreach(var message in messages){
    string role=Text(Get(message,"author") as IDictionary<string,object>,"role");
    if(role!="user"&&role!="assistant")continue;
    var content=Get(message,"content") as IDictionary<string,object>;
    var parts=Get(content,"parts") as IEnumerable<object>;
    string body=parts==null?Text(content,"text"):String.Join("\n",parts.OfType<string>());
    if(!String.IsNullOrWhiteSpace(body))transcript.Append(role=="user"?"User":"ChatGPT").AppendLine().AppendLine(body).AppendLine();
   }
   Transcript=transcript.ToString();
  }

  static object Get(IDictionary<string,object> data,string key){
   object value;
   return data!=null&&data.TryGetValue(key,out value)?value:null;
  }
  static string Text(IDictionary<string,object> data,string key){return Get(data,key) as string;}
 }

 static class ChatArchive {
  const int MaxFileBytes=128*1024*1024;
  const long MaxArchiveBytes=256L*1024*1024;
  static readonly Regex ConversationFile=new Regex(@"\Aconversations(?:[-_][0-9]+)?\.json\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  static JavaScriptSerializer Serializer(){return new JavaScriptSerializer{MaxJsonLength=MaxFileBytes,RecursionLimit=160};}

  public static List<ArchivedChat> Read(string path) {
   var chats=new List<ArchivedChat>();
   var serializer=Serializer();
   using(var archive=ZipFile.OpenRead(path)){
    var files=archive.Entries.Where(entry=>ConversationFile.IsMatch(entry.Name)).ToList();
    if(files.Any(entry=>entry.Length>MaxFileBytes)||files.Sum(entry=>entry.Length)>MaxArchiveBytes)
     throw new InvalidDataException("ArchiveTooLarge");
    var ids=new HashSet<string>(StringComparer.Ordinal);
    foreach(var entry in files){
     using(var stream=entry.Open())
     using(var buffer=new MemoryStream()){
      var chunk=new byte[65536];
      int count;
      while((count=stream.Read(chunk,0,chunk.Length))>0){
       if(buffer.Length+count>entry.Length)throw new InvalidDataException("InvalidArchive");
       buffer.Write(chunk,0,count);
      }
      if(buffer.Length!=entry.Length)throw new InvalidDataException("InvalidArchive");
      buffer.Position=0;
      using(var reader=new StreamReader(buffer,new UTF8Encoding(false,true))){
       var items=serializer.DeserializeObject(reader.ReadToEnd()) as object[];
       if(items==null)throw new InvalidDataException("InvalidArchive");
       foreach(var item in items){
        var data=item as IDictionary<string,object>;
        if(data==null||!data.ContainsKey("mapping"))throw new InvalidDataException("InvalidArchive");
        object id;
        if(data.TryGetValue("id",out id)&&id is string&&!String.IsNullOrEmpty((string)id)&&!ids.Add((string)id))continue;
        chats.Add(new ArchivedChat(data));
       }
      }
     }
    }
   }
   if(chats.Count==0)throw new InvalidDataException("NoConversations");
   return chats;
  }

  public static void Save(string path,IEnumerable<ArchivedChat> chats){
   string temporary=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)),Guid.NewGuid().ToString("N")+".tmp");
   try{
    var serializer=Serializer();
    using(var writer=new StreamWriter(new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None),new UTF8Encoding(false))){
     writer.Write('[');
     bool first=true;
     foreach(var chat in chats){
      if(!first)writer.Write(',');
      writer.Write(serializer.Serialize(chat.Data));
      first=false;
     }
     writer.Write(']');
    }
    if(File.Exists(path))File.Replace(temporary,path,null);else File.Move(temporary,path);
   }finally{
    if(File.Exists(temporary))File.Delete(temporary);
   }
  }
 }
}
