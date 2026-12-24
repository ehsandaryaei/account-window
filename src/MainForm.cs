using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Diagnostics;
using System.ComponentModel;
using System.Net;

namespace AccountWindow {
 public sealed class MainForm : Form {
  static readonly Color Canvas=Color.FromArgb(12,17,24),Surface=Color.FromArgb(23,32,43),Ink=Color.FromArgb(236,242,248),Muted=Color.FromArgb(148,165,184),Mint=Color.FromArgb(103,222,184);
  static readonly Color Raised=Color.FromArgb(33,46,61),Hover=Color.FromArgb(46,63,82),Outline=Color.FromArgb(60,77,96),Danger=Color.FromArgb(255,176,158);
  sealed class DarkMenuColors : ProfessionalColorTable {
   public DarkMenuColors(){UseSystemColors=false;}
   public override Color ToolStripDropDownBackground{get{return Raised;}}
   public override Color MenuBorder{get{return Outline;}}
   public override Color MenuItemSelected{get{return Hover;}}
   public override Color MenuItemBorder{get{return Hover;}}
  }
  static readonly ToolStripProfessionalRenderer MenuRenderer=new ToolStripProfessionalRenderer(new DarkMenuColors()){RoundedEdges=false};
  readonly LocalStore store;readonly AppSettings settings;readonly WindowsRuntime runtime;readonly bool demo;
  FlowLayoutPanel cards;Label headline,subtitle,notice,counter;Button add,import,refresh,choose,diagnostics;ComboBox language;
  bool busy;string lastSelected;NotifyIcon tray;System.Windows.Forms.Timer monitor;readonly Dictionary<string,int> processes=new Dictionary<string,int>();
  FlowLayoutPanel updateBar;Label updateText;Button downloadUpdate,updateNotes;
  ReleaseUpdate availableUpdate;
  bool checkingUpdates,manualUpdateCheck,updateCheckFailed;
  bool Persian {get{return settings.Language=="fa";}}
  string T(string english,string persian){return Persian?persian:english;}
  public MainForm(LocalStore local,AppSettings config,bool isDemo){
   store=local;settings=config;demo=isDemo;runtime=new WindowsRuntime(local);
   Text="AccountWindow"+(demo?" · Demo":"");BackColor=Canvas;ForeColor=Ink;Font=new Font("Segoe UI",17,FontStyle.Regular,GraphicsUnit.Pixel);AutoScaleMode=AutoScaleMode.None;MinimumSize=new Size(650,460);ClientSize=new Size(960,640);StartPosition=FormStartPosition.CenterScreen;
   Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);Build();
   Shown+=(s,e)=>{var area=Screen.FromControl(this).WorkingArea;Size=new Size(Math.Min(Width,area.Width-40),Math.Min(Height,area.Height-40));Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);RenderProfiles();};
   if(!demo)Shown+=(s,e)=>CheckUpdates(false);
   FormClosed+=(s,e)=>{if(tray!=null)tray.Dispose();if(monitor!=null)monitor.Dispose();};
   monitor=new System.Windows.Forms.Timer{Interval=2500};monitor.Tick+=(s,e)=>UpdateCounter();monitor.Start();
   if(!demo){tray=new NotifyIcon{Icon=Icon,Text="AccountWindow",Visible=true};UpdateTray();tray.DoubleClick+=(s,e)=>Reveal();}
  }
  void UpdateTray(){if(tray==null)return;var menu=DarkMenu();MenuItem(menu,T("Open AccountWindow","بازکردن AccountWindow"),(s,e)=>Reveal());foreach(var profile in settings.Profiles){var p=profile;MenuItem(menu,p.Name,(s,e)=>{Reveal();Switch(p);});}MenuItem(menu,T("Exit","خروج"),(s,e)=>Close());var old=tray.ContextMenuStrip;tray.ContextMenuStrip=menu;if(old!=null)old.Dispose();}
  public void Reveal(){Show();if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;Activate();}
  Button Button(string text,bool primary=false){var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=primary?Mint:Surface,ForeColor=primary?Canvas:Ink,Height=36,AutoSize=true,Padding=new Padding(12,2,12,2),Cursor=Cursors.Hand,UseVisualStyleBackColor=false};b.FlatAppearance.BorderSize=0;return b;}
  ContextMenuStrip DarkMenu(){
   return new ContextMenuStrip{Renderer=MenuRenderer,BackColor=Raised,ForeColor=Ink,Font=Font,ShowImageMargin=false,ShowCheckMargin=false,
    RightToLeft=Persian?RightToLeft.Yes:RightToLeft.No,Padding=new Padding(4)};
  }
  static void MenuItem(ContextMenuStrip menu,string text,EventHandler click,bool destructive=false){
   var item=new ToolStripMenuItem(text){ForeColor=destructive?Danger:Ink,Padding=new Padding(12,7,12,7)};
   item.Click+=click;menu.Items.Add(item);
  }
  static void AttachMenu(Button anchor,ContextMenuStrip menu,bool rightEdge){
   anchor.ContextMenuStrip=menu;
   anchor.Click+=(s,e)=>menu.Show(anchor,new Point(rightEdge?anchor.Width:0,anchor.Height+4),
    rightEdge?ToolStripDropDownDirection.BelowLeft:ToolStripDropDownDirection.BelowRight);
   anchor.Disposed+=(s,e)=>menu.Dispose();
  }
  Button AccountOptions(){
   var button=Button("");button.AutoSize=false;button.Padding=Padding.Empty;button.BackColor=Raised;
   button.FlatAppearance.MouseOverBackColor=Hover;button.FlatAppearance.MouseDownBackColor=Outline;
   button.AccessibleName=T("Account options","گزینه‌های اکانت");
   button.Paint+=(s,e)=>{
    e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
    using(var brush=new SolidBrush(button.Enabled?Ink:Muted)){
     for(int dot=-1;dot<=1;dot++)e.Graphics.FillEllipse(brush,button.Width/2f+dot*6-1.6f,button.Height/2f-1.6f,3.2f,3.2f);
    }
   };
   return button;
  }
  Label Label(string text,Font font,Color color){return new Label{Text=text,Font=font,ForeColor=color,AutoSize=false,AutoEllipsis=true};}
  void Build(){
   var shell=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(28,20,28,18),ColumnCount=1,RowCount=6,BackColor=Canvas};
   shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,90));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,82));shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,72));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,24));Controls.Add(shell);
   var header=new Panel{Dock=DockStyle.Fill};shell.Controls.Add(header,0,0);
   var logo=Label("AW",new Font("Segoe UI",24,FontStyle.Bold,GraphicsUnit.Pixel),Mint);logo.BackColor=Surface;logo.TextAlign=ContentAlignment.MiddleCenter;logo.SetBounds(0,6,56,56);header.Controls.Add(logo);
   headline=Label("AccountWindow",new Font("Segoe UI Semibold",29,FontStyle.Regular,GraphicsUnit.Pixel),Ink);headline.SetBounds(72,0,440,40);header.Controls.Add(headline);
   subtitle=Label(T("Your accounts. Their own windows.","هر اکانت، پنجرهٔ خودش."),new Font("Segoe UI",16,FontStyle.Regular,GraphicsUnit.Pixel),Muted);subtitle.SetBounds(74,44,520,26);header.Controls.Add(subtitle);
   counter=Label("",new Font("Segoe UI",14,FontStyle.Regular,GraphicsUnit.Pixel),Mint);counter.TextAlign=ContentAlignment.MiddleRight;counter.Anchor=AnchorStyles.Top|AnchorStyles.Right;counter.SetBounds(650,15,230,30);header.Controls.Add(counter);header.Resize+=(s,e)=>counter.Left=Math.Max(0,header.Width-counter.Width);
   var tools=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,AutoScroll=false,Padding=new Padding(0,2,0,2)};shell.Controls.Add(tools,0,1);
   add=Button(T("+ Add account","+ افزودن اکانت"),true);add.Click+=(s,e)=>AddAccount();tools.Controls.Add(add);
   import=Button(T("Import existing","افزودن پروفایل‌های موجود"));import.Click+=(s,e)=>Import();tools.Controls.Add(import);
   refresh=Button(T("Refresh","تازه‌سازی"));refresh.Click+=(s,e)=>RenderProfiles();tools.Controls.Add(refresh);
   choose=Button(T("Tools ▾","ابزارها ▾"));var options=DarkMenu();
   MenuItem(options,T("Choose native app…","انتخاب برنامهٔ اصلی…"),(s,e)=>ChooseExecutable());
   MenuItem(options,T("Export diagnostics","ذخیرهٔ گزارش بررسی"),(s,e)=>ExportDiagnostics());
   MenuItem(options,T("Chat archive…","آرشیو چت‌ها…"),(s,e)=>{using(var dialog=new ChatArchiveForm(Persian))dialog.ShowDialog(this);});
   if(!demo)MenuItem(options,T("Check for updates","بررسی به‌روزرسانی"),(s,e)=>CheckUpdates(true));
   AttachMenu(choose,options,Persian);tools.Controls.Add(choose);
   diagnostics=Button("Diagnostics");
     language=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,Width=95,BackColor=Raised,ForeColor=Ink,Margin=new Padding(8,4,0,0)};language.Items.AddRange(new object[]{"English","فارسی"});language.SelectedIndex=Persian?1:0;language.SelectedIndexChanged+=(s,e)=>{settings.Language=language.SelectedIndex==1?"fa":"en";if(!demo)store.Save(settings);Controls.Clear();Build();RenderProfiles();};tools.Controls.Add(language);
   BuildUpdateBar(shell);
   cards=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,WrapContents=true,Padding=new Padding(0,10,0,0),BackColor=Canvas};shell.Controls.Add(cards,0,3);cards.Resize+=(s,e)=>LayoutCards();
   notice=Label(T("Choose an account to open its own window. Other accounts stay open.","اکانت را انتخاب کن؛ پنجرهٔ همان حساب باز یا فعال می‌شود و حساب‌های دیگر باز می‌مانند."),new Font("Segoe UI",16,FontStyle.Regular,GraphicsUnit.Pixel),Muted);notice.Dock=DockStyle.Fill;notice.Padding=new Padding(12);notice.BackColor=Surface;notice.TextAlign=Persian?ContentAlignment.MiddleRight:ContentAlignment.MiddleLeft;notice.RightToLeft=Persian?RightToLeft.Yes:RightToLeft.No;shell.Controls.Add(notice,0,4);
   var footer=Label(T("Independent launcher  ·  Preview ","لانچر مستقل  ·  نسخهٔ آزمایشی ")+"\u200e"+ReleaseCheck.CurrentVersion.ToString(3),new Font("Segoe UI",12,FontStyle.Regular,GraphicsUnit.Pixel),Muted);footer.Dock=DockStyle.Fill;footer.TextAlign=ContentAlignment.BottomLeft;shell.Controls.Add(footer,0,5);
  }
  void BuildUpdateBar(TableLayoutPanel shell){
   updateBar=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
    FlowDirection=Persian?FlowDirection.RightToLeft:FlowDirection.LeftToRight,BackColor=Surface,Padding=new Padding(6)};
   updateText=new Label{AutoSize=true,ForeColor=Mint,Margin=new Padding(6,11,6,0)};
   downloadUpdate=Button(T("Download","دانلود"),true);
   downloadUpdate.Click+=(s,e)=>OpenUpdatePage(availableUpdate.DownloadUrl);
   updateNotes=Button(T("Release notes","تغییرات نسخه"));
   updateNotes.Click+=(s,e)=>OpenUpdatePage(availableUpdate.NotesUrl);
   updateBar.Controls.AddRange(new Control[]{updateText,downloadUpdate,updateNotes});
   shell.Controls.Add(updateBar,0,2);
   RenderUpdate();
  }
  void RenderUpdate(){
   bool hasUpdate=availableUpdate!=null;
   updateBar.Visible=hasUpdate||manualUpdateCheck;
   downloadUpdate.Visible=updateNotes.Visible=hasUpdate;
   updateText.ForeColor=updateCheckFailed?Danger:Mint;
   if(checkingUpdates&&manualUpdateCheck)updateText.Text=T("Checking for updates…","در حال بررسی به‌روزرسانی…");
   else if(updateCheckFailed)updateText.Text=T("Could not check GitHub. Try again.","بررسی گیت‌هاب انجام نشد. دوباره تلاش کن.");
   else if(hasUpdate){
    string version="\u200e"+availableUpdate.Version.ToString(3);
    updateText.Text=availableUpdate.Preview
     ?T("Preview "+version+" is available","نسخهٔ آزمایشی "+version+" آمادهٔ دانلود است")
     :T("Version "+version+" is available","نسخهٔ "+version+" آمادهٔ دانلود است");
   }else updateText.Text=T("No newer compatible version found.","نسخهٔ جدیدِ سازگاری پیدا نشد.");
  }
  async void CheckUpdates(bool manual){
   manualUpdateCheck|=manual;
   if(checkingUpdates){RenderUpdate();return;}
   checkingUpdates=true;
   updateCheckFailed=false;
   RenderUpdate();
   try{availableUpdate=await Task.Run(()=>ReleaseCheck.Find());}
   catch(Exception error){
    if(!(error is WebException||error is IOException||error is ArgumentException||error is InvalidOperationException))throw;
    updateCheckFailed=true;
   }finally{
    checkingUpdates=false;
    if(!IsDisposed)RenderUpdate();
   }
  }
  void OpenUpdatePage(string url){
   try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
   catch(Win32Exception){MessageBox.Show(this,T("Could not open the browser.","مرورگر باز نشد."),"AccountWindow");}
  }
  void LayoutCards(){int width=cards.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-12;bool two=width>=760;foreach(Control card in cards.Controls)card.Width=two?(width-16)/2:width;}
  void UpdateCounter(){counter.Text=T(settings.Profiles.Count+" accounts · "+processes.Count+" windows",settings.Profiles.Count+" اکانت · "+processes.Count+" پنجره");}
  void Notice(string text,bool error=false){notice.Text=text;notice.ForeColor=error?Color.FromArgb(255,176,158):Mint;}
  string ResolveNativeExecutable(){
   var executable=WindowsRuntime.ResolveExecutable(settings.NativeExecutable,WindowsRuntime.DiscoverExecutable);
   if(String.IsNullOrEmpty(executable))throw new AppFailure(T("ChatGPT/Codex was not found. Use Tools → Choose native app to select it.","ChatGPT/Codex پیدا نشد. از ابزارها ← انتخاب برنامهٔ اصلی مسیر نصب را انتخاب کن."));
   if(!String.Equals(settings.NativeExecutable,executable,StringComparison.OrdinalIgnoreCase)){
    settings.NativeExecutable=executable;
    store.Save(settings);
   }
   return executable;
  }
  void SetBusy(bool value){busy=value;add.Enabled=import.Enabled=refresh.Enabled=choose.Enabled=diagnostics.Enabled=language.Enabled=!value;foreach(Control card in cards.Controls)foreach(Control c in card.Controls)if(c is Button)c.Enabled=!value;}
  public void RenderProfiles(){
   if(busy)return;cards.SuspendLayout();foreach(Control old in cards.Controls.Cast<Control>().ToArray())old.Dispose();cards.Controls.Clear();processes.Clear();
   foreach(var profile in settings.Profiles){
    SavedIdentity identity=new SavedIdentity();bool mismatch=false;string identityText="";
    if(demo){identity=new SavedIdentity{Present=true,Email=profile.ExpectedEmail,AccountId=profile.ExpectedAccountId};processes[profile.Id]=1;}
    else {try{identity=IdentityReader.ReadSaved(profile.HomePath);mismatch=!String.IsNullOrEmpty(profile.ExpectedAccountId)&&!Policy.IdentityMatches(profile.ExpectedAccountId,identity.AccountId);if(!String.IsNullOrEmpty(settings.NativeExecutable)){var ids=runtime.MatchingProcesses(profile,settings.NativeExecutable);if(ids.Count==1)processes[profile.Id]=ids[0];}}catch{identityText=T("Identity could not be read","اطلاعات ورود خوانده نشد");}}
    if(identityText.Length==0)identityText=mismatch?T("Account mismatch — check identity","اکانت متفاوت است؛ هویت را بررسی کن"):identity.Present?T("Saved identity · ","هویت ذخیره‌شده · ")+(processes.ContainsKey(profile.Id)?T("window open","پنجره باز است"):T("ready to open","آمادهٔ بازشدن")):T("Sign in using the native app","ورود را در برنامهٔ اصلی انجام بده");
    if(!mismatch&&identity.HasDifferentWorkspace)identityText=T("Same login · different workspace","همان حساب · فضای کاری متفاوت");
    var card=new Panel{BackColor=Surface,Width=420,Height=184,Margin=new Padding(0,0,12,12),Padding=new Padding(18)};cards.Controls.Add(card);
    var name=Label(profile.Name,new Font("Segoe UI Semibold",20,FontStyle.Regular,GraphicsUnit.Pixel),Ink);name.SetBounds(18,16,338,30);name.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top;card.Controls.Add(name);
    var more=AccountOptions();more.SetBounds(366,13,36,32);more.Anchor=AnchorStyles.Top|AnchorStyles.Right;
    var menu=DarkMenu();
    var p=profile;
    MenuItem(menu,T("Rename account","تغییر نام اکانت"),(s,e)=>RenameAccount(p));
    MenuItem(menu,T("Remove from list…","حذف از فهرست…"),(s,e)=>RemoveAccount(p),true);
    AttachMenu(more,menu,true);card.Controls.Add(more);
    var email=Label(identity.Email??profile.ExpectedEmail??T("Not signed in yet","هنوز وارد نشده"),new Font("Segoe UI",16,FontStyle.Regular,GraphicsUnit.Pixel),Muted);email.SetBounds(18,49,365,24);email.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top;card.Controls.Add(email);
    var state=Label(identityText,new Font("Segoe UI",14,FontStyle.Regular,GraphicsUnit.Pixel),mismatch?Color.FromArgb(255,176,158):Mint);state.SetBounds(18,80,365,28);state.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top;card.Controls.Add(state);
    var action=Button(processes.ContainsKey(profile.Id)?T("Switch to account  →","سوییچ به اکانت  ←"):T("Open account  →","بازکردن اکانت  ←"),true);action.AutoSize=false;action.SetBounds(18,128,238,36);action.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Right;var selected=profile;action.Click+=(s,e)=>Switch(selected);card.Controls.Add(action);
    var check=Button(T("Check identity","بررسی هویت"));check.AutoSize=false;check.BackColor=Raised;check.FlatAppearance.MouseOverBackColor=Hover;check.SetBounds(266,128,136,36);check.Anchor=AnchorStyles.Right|AnchorStyles.Top;check.Click+=(s,e)=>CheckIdentity(selected);card.Controls.Add(check);
   }
   if(settings.Profiles.Count==0){var empty=Label(T("Bring your accounts together.\n\nImport profiles already on this PC, or add an account and sign in using the native app.","اکانت‌هایت را اینجا اضافه کن.\n\nپروفایل‌های موجود را اضافه کن یا یک اکانت جدید بساز و در برنامهٔ اصلی وارد شو."),new Font("Segoe UI",20,FontStyle.Regular,GraphicsUnit.Pixel),Muted);empty.Height=180;cards.Controls.Add(empty);}
   LayoutCards();cards.ResumeLayout();UpdateCounter();UpdateTray();
  }
  async void Switch(ProfileDefinition profile){
   if(busy)return;if(demo){Notice(T("Demo only — no real account was opened.","نسخهٔ نمایشی است؛ هیچ اکانتی باز نشد."));return;}
   SetBusy(true);Notice(T("Preparing "+profile.Name+"…","در حال آماده‌کردن "+profile.Name+"…"));store.Audit(profile.Id,"switch","requested",0);
   try{
    string executable=ResolveNativeExecutable();
    var prepared=await Task.Run(()=>runtime.Prepare(profile,executable));
    // This continuation executes on the UI thread receiving the user's click.
    bool activated=runtime.Activate(profile,prepared);processes[profile.Id]=prepared.ProcessId;
    if(!activated)Notice(T("The account window is ready, but Windows did not let it move to the front. Click Switch again while AccountWindow is selected.","پنجرهٔ اکانت آماده است، اما ویندوز اجازهٔ جلوآمدن نداد. در همین برنامه دوباره سوییچ را بزن."),true);
    else {lastSelected=profile.Id;Notice(T("Window verified: "+profile.Name+". Other accounts remain open.","پنجرهٔ مقصد تأیید شد: "+profile.Name+". حساب‌های دیگر باز مانده‌اند."));}
   }catch(Exception error){store.Audit(profile.Id,"switch",error.GetType().Name,0);Notice(Safe(error),true);}
   finally{SetBusy(false);RenderProfiles();}
  }
  async void CheckIdentity(ProfileDefinition profile){
   if(busy||demo)return;SetBusy(true);Notice(T("Reading this profile's native backend identity…","در حال بررسی هویت از سرویس اصلی همین پروفایل…"));
   try{
    var saved=IdentityReader.ReadSaved(profile.HomePath);if(!saved.Present)throw new AppFailure(T("Open this account and complete sign-in first.","ابتدا اکانت را باز کن و ورود را کامل کن."));
    string executable=ResolveNativeExecutable();
    runtime.ValidateExecutable(executable);
    var backend=await Task.Run(()=>IdentityReader.ReadBackend(executable,profile));
    if(!backend.Present||!String.Equals(saved.Email,backend.Email,StringComparison.OrdinalIgnoreCase))throw new AppFailure("The native backend identity differs from the saved account. Nothing was switched.");
    if(!String.IsNullOrEmpty(profile.ExpectedAccountId)&&!Policy.IdentityMatches(profile.ExpectedAccountId,saved.AccountId))throw new AppFailure("This account differs from the profile's pinned identity. Nothing was changed.");
    if(String.IsNullOrEmpty(profile.ExpectedAccountId)){
     if(MessageBox.Show(this,T("Use "+saved.Email+" for this profile?","این پروفایل به "+saved.Email+" متصل شود؟"),"AccountWindow",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
     profile.ExpectedAccountId=saved.AccountId;profile.ExpectedEmail=saved.Email;store.Save(settings);
    }
    store.Audit(profile.Id,"identity","backend-matched",0);Notice(T("Native backend identity matches this account. This check did not refresh or export tokens.","هویت سرویس اصلی با این اکانت مطابقت دارد. اطلاعات ورود صادر یا تازه‌سازی نشد."));
   }catch(Exception error){store.Audit(profile.Id,"identity",error.GetType().Name,0);Notice(Safe(error),true);}finally{SetBusy(false);RenderProfiles();}
  }
  static string Safe(Exception error){return error is AppFailure?error.Message:"The operation could not complete. Check the installed app and saved profile. No other account was closed.";}
  void RenameAccount(ProfileDefinition profile){
   if(busy)return;
   string value=Prompt(T("Account name","نام اکانت"));
   if(String.IsNullOrWhiteSpace(value)||busy)return;
   string previous=profile.Name;profile.Name=value.Trim();
   try{if(!demo)store.Save(settings);}
   catch(Exception error){profile.Name=previous;Notice(Safe(error),true);return;}
   RenderProfiles();
  }
  void RemoveAccount(ProfileDefinition profile){
   if(busy)return;
   string title=T("Remove account from AccountWindow","حذف اکانت از AccountWindow");
   string message=T("Remove \""+profile.Name+"\" from your account list?\n\nIts profile files, sign-in and chat history will be kept. Any open window will stay open.",
    "«"+profile.Name+"» از فهرست اکانت‌ها حذف شود؟\n\nفایل‌های پروفایل، اطلاعات ورود و تاریخچهٔ چت حفظ می‌شوند. پنجرهٔ باز این اکانت باز می‌ماند.");
   var options=Persian?MessageBoxOptions.RtlReading|MessageBoxOptions.RightAlign:(MessageBoxOptions)0;
   if(MessageBox.Show(this,message,title,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2,options)!=DialogResult.Yes||busy)return;
   try{if(!(demo?settings.Profiles.Remove(profile):store.RemoveProfile(settings,profile)))return;}
   catch(Exception){Notice(T("Could not save your account list. The account is still listed.","ذخیرهٔ فهرست اکانت‌ها انجام نشد. اکانت هنوز در فهرست است."),true);return;}
   RenderProfiles();
   Notice(T("Account removed from AccountWindow.","اکانت از فهرست AccountWindow حذف شد."));
  }
  void Import(){if(demo)return;try{var found=runtime.ImportLegacy();int added=0;foreach(var profile in found)if(!settings.Profiles.Any(p=>String.Equals(Policy.Canonical(p.RootPath),Policy.Canonical(profile.RootPath),StringComparison.OrdinalIgnoreCase))){settings.Profiles.Add(profile);added++;}store.Save(settings);RenderProfiles();Notice(T(added+" profiles added by reference. Existing folders and history were not moved.",added+" پروفایل اضافه شد. پوشه‌ها و تاریخچه‌های قبلی جابه‌جا نشدند."));}catch(Exception error){Notice(Safe(error),true);}}
  void AddAccount(){if(demo)return;string name=Prompt(T("Account name","نام اکانت"));if(String.IsNullOrWhiteSpace(name))return;try{var profile=WindowsRuntime.NewProfile(name.Trim(),store);settings.Profiles.Add(profile);store.Save(settings);RenderProfiles();Switch(profile);}catch(Exception error){Notice(Safe(error),true);}}
  string Prompt(string caption){using(var dialog=new Form{Text=caption,Size=new Size(400,165),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,BackColor=Canvas,ForeColor=Ink,Font=Font}){var field=new TextBox{Left=20,Top=20,Width=340,MaxLength=60};var ok=Button(T("Continue","ادامه"),true);ok.Left=240;ok.Top=65;ok.DialogResult=DialogResult.OK;dialog.Controls.Add(field);dialog.Controls.Add(ok);dialog.AcceptButton=ok;return dialog.ShowDialog(this)==DialogResult.OK?field.Text:null;}}
  void ChooseExecutable(){if(demo)return;using(var picker=new OpenFileDialog{Title=T("Select the installed native ChatGPT.exe","فایل برنامهٔ اصلی نصب‌شده را انتخاب کن"),Filter="Native app (ChatGPT.exe)|ChatGPT.exe"}){if(picker.ShowDialog(this)!=DialogResult.OK)return;try{runtime.ValidateExecutable(picker.FileName);settings.NativeExecutable=picker.FileName;store.Save(settings);Notice(T("Native app compatibility marker checked.","گزینهٔ اجرای پروفایل مستقل در برنامهٔ اصلی بررسی شد."));RenderProfiles();}catch(Exception error){Notice(Safe(error),true);}}}
  void ExportDiagnostics(){using(var picker=new SaveFileDialog{Filter="JSON report|*.json",FileName="AccountWindow-diagnostics.json"}){if(picker.ShowDialog(this)!=DialogResult.OK)return;var report=new{application="AccountWindow",version=ReleaseCheck.CurrentVersion.ToString(3),utc=DateTime.UtcNow.ToString("o"),profileCount=settings.Profiles.Count,runningWindowCount=processes.Count,lastSwitchWasObserved=lastSelected!=null,nativeExecutablePresent=File.Exists(settings.NativeExecutable),framework=Environment.Version.ToString(),note="No tokens, emails, profile names, local paths, account IDs or chat content are included."};File.WriteAllText(picker.FileName,LocalStore.Json().Serialize(report));Notice(T("A redacted diagnostics report was saved.","گزارش بررسی بدون اطلاعات خصوصی ذخیره شد."));}}
 }
}
