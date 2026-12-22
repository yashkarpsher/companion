using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;

// Блокировка рекламы в браузере Companion: расширение uBlock Origin Lite (GPL-3.0,
// https://github.com/uBlockOrigin/uBOL-home) без изменений. Одна версия лежит внутри
// программы, более новые скачиваются с официальной страницы в data\adblock.
public sealed class CompanionAdblock {
 public const string Repository="uBlockOrigin/uBOL-home";
 // Отсюда программа берёт цены, поэтому рекламу этого сайта не трогаем.
 static readonly string[] AlwaysOff={"fletcher-wiki.com"};
 // Разрешения проверенной версии. Обновление, которое просит больше, не ставится.
 static readonly string[] KnownPermissions={"activeTab","alarms","declarativeNetRequest","declarativeNetRequestWithHostAccess","declarativeNetRequestFeedback","offscreen","scripting","storage","unlimitedStorage","userScripts"};
 readonly string root,browserFolder;readonly Func<Profile> profile;readonly Action save;
 CoreWebView2BrowserExtension extension;Task preparing;
 public string Problem {get;private set;}
 public string Version {get;private set;}
 public CompanionAdblock(string dataFolder,Func<Profile> current,Action persist){root=Path.Combine(dataFolder,"adblock");browserFolder=Path.Combine(dataFolder,"browser");profile=current;save=persist;Version=InstalledVersion();}
 public bool Enabled {get{return profile().Adblock??true;}}

 // Браузер, поиск цен и настройки блокировщика делят один профиль и поэтому один движок:
 // второе подключение к тому же профилю с расширениями Windows отклоняет.
 static readonly Dictionary<string,Task<CoreWebView2Environment>> environments=new Dictionary<string,Task<CoreWebView2Environment>>(StringComparer.OrdinalIgnoreCase);
 public static Task<CoreWebView2Environment> OpenEnvironment(string folder){
  string key=Path.GetFullPath(folder);Task<CoreWebView2Environment> open;if(environments.TryGetValue(key,out open)&&!open.IsFaulted&&!open.IsCanceled)return open;
  return environments[key]=CreateEnvironment(key);
 }
 static async Task<CoreWebView2Environment> CreateEnvironment(string key){
  var environment=await CoreWebView2Environment.CreateAsync(null,key,new CoreWebView2EnvironmentOptions{AreBrowserExtensionsEnabled=true});
  environment.BrowserProcessExited+=(s,e)=>environments.Remove(key);return environment;
 }
 // ---- Версии на диске ----
 static bool VersionOf(string name,out Version version){version=null;return Regex.IsMatch(name??"",@"^\d+(\.\d+){1,3}$")&&System.Version.TryParse(name,out version);}
 static bool Complete(string folder){return File.Exists(Path.Combine(folder,".complete"))&&File.Exists(Path.Combine(folder,"manifest.json"));}
 List<KeyValuePair<Version,string>> Installed(){
  var list=new List<KeyValuePair<Version,string>>();if(!Directory.Exists(root))return list;
  foreach(var folder in Directory.GetDirectories(root)){Version version;if(VersionOf(Path.GetFileName(folder),out version)&&Complete(folder))list.Add(new KeyValuePair<Version,string>(version,folder));}
  return list.OrderByDescending(x=>x.Key).ToList();
 }
 string InstalledVersion(){try{var best=Installed().FirstOrDefault();return best.Value==null?BundledVersion():Path.GetFileName(best.Value);}catch(IOException){return BundledVersion();}}
 static Stream Bundled(){return typeof(CompanionAdblock).Assembly.GetManifestResourceStream("CompanionAdblockAssets");}
 static string bundledVersion;
 public static string BundledVersion(){if(bundledVersion==null)using(var stream=Bundled())bundledVersion=stream==null?"":ReadManifest(stream);return bundledVersion;}
 static string ReadManifest(Stream stream){using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){var entry=zip.GetEntry("manifest.json");if(entry==null||entry.Length>1000000)throw new InvalidDataException("В архиве блокировщика нет описания.");using(var reader=new StreamReader(entry.Open()))return CheckManifest(reader.ReadToEnd());}}
 static string CheckManifest(string text){
  var json=new JavaScriptSerializer{MaxJsonLength=1000000}.Deserialize<Dictionary<string,object>>(text);object value;
  if(json==null||!json.TryGetValue("manifest_version",out value)||!Object.Equals(value,3))throw new InvalidDataException("Неподдерживаемый формат блокировщика.");
  string version=json.TryGetValue("version",out value)?value as string:null;Version parsed;if(!VersionOf(version,out parsed))throw new InvalidDataException("Неверная версия блокировщика.");
  var asked=json.TryGetValue("permissions",out value)?((System.Collections.IEnumerable)value).Cast<object>().Select(x=>x as string):new string[0];
  var extra=asked.Where(x=>!KnownPermissions.Contains(x)).ToList();if(extra.Count>0||json.ContainsKey("externally_connectable")||json.ContainsKey("content_security_policy"))throw new InvalidDataException("Новая версия блокировщика просит дополнительные разрешения. Оставлена прежняя.");
  return version;
 }
 // Распаковка в соседнюю папку и переименование: наполовину записанной версии не бывает.
 public string Install(Stream archive,string expected){
  string version;using(var copy=new MemoryStream()){
   archive.CopyTo(copy);copy.Position=0;using(var check=new MemoryStream(copy.ToArray()))version=ReadManifest(check);
   if(expected!=null&&version!=expected)throw new InvalidDataException("Версия блокировщика не совпадает с выпуском.");
   string target=Path.GetFullPath(Path.Combine(root,version));if(Complete(target))return target;
   string stage=Path.GetFullPath(Path.Combine(root,"new-"+Guid.NewGuid().ToString("N")));Directory.CreateDirectory(stage);
   try{
    copy.Position=0;long total=0;using(var zip=new ZipArchive(copy,ZipArchiveMode.Read)){
     if(zip.Entries.Count>5000)throw new InvalidDataException("В архиве блокировщика слишком много файлов.");
     foreach(var entry in zip.Entries){
      string name=entry.FullName.Replace('\\','/');string path=Path.GetFullPath(Path.Combine(stage,name));
      if(!path.StartsWith(stage+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Небезопасный путь в архиве блокировщика.");
      if(name.EndsWith("/")){Directory.CreateDirectory(path);continue;}
      total+=entry.Length;if(total>200L*1024*1024)throw new InvalidDataException("Архив блокировщика слишком большой.");
      Directory.CreateDirectory(Path.GetDirectoryName(path));using(var input=entry.Open())using(var output=File.Create(path))input.CopyTo(output);
     }
    }
    File.WriteAllText(Path.Combine(stage,".complete"),version);if(Directory.Exists(target))Directory.Delete(target,true);Directory.Move(stage,target);return target;
   }finally{if(Directory.Exists(stage))try{Directory.Delete(stage,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
  }
 }
 readonly object unpacking=new object();
 // Заранее, в фоне: чтобы первое открытие браузера не ждало распаковку.
 public void Warm(){if(Enabled)Task.Run(()=>{try{BestFolder();}catch(Exception){}});}
 string BestFolder(){lock(unpacking)return FindBestFolder();}
 string FindBestFolder(){
  var installed=Installed();Version bundled;bool haveBundled=VersionOf(BundledVersion(),out bundled);
  if(installed.Count>0&&(!haveBundled||installed[0].Key>=bundled))return installed[0].Value;
  if(!haveBundled)throw new InvalidDataException("Блокировщик не встроен в эту сборку.");using(var stream=Bundled())return Install(stream,null);
 }

 // ---- Подключение к браузеру ----
 string Marker {get{return Path.Combine(root,"active.txt");}}
 public Task Prepare(CoreWebView2Profile target){if(preparing==null||preparing.IsCompleted)preparing=PrepareCore(target);return preparing;}
 async Task PrepareCore(CoreWebView2Profile target){
  Problem=null;extension=null;
  try{
   for(int attempt=0;attempt<4;attempt++){
    string folder=await Task.Run(()=>BestFolder());string version=Path.GetFileName(folder);
    // Скачанная версия не подключилась: убираем её и возвращаемся к встроенной.
    try{await Attach(target,folder,version);Version=version;break;}catch(Exception){if(version==BundledVersion())throw;extension=null;}
    await Task.Run(()=>{try{Directory.Delete(folder,true);}catch(IOException){}catch(UnauthorizedAccessException){}});
   }
  }catch(Exception error){Problem="Блокировка рекламы не запустилась: "+error.Message;}
 }
 async Task Attach(CoreWebView2Profile target,string folder,string version){
  var active=File.Exists(Marker)?File.ReadAllText(Marker).Split('|'):new string[0];var present=await target.GetBrowserExtensionsAsync();
  extension=active.Length>=2&&active[0]==version?present.FirstOrDefault(x=>x.Id==active[1]):null;bool configured=extension!=null&&active.Length>2&&active[2]=="ok";
  if(extension==null){
   foreach(var old in present.Where(x=>(x.Name??"").IndexOf("uBlock",StringComparison.OrdinalIgnoreCase)>=0||(x.Name??"").IndexOf("uBO Lite",StringComparison.OrdinalIgnoreCase)>=0))await old.RemoveAsync();
   extension=await target.AddBrowserExtensionAsync(folder);File.WriteAllText(Marker,version+"|"+extension.Id);
  }
  if(!configured){
   if(!extension.IsEnabled)await extension.EnableAsync(true);
   await Command("await send({what:'setStrictBlockMode',state:false});await send({what:'setAutoReload',state:false});"+String.Concat(AlwaysOff.Concat(OffSites).Distinct().Select(SiteOff)));
   File.WriteAllText(Marker,version+"|"+extension.Id+"|ok");var stale=Installed().Where(x=>x.Value!=folder).Select(x=>x.Value).ToList();
   var cleanup=Task.Run(()=>{foreach(var x in stale)try{Directory.Delete(x,true);}catch(IOException){}catch(UnauthorizedAccessException){}});
  }
  if(extension.IsEnabled!=Enabled)await extension.EnableAsync(Enabled);
 }
 // Команды понимает только страница самого расширения: открываем её в невидимом окне.
 async Task Command(string body){
  var host=new Window{Title="Companion · Блокировка рекламы",Width=700,Height=500,Left=-32000,Top=-32000,ShowInTaskbar=false,ShowActivated=false,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize};
  // Тот же вид окна, что у браузера: обычный WebView2 рядом с ним Windows не запускает (0x8007139F).
  var view=new Microsoft.Web.WebView2.Wpf.WebView2CompositionControl();
  try{
   host.Content=view;host.Show();await view.EnsureCoreWebView2Async(await OpenEnvironment(browserFolder));var core=view.CoreWebView2;core.IsMuted=true;core.NewWindowRequested+=(s,e)=>e.Handled=true;
   var loaded=new TaskCompletionSource<bool>();core.NavigationCompleted+=(s,e)=>loaded.TrySetResult(e.IsSuccess);core.Navigate("chrome-extension://"+extension.Id+"/dashboard.html");
   if(await Task.WhenAny(loaded.Task,Task.Delay(10000))!=loaded.Task||!loaded.Task.Result)throw new IOException("страница расширения не открылась");
   var json=new JavaScriptSerializer();string script="(async()=>{const send=m=>chrome.runtime.sendMessage(m);const usual=await send({what:'getDefaultFilteringMode'});"+body+"return usual;})()";
   var call=core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",json.Serialize(new Dictionary<string,object>{{"expression",script},{"awaitPromise",true},{"returnByValue",true}}));
   if(await Task.WhenAny(call,Task.Delay(15000))!=call)throw new IOException("расширение не ответило");
   var reply=json.Deserialize<Dictionary<string,object>>(call.Result);object value;var result=reply.TryGetValue("result",out value)?value as Dictionary<string,object>:null;
   if(reply.ContainsKey("exceptionDetails")||result==null||!result.TryGetValue("value",out value)||!(value is int)||(int)value<1)throw new IOException("расширение вернуло ошибку");
  }finally{view.Dispose();host.Close();}
 }

 // ---- Переключатели ----
 static string Quote(string text){return new JavaScriptSerializer().Serialize(text);}
 static string SiteOff(string host){return "await send({what:'setFilteringMode',hostname:"+Quote(host)+",level:0});";}
 List<string> OffSites {get{var p=profile();if(p.AdblockOffSites==null)p.AdblockOffSites=new List<string>();return p.AdblockOffSites;}}
 static bool Covers(string site,string host){return host==site||host.EndsWith("."+site,StringComparison.Ordinal);}
 public static string HostOf(string url){Uri uri;if(!Uri.TryCreate(url,UriKind.Absolute,out uri)||(uri.Scheme!="http"&&uri.Scheme!="https"))return null;string host=uri.IdnHost.ToLowerInvariant();return host.StartsWith("www.")?host.Substring(4):host;}
 public bool SiteLocked(string host){return host!=null&&AlwaysOff.Any(x=>Covers(x,host));}
 public bool SiteBlocked(string host){return host!=null&&!SiteLocked(host)&&!OffSites.Any(x=>Covers(x,host));}
 public async Task SetEnabled(bool on){profile().Adblock=on;save();if(extension!=null&&extension.IsEnabled!=on)await extension.EnableAsync(on);}
 public async Task SetSite(string host,bool block){
  if(host==null||SiteLocked(host))return;var sites=OffSites;string body;
  if(block){var removed=sites.Where(x=>Covers(x,host)).ToList();foreach(var x in removed)sites.Remove(x);body=String.Concat(removed.Select(x=>"await send({what:'setFilteringMode',hostname:"+Quote(x)+",level:usual});"));}
  else{if(!sites.Contains(host))sites.Add(host);body=SiteOff(host);}
  save();if(extension==null||!extension.IsEnabled){Forget();return;}await Command(body);
 }
 // Настройки изменились, пока расширение выключено: применим их при следующем подключении.
 void Forget(){try{if(File.Exists(Marker))File.Delete(Marker);}catch(IOException){}}

 // ---- Обновление ----
 public static CompanionReleaseAsset SelectUpdate(string text,DateTime utcNow,out string version){
  var release=CompanionUpdateCoreJson(text);version=(release.tag_name??"").Trim();Version parsed;if(release.draft||release.prerelease||!VersionOf(version,out parsed))throw new InvalidDataException("Неизвестный выпуск блокировщика.");
  string name="uBOLite_"+version+".edge.zip";var asset=(release.assets??new List<CompanionReleaseAsset>()).FirstOrDefault(x=>x!=null&&x.name==name);Uri url;
  if(asset==null||!Uri.TryCreate(asset.browser_download_url,UriKind.Absolute,out url)||url.Scheme!="https"||url.Host!="github.com"||!url.AbsolutePath.Equals("/"+Repository+"/releases/download/"+version+"/"+name,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("В выпуске нет нужного файла.");
  if(asset.size<=0||asset.size>40L*1024*1024||!Regex.IsMatch(asset.digest??"",@"^sha256:[0-9a-fA-F]{64}$"))throw new InvalidDataException("У файла блокировщика нет контрольной суммы.");
  DateTime published;if(!DateTime.TryParse(release.published_at,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AdjustToUniversal|System.Globalization.DateTimeStyles.AssumeUniversal,out published)||utcNow-published<TimeSpan.FromDays(2))return null;
  return asset;
 }
 public sealed class Release {public string tag_name{get;set;}public string published_at{get;set;}public bool draft{get;set;}public bool prerelease{get;set;}public List<CompanionReleaseAsset> assets{get;set;}}
 static Release CompanionUpdateCoreJson(string text){var release=new JavaScriptSerializer{MaxJsonLength=4000000}.Deserialize<Release>(text);if(release==null)throw new InvalidDataException("GitHub прислал неожиданный ответ.");return release;}
 public bool Newer(string version){Version next,now;return VersionOf(version,out next)&&(!VersionOf(InstalledVersion(),out now)||next>now);}
}

public partial class Companion {
 CompanionAdblock adblock;CompanionAdblock Adblock {get{if(adblock==null)adblock=new CompanionAdblock(Folder,()=>data,Save);return adblock;}}
 TextBlock adblockStatus;Button adblockUpdate;bool adblockBusy;
 void AdblockSettings(StackPanel body){
  var card=Stack();card.Children.Add(Text("Блокировка рекламы",15));card.Children.Add(Text("Встроен uBlock Origin Lite. Для отдельного сайта блокировку можно выключить в меню «⋯» браузера.",11,"Muted"));
  var on=new CheckBox{Content="Блокировать рекламу и слежку",IsChecked=data.Adblock??true,Margin=new Thickness(0,2,0,8)};Resource(on,Control.ForegroundProperty,"Text");
  on.Click+=async(s,e)=>{try{await Adblock.SetEnabled(on.IsChecked==true);Say(on.IsChecked==true?"Блокировка рекламы включена. Обнови открытые страницы.":"Блокировка рекламы выключена. Обнови открытые страницы.");}catch(Exception error){Say("Не удалось переключить блокировку: "+error.Message);}};card.Children.Add(on);
  var auto=new CheckBox{Content="Обновлять блокировщик автоматически",IsChecked=data.AdblockAutoUpdate??true,Margin=new Thickness(0,0,0,8)};Resource(auto,Control.ForegroundProperty,"Text");auto.Click+=(s,e)=>{data.AdblockAutoUpdate=auto.IsChecked==true;Save();};card.Children.Add(auto);
  adblockStatus=Text("",11,"Muted");card.Children.Add(adblockStatus);adblockUpdate=Btn("Обновить сейчас",()=>CheckAdblockUpdate(true));adblockUpdate.HorizontalAlignment=HorizontalAlignment.Left;card.Children.Add(adblockUpdate);body.Children.Add(Card(card));ShowAdblockStatus(null);
  bool scheduled=false;Loaded+=(s,e)=>{if(scheduled)return;scheduled=true;Adblock.Warm();var later=new DispatcherTimer{Interval=TimeSpan.FromSeconds(40)};later.Tick+=(a,b)=>{later.Interval=TimeSpan.FromHours(6);if(!exiting&&(data.AdblockAutoUpdate??true)&&(data.Adblock??true)&&Now-data.AdblockChecked>3L*24*3600*1000)CheckAdblockUpdate(false);};later.Start();Closed+=(a,b)=>later.Stop();};
 }
 void ShowAdblockStatus(string message){
  if(adblockStatus==null)return;string checkedAt=data.AdblockChecked>0?" · проверено "+DateTimeOffset.FromUnixTimeMilliseconds(data.AdblockChecked).LocalDateTime.ToString("dd.MM.yyyy"):"";
  adblockStatus.Text="uBlock Origin Lite "+Adblock.Version+checkedAt+(message==null?"":"\n"+message);
 }
 async void CheckAdblockUpdate(bool manual){
  if(adblockBusy)return;adblockBusy=true;adblockUpdate.IsEnabled=false;if(manual)ShowAdblockStatus("Проверяем обновление…");string temp=null,message=null;
  try{
   using(var stop=new CancellationTokenSource(TimeSpan.FromMinutes(3))){
    string text=await Task.Run(()=>DownloadGitHub("https://api.github.com/repos/"+CompanionAdblock.Repository+"/releases/latest",null,4000000,stop.Token,null));
    string version;var asset=CompanionAdblock.SelectUpdate(text,DateTime.UtcNow,out version);
    if(!Adblock.Newer(version))message="Установлена последняя версия.";else if(asset==null)message="Версия "+version+" вышла только что. Она установится через пару дней.";
    else{
     if(manual)ShowAdblockStatus("Скачиваем "+version+"…");temp=Path.Combine(Path.GetTempPath(),"companion-adblock-"+Guid.NewGuid().ToString("N")+".zip");
     await Task.Run(()=>{DownloadGitHub(asset.browser_download_url,temp,40L*1024*1024,stop.Token,null);CompanionUpdateCore.VerifyHash(temp,asset.digest.Substring(7));using(var file=File.OpenRead(temp))Adblock.Install(file,version);});
     message="Скачана версия "+version+". Она включится, когда браузер откроется заново.";
    }
    data.AdblockChecked=Now;if(!exiting)Save();
   }
  }catch(Exception error){message=manual?"Не удалось обновить: "+error.Message:null;}
  finally{if(temp!=null)try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}adblockBusy=false;if(!exiting){adblockUpdate.IsEnabled=true;ShowAdblockStatus(message);}}
 }
}
