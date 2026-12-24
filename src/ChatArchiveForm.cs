using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AccountWindow {
 sealed class ChatArchiveForm : Form {
  const string ExportHelp="https://help.openai.com/en/articles/7260999-exporting-your-chatgpt-history-and-data";
  readonly bool persian;
  readonly TextBox search,preview;
  readonly ListView list;
  readonly Label count,status;
  readonly Button open,selectAll,clear,save;
  readonly HashSet<ArchivedChat> selected=new HashSet<ArchivedChat>();
  List<ArchivedChat> chats=new List<ArchivedChat>();
  bool busy,updating;
  string T(string en,string fa){return persian?fa:en;}

  public ChatArchiveForm(bool persian){
   this.persian=persian;
   Text=T("Chat archive","آرشیو چت‌ها");
   Font=new Font("Segoe UI",10);
   MinimumSize=new Size(650,460);
   ClientSize=new Size(880,560);
   StartPosition=FormStartPosition.CenterParent;
   RightToLeft=persian?RightToLeft.Yes:RightToLeft.No;
   FormClosing+=(s,e)=>{if(busy&&e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};

   var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(14),ColumnCount=1,RowCount=6};
   layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   for(int row=0;row<6;row++)layout.RowStyles.Add(row==3?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.AutoSize));
   Controls.Add(layout);
   var fileActions=Actions(layout,0);
   open=Action(fileActions,T("Open ChatGPT ZIP…","باز کردن ZIP چت‌جی‌پی‌تی…"),async (s,e)=>await OpenArchive());
   Action(fileActions,T("Export guide","راهنمای دریافت خروجی"),(s,e)=>{
    try{Process.Start(new ProcessStartInfo(ExportHelp){UseShellExecute=true});}
    catch(Win32Exception){status.Text=T("Could not open the browser.","مرورگر باز نشد.");}
   });
   layout.Controls.Add(new Label{AutoSize=true,Text=T("Open a ChatGPT export, then choose which chats to save.","خروجی ChatGPT را باز کن و چت‌های موردنیاز را انتخاب کن."),Margin=new Padding(3,4,3,7)},0,1);
   var filters=Actions(layout,2);
   filters.Controls.Add(new Label{AutoSize=true,Text=T("Search chats","جست‌وجوی چت‌ها"),Margin=new Padding(3,7,3,0)});
   search=new TextBox{Width=280,AccessibleName=T("Search chats","جست‌وجوی چت‌ها")};
   search.TextChanged+=(s,e)=>RenderList();
   filters.Controls.Add(search);

   var split=new SplitContainer{Dock=DockStyle.Fill,Width=800,SplitterDistance=270,FixedPanel=FixedPanel.Panel1,RightToLeft=RightToLeft.No};
   list=new ListView{Dock=DockStyle.Fill,View=View.List,CheckBoxes=true,MultiSelect=false,HideSelection=false,AccessibleName=T("Conversations","گفت‌وگوها")};
   list.ItemChecked+=(s,e)=>{
    if(updating)return;
    var chat=(ArchivedChat)e.Item.Tag;
    if(e.Item.Checked)selected.Add(chat);else selected.Remove(chat);
    UpdateControls();
   };
   list.SelectedIndexChanged+=(s,e)=>ShowPreview();
   preview=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,MaxLength=0,AccessibleName=T("Conversation preview","پیش‌نمایش گفت‌وگو")};
   split.Panel1.Controls.Add(list);
   split.Panel2.Controls.Add(preview);
   layout.Controls.Add(split,0,3);

   var selectionActions=Actions(layout,4);
   selectAll=Action(selectionActions,T("Select shown","انتخاب موارد نمایش‌داده‌شده"),(s,e)=>{
    foreach(ListViewItem item in list.Items)selected.Add((ArchivedChat)item.Tag);
    RenderList();
   });
   clear=Action(selectionActions,T("Clear selection","پاک کردن انتخاب"),(s,e)=>{selected.Clear();RenderList();});
   save=Action(selectionActions,T("Save selected chats…","ذخیرهٔ چت‌های انتخابی…"),async (s,e)=>await SaveSelection());
   count=new Label{AutoSize=true,Margin=new Padding(3,8,3,0)};
   selectionActions.Controls.Add(count);
   status=new Label{AutoSize=true,Margin=new Padding(3,4,3,0)};
   layout.Controls.Add(status,0,5);
   RenderList();
  }

  FlowLayoutPanel Actions(TableLayoutPanel layout,int row){
   var bar=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,FlowDirection=persian?FlowDirection.RightToLeft:FlowDirection.LeftToRight};
   layout.Controls.Add(bar,0,row);
   return bar;
  }

  static Button Action(FlowLayoutPanel row,string text,EventHandler click){
   var button=new Button{Text=text,AutoSize=true,Height=30};
   button.Click+=click;
   row.Controls.Add(button);
   return button;
  }

  void RenderList(){
   var previous=list.SelectedItems.Count==0?null:list.SelectedItems[0].Tag;
   string query=search.Text.Trim();
   updating=true;
   list.BeginUpdate();
   try{
    list.Items.Clear();
    foreach(var chat in chats){
     string title=chat.Title??T("Untitled chat","چت بدون عنوان");
     if(query.Length>0&&title.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0&&
        chat.Transcript.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0)continue;
     var item=new ListViewItem(title){Tag=chat,Checked=selected.Contains(chat)};
     list.Items.Add(item);
     if(previous==chat)item.Selected=true;
    }
    if(list.SelectedItems.Count==0&&list.Items.Count>0)list.Items[0].Selected=true;
   }finally{
    list.EndUpdate();
    updating=false;
   }
   ShowPreview();
   UpdateControls();
  }

  void ShowPreview(){
   if(updating)return;
   var chat=list.SelectedItems.Count==0?null:(ArchivedChat)list.SelectedItems[0].Tag;
   if(chat==null){preview.Clear();return;}
   const int limit=200000;
   string transcript=chat.Transcript;
   if(transcript.Length>limit)
    transcript=transcript.Substring(0,limit)+"\r\n… "+T("Preview shortened","پیش‌نمایش کوتاه شده است");
   preview.Text=String.IsNullOrWhiteSpace(transcript)?T("This chat has no text to preview.","این چت متن قابل‌نمایش ندارد."):transcript.Replace("\r\n","\n").Replace("\n","\r\n");
   preview.SelectionStart=0;
   preview.ScrollToCaret();
  }

  void UpdateControls(){
   open.Enabled=!busy;
   search.Enabled=!busy&&chats.Count>0;
   list.Enabled=!busy;
   selectAll.Enabled=!busy&&list.Items.Count>0;
   clear.Enabled=save.Enabled=!busy&&selected.Count>0;
   count.Text=T(selected.Count+" selected from "+chats.Count,selected.Count+" انتخاب از "+chats.Count+" چت");
  }

  async Task OpenArchive(){
   using(var picker=new OpenFileDialog{Filter="ChatGPT export (*.zip)|*.zip",CheckFileExists=true}){
    if(picker.ShowDialog(this)!=DialogResult.OK)return;
    string path=picker.FileName;
    busy=true;
    UpdateControls();
    status.Text=T("Reading the archive…","در حال خواندن آرشیو…");
    try{
     chats=await Task.Run(()=>ChatArchive.Read(path));
     selected.Clear();
     search.Clear();
     RenderList();
     status.Text="";
    }catch(Exception error){
     if(!(error is IOException||error is InvalidDataException||error is UnauthorizedAccessException||error is ArgumentException||error is InvalidOperationException||error is NotSupportedException))throw;
     if(error.Message=="ArchiveTooLarge")status.Text=T("This archive is too large to open.","حجم آرشیو برای باز کردن زیاد است.");
     else if(error.Message=="NoConversations")status.Text=T("No conversation files found in this ZIP.","در این ZIP فایل گفت‌وگو پیدا نشد.");
     else status.Text=T("Could not read the ChatGPT export.","خواندن خروجی ChatGPT ممکن نشد.");
    }finally{busy=false;UpdateControls();}
   }
  }

  async Task SaveSelection(){
   using(var picker=new SaveFileDialog{Filter="Conversation JSON (*.json)|*.json",DefaultExt="json",FileName="conversations.json",OverwritePrompt=true}){
    if(picker.ShowDialog(this)!=DialogResult.OK)return;
    string path=picker.FileName;
    if(!String.Equals(Path.GetExtension(path),".json",StringComparison.OrdinalIgnoreCase)){
     status.Text=T("Choose a .json filename.","نام فایل باید پسوند ‎.json داشته باشد.");
     return;
    }
    var chosen=chats.Where(selected.Contains).ToArray();
    busy=true;
    UpdateControls();
    status.Text=T("Saving selected chats…","در حال ذخیرهٔ چت‌ها…");
    try{
     await Task.Run(()=>ChatArchive.Save(path,chosen));
     status.Text=T("Saved. Attach the JSON to a new chat in the destination account.","ذخیره شد. فایل JSON را به یک چت جدید در حساب مقصد پیوست کن.");
    }catch(Exception error){
     if(!(error is IOException||error is UnauthorizedAccessException||error is InvalidOperationException||error is ArgumentException))throw;
     status.Text=T("Could not save the selected chats.","ذخیرهٔ چت‌های انتخابی ممکن نشد.");
    }finally{busy=false;UpdateControls();}
   }
  }
 }
}
