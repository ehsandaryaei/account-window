using System;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace AccountWindow {
 sealed class ReleaseUpdate {
  const string Releases = "https://github.com/ehsandaryaei/account-window/releases/";

  public readonly Version Version;
  public readonly bool Preview;
  public readonly string DownloadUrl;
  public readonly string NotesUrl;

  public ReleaseUpdate(Version version, string tag, string asset, bool preview) {
   Version = version;
   Preview = preview;
   DownloadUrl = Releases + "download/" + tag + "/" + asset;
   NotesUrl = Releases + "tag/" + tag;
  }
 }

 static class ReleaseCheck {
  const string Api = "https://api.github.com/repos/ehsandaryaei/account-window/releases";
  const int PageSize = 30;
  public static readonly Version CurrentVersion = Version.Parse(typeof(ReleaseCheck).Assembly.GetName().Version.ToString(3));

  internal sealed class Release {
   public string tag_name { get; set; }
   public bool draft { get; set; }
   public bool prerelease { get; set; }
   public Asset[] assets { get; set; }
  }

  internal sealed class Asset {
   public string name { get; set; }
   public string state { get; set; }
  }

  internal static ReleaseUpdate Select(Release[] releases, Version installed, bool includePreviews) {
   ReleaseUpdate best = null;
   foreach (var release in releases) {
    Version version;
    string tag = release == null ? null : release.tag_name;
    if (tag == null || release.draft || (release.prerelease && !includePreviews) ||
        !Regex.IsMatch(tag, @"\Av(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\z") ||
        !Version.TryParse(tag.Substring(1), out version) || version <= installed ||
        (best != null && version <= best.Version) || release.assets == null) continue;

    string package = "AccountWindow-" + version.ToString(3) + "-windows-x64.zip";
    if (Array.Exists(release.assets, asset => asset != null && asset.name == package && asset.state == "uploaded"))
     best = new ReleaseUpdate(version, tag, package, release.prerelease);
   }
   return best;
  }

  public static ReleaseUpdate Find() {
   var serializer = new JavaScriptSerializer { MaxJsonLength = 4000000 };
   ReleaseUpdate best = null;
   for (int page = 1; ; page++) {
    var request = (HttpWebRequest)WebRequest.Create(Api + "?per_page=" + PageSize + "&page=" + page);
    request.UserAgent = "AccountWindow";
    request.Accept = "application/vnd.github+json";
    request.Timeout = request.ReadWriteTimeout = 8000;
    request.AllowAutoRedirect = false;
    Release[] releases;
    using (var response = (HttpWebResponse)request.GetResponse()) {
     if (response.StatusCode != HttpStatusCode.OK) throw new IOException("Unexpected GitHub response.");
     using (var reader = new StreamReader(response.GetResponseStream()))
      releases = serializer.Deserialize<Release[]>(reader.ReadToEnd());
    }
    if (releases == null) throw new IOException("GitHub did not return a release list.");
    var update = Select(releases, best == null ? CurrentVersion : best.Version, includePreviews: false);
    if (update != null) best = update;
    if (releases.Length < PageSize) return best;
   }
  }
 }
}
