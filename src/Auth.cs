using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

class AccountState {
    public string mode = ""; // "google", "offline", or "" (first launch)
    public string terms = "";
    public string name = "";
    public string email = "";
    public bool HasDecided { get { return mode == "google" || mode == "offline"; } }
    public bool IsSignedIn { get { return mode == "google" && !String.IsNullOrWhiteSpace(email); } }
    public string DisplayName {
        get {
            if (!IsSignedIn) return mode == "offline" ? "Offline mode" : "Not signed in";
            return String.IsNullOrWhiteSpace(name) ? email : name;
        }
    }
    public string LogLabel {
        get {
            if (IsSignedIn) return "Google";
            if (mode == "offline") return "Offline mode";
            return "First launch";
        }
    }
}

class GoogleOAuthConfig {
    // Prefer the Windows-protected copy when one is configured.
    public const string DefaultClientId = "";
    public const string DefaultClientSecret = "";
    public string clientId = DefaultClientId;
    public string clientSecret = DefaultClientSecret;
    public static GoogleOAuthConfig Load() {
        var cfg = new GoogleOAuthConfig();
        string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Ripple Windows");
        string[] candidates={Path.Combine(dir,"oauth.dat"),Path.Combine(dir,"oauth.json")};
        foreach (string path in candidates) {
            try {
                if (!File.Exists(path) || new FileInfo(path).Length > 65536) continue;
                if ((File.GetAttributes(Path.GetDirectoryName(path)) & FileAttributes.ReparsePoint) != 0) continue;
                var attr = File.GetAttributes(path);
                if ((attr & FileAttributes.ReparsePoint) != 0) continue;
                string json = path.EndsWith(".dat",StringComparison.OrdinalIgnoreCase)
                    ? Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser))
                    : File.ReadAllText(path, Encoding.UTF8);
                var data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
                if (data == null) continue;
                string id = GetString(data, "clientId");
                string secret = GetString(data, "clientSecret");
                if (String.IsNullOrWhiteSpace(id)) id = GetString(data, "client_id");
                if (String.IsNullOrWhiteSpace(secret)) secret = GetString(data, "client_secret");
                if (!String.IsNullOrWhiteSpace(id) && !String.IsNullOrWhiteSpace(secret)) {
                    cfg.clientId = id.Trim();
                    cfg.clientSecret = secret.Trim();
                    return cfg;
                }
            } catch (Exception) { }
        }
        return cfg;
    }
    static string GetString(Dictionary<string, object> dict, string key) {
        object v;
        if (dict.TryGetValue(key, out v) && v != null) return Convert.ToString(v);
        return "";
    }
}

class GoogleAuthService {
    static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Ripple Windows Desktop Profile 1");
    HttpListener activeListener;
    readonly object sync = new object();
    volatile bool cancelled;

    public static string AccountFilePath {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ripple Windows", "account.json"); }
    }

    public static AccountState LoadAccount() {
        try {
            string path = AccountFilePath;
            if (!File.Exists(path)) return new AccountState();
            var attr = File.GetAttributes(path);
            if ((attr & FileAttributes.ReparsePoint) != 0) return new AccountState();
            var info = new FileInfo(path);
            if (info.Length > 65536) return new AccountState();
            string raw = File.ReadAllText(path, Encoding.UTF8);
            return DecodeAccount(raw);
        } catch (Exception) {
            return new AccountState();
        }
    }

    public static void SaveAccount(AccountState state) {
        string path = AccountFilePath;
        string dir = Path.GetDirectoryName(path);
        Directory.CreateDirectory(dir);
        var attr = File.GetAttributes(dir);
        if ((attr & FileAttributes.ReparsePoint) != 0) throw new IOException("Unsafe account folder.");
        string json = EncodeAccount(state);
        if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Unsafe account file.");
        string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            using (var stream = new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using (var writer = new StreamWriter(stream,Encoding.UTF8)) writer.Write(json);
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        } finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }

    public static void ClearAccount() {
        try {
            string path = AccountFilePath;
            if (File.Exists(path)) File.Delete(path);
        } catch (Exception) { }
    }

    internal static string EncodeAccount(AccountState state) {
        var serializer = new JavaScriptSerializer();
        byte[] data = Encoding.UTF8.GetBytes(serializer.Serialize(new {state.mode,state.name,state.email,state.terms}));
        byte[] encrypted = ProtectedData.Protect(data, Entropy, DataProtectionScope.CurrentUser);
        return serializer.Serialize(new {profile=Convert.ToBase64String(encrypted)});
    }

    internal static AccountState DecodeAccount(string raw) {
        var serializer = new JavaScriptSerializer();
        var fields = serializer.Deserialize<Dictionary<string,object>>(raw);
        // Earlier versions saved plain profile fields. Ignore any old token.
        bool encrypted=fields!=null&&fields.ContainsKey("profile");
        if (encrypted) {
            byte[] data = Convert.FromBase64String((string)fields["profile"]);
            raw = Encoding.UTF8.GetString(ProtectedData.Unprotect(data,Entropy,DataProtectionScope.CurrentUser));
        }
        var account=serializer.Deserialize<AccountState>(raw) ?? new AccountState();
        if(!encrypted)account.terms="";
        return account;
    }

    public static string Base64Url(byte[] bytes) {
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public static string CreateVerifier() {
        byte[] buf = new byte[32];
        using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(buf);
        return Base64Url(buf);
    }

    public static string CreateChallenge(string verifier) {
        using (var sha = SHA256.Create()) {
            return Base64Url(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
        }
    }

    public static string CreateState() {
        byte[] buf = new byte[16];
        using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(buf);
        return Base64Url(buf);
    }

    public static string BuildAuthUrl(string clientId, string redirectUri, string codeChallenge, string state) {
        return "https://accounts.google.com/o/oauth2/v2/auth"
            + "?client_id=" + Uri.EscapeDataString(clientId)
            + "&redirect_uri=" + Uri.EscapeDataString(redirectUri)
            + "&response_type=code"
            + "&scope=" + Uri.EscapeDataString("openid email profile")
            + "&code_challenge=" + Uri.EscapeDataString(codeChallenge)
            + "&code_challenge_method=S256"
            + "&state=" + Uri.EscapeDataString(state)
            + "&prompt=select_account";
    }

    public void Cancel() {
        cancelled = true;
        lock (sync) {
            if (activeListener != null) {
                try { activeListener.Abort(); } catch (Exception) { }
                try { activeListener.Close(); } catch (Exception) { }
                activeListener = null;
            }
        }
    }

    static HttpListener StartLoopback(out string redirectUri) {
        Exception last = null;
        for (int attempt = 0; attempt < 5; attempt++) {
            TcpListener tcp = new TcpListener(IPAddress.Loopback, 0);
            tcp.Start();
            int port = ((IPEndPoint)tcp.LocalEndpoint).Port;
            tcp.Stop();
            string uri = "http://127.0.0.1:" + port + "/";
            var listener = new HttpListener();
            listener.Prefixes.Add(uri);
            try {
                listener.Start();
                redirectUri = uri;
                return listener;
            } catch (Exception ex) {
                last = ex;
                try { listener.Close(); } catch (Exception) { }
            }
        }
        throw last ?? new InvalidOperationException("Could not open a local sign-in listener.");
    }

    public void Prepare(){cancelled=false;}
    void CheckCancellation(){
        if(cancelled)throw new OperationCanceledException("Sign-in cancelled.");
    }
    public AccountState SignIn(Action<string> status) {
        CheckCancellation();
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var cfg = GoogleOAuthConfig.Load();
        if (String.IsNullOrWhiteSpace(cfg.clientId) || String.IsNullOrWhiteSpace(cfg.clientSecret))
            throw new InvalidOperationException("Google sign-in isn't configured on this PC. Continue offline or set up your local Google client.");
        string redirectUri;
        HttpListener listener = StartLoopback(out redirectUri);
        lock (sync) { activeListener = listener; }
        try {
            // Keep this one local. Only the challenge goes to the browser.
            string verifier = CreateVerifier();
            string challenge = CreateChallenge(verifier);
            string expectedState = CreateState();
            string authUrl = BuildAuthUrl(cfg.clientId, redirectUri, challenge, expectedState);
            if (status != null) status("Opening Google sign-in in your browser…");
            CheckCancellation();
            Process.Start(new ProcessStartInfo(authUrl) { UseShellExecute = true });
            if (status != null) status("Waiting for Google sign-in…");

            var wait = listener.BeginGetContext(null, null);
            int deadline = 120000;
            int waited = 0;
            while (!wait.AsyncWaitHandle.WaitOne(250)) {
                waited += 250;
                if (cancelled) throw new OperationCanceledException("Sign-in cancelled.");
                if (waited >= deadline) throw new TimeoutException("Google sign-in timed out. Try again.");
            }
            if (cancelled) throw new OperationCanceledException("Sign-in cancelled.");
            HttpListenerContext ctx = listener.EndGetContext(wait);
            string code = ctx.Request.QueryString["code"];
            string returnedState = ctx.Request.QueryString["state"];
            string oauthError = ctx.Request.QueryString["error"];

            if (!String.IsNullOrEmpty(oauthError)) {
                SendBrowserPage(ctx.Response, false, "Sign-in cancelled", "You can close this tab and try again in Ripple Windows.");
                throw new InvalidOperationException(oauthError == "access_denied"
                    ? "Google sign-in was cancelled in the browser."
                    : "Google returned an error: " + oauthError);
            }
            if (String.IsNullOrEmpty(code) || !ConstantEquals(returnedState, expectedState)) {
                SendBrowserPage(ctx.Response, false, "Sign-in failed", "You can close this tab and try again in Ripple Windows.");
                throw new InvalidOperationException("Google sign-in response could not be verified.");
            }
            SendBrowserPage(ctx.Response, true, "Return to Ripple Windows", "You can close this tab and check the result in the app.");
            CheckCancellation();

            if (status != null) status("Finishing sign-in…");
            var tokens = ExchangeCode(cfg, code, redirectUri, verifier);
            string accessToken = GetField(tokens, "access_token");
            if (String.IsNullOrEmpty(accessToken)) throw new InvalidOperationException("Google did not return an access token.");

            CheckCancellation();
            var profile = FetchUserInfo(accessToken);
            string email = GetField(profile, "email");
            if (String.IsNullOrEmpty(email)) throw new InvalidOperationException("Could not read your Google account email.");

            var account = new AccountState {
                mode = "google",
                email = email,
                name = GetField(profile, "name")
            };
            account.terms=RippleWindows.TermsRevision;
            CheckCancellation();
            return account;
        } finally {
            lock (sync) {
                if (activeListener == listener) activeListener = null;
            }
            try { listener.Stop(); } catch (Exception) { }
            try { listener.Close(); } catch (Exception) { }
        }
    }

    static Dictionary<string, object> ExchangeCode(GoogleOAuthConfig cfg, string code, string redirectUri, string verifier) {
        string body = "code=" + Uri.EscapeDataString(code)
            + "&client_id=" + Uri.EscapeDataString(cfg.clientId)
            + "&client_secret=" + Uri.EscapeDataString(cfg.clientSecret)
            + "&redirect_uri=" + Uri.EscapeDataString(redirectUri)
            + "&grant_type=authorization_code"
            + "&code_verifier=" + Uri.EscapeDataString(verifier);
        byte[] data = Encoding.UTF8.GetBytes(body);
        var req = (HttpWebRequest)WebRequest.Create("https://oauth2.googleapis.com/token");
        req.Method = "POST";
        req.ContentType = "application/x-www-form-urlencoded";
        req.ContentLength = data.Length;
        req.Timeout = 15000;
        using (var s = req.GetRequestStream()) s.Write(data, 0, data.Length);
        return ReadJsonResponse(req);
    }

    static Dictionary<string, object> FetchUserInfo(string accessToken) {
        var req = (HttpWebRequest)WebRequest.Create("https://openidconnect.googleapis.com/v1/userinfo");
        req.Method = "GET";
        req.Headers[HttpRequestHeader.Authorization] = "Bearer " + accessToken;
        req.Timeout = 15000;
        return ReadJsonResponse(req);
    }

    static Dictionary<string, object> ReadJsonResponse(HttpWebRequest req) {
        try {
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) {
                var dict = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(r.ReadToEnd());
                return dict ?? new Dictionary<string, object>();
            }
        } catch (WebException ex) {
            string detail = ex.Message;
            if (ex.Response != null) {
                try {
                    using (var r = new StreamReader(ex.Response.GetResponseStream(), Encoding.UTF8)) {
                        var err = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(r.ReadToEnd());
                        if (err != null) {
                            string desc = GetField(err, "error_description");
                            if (!String.IsNullOrEmpty(desc)) detail = desc;
                        }
                    }
                } catch (Exception) { }
            }
            throw new InvalidOperationException("Google sign-in request failed: " + detail);
        }
    }

    static string GetField(Dictionary<string, object> d, string k) {
        object v;
        if (d.TryGetValue(k, out v) && v != null) return Convert.ToString(v);
        return "";
    }

    static bool ConstantEquals(string a, string b) {
        if (a == null || b == null || a.Length != b.Length) return false;
        int diff = 0;
        for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
        return diff == 0;
    }

    static void SendBrowserPage(HttpListenerResponse response, bool ok, string title, string detail) {
        string safeTitle = WebUtility.HtmlEncode(title);
        string safeDetail = WebUtility.HtmlEncode(detail);
        string html = "<!doctype html><html><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'><title>Ripple Windows</title>"
            + "<style>:root{color-scheme:light dark;--bg:#FBF5F7;--ink:#23191D;--sub:#605057}"
            + "@media(prefers-color-scheme:dark){:root{--bg:#161113;--ink:#F2E2E8;--sub:#C5B0B8}}"
            + "body{margin:0;min-height:100vh;display:flex;align-items:center;justify-content:center;"
            + "font-family:'Segoe UI',system-ui,sans-serif;background:var(--bg);color:var(--ink);padding:24px}"
            + "main{text-align:center;max-width:360px}"
            + "h1{font-size:22px;font-weight:600;margin:0 0 8px;letter-spacing:-0.01em}"
            + "p{font-size:14px;color:var(--sub);margin:0;line-height:1.5}</style>"
            + "</head><body><main><h1>" + safeTitle + "</h1><p>" + safeDetail + "</p></main></body></html>";
        byte[] buf = Encoding.UTF8.GetBytes(html);
        response.ContentType = "text/html; charset=utf-8";
        response.ContentLength64 = buf.Length;
        using (var s = response.OutputStream) s.Write(buf, 0, buf.Length);
    }
}
