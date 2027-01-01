using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
namespace Studio;

// Nur ein ausdrücklicher Klick in SmartWindow startet die Anmeldung. Keine Tokenablage.
internal static class YouTubeClient {
    const string Scope="https://www.googleapis.com/auth/youtube.upload";
    const string Insert="https://www.googleapis.com/upload/youtube/v3/videos?uploadType=resumable&part=snippet,status&notifySubscribers=false";
    static readonly HttpClient Google=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){
        Timeout=TimeSpan.FromMinutes(8),MaxResponseContentBufferSize=1024*1024};
    internal static bool Valid(string title,string body)=>title.Trim().Length is >0 and <=100&&!title.Any(char.IsControl)
        &&Encoding.UTF8.GetByteCount(body)<=5000&&(title+body).IndexOfAny(['<','>'])<0;
    static string B64(byte[] input)=>Convert.ToBase64String(input).TrimEnd('=').Replace('+','-').Replace('/','_');
    internal static string? ParseReturn(string line,string state){
        string[] fields=line.Split(' ');
        if(fields.Length!=3||fields[0]!="GET"||!fields[1].StartsWith("/?")||fields[1].Length>8192)return null;
        var q=System.Web.HttpUtility.ParseQueryString(fields[1][2..]);
        if(q["state"]!=state||q["error"]!=null||q["code"] is not {Length:>0 and <3000} code||code.Any(char.IsControl))return null;
        return code;
    }
    static async Task<string> Callback(TcpListener server,string state,CancellationToken ct){
        while(true){
            using var client=await server.AcceptTcpClientAsync(ct);
            using var socket=client.GetStream();
            using var stop=CancellationTokenSource.CreateLinkedTokenSource(ct);stop.CancelAfter(5000);
            try{
                var buffer=new byte[16384];int n=0;string raw="";
                while(n<buffer.Length){
                    int r=await socket.ReadAsync(buffer.AsMemory(n),stop.Token);if(r==0)break;
                    n+=r;raw=Encoding.ASCII.GetString(buffer,0,n);if(raw.Contains("\r\n\r\n"))break;
                }
                var head=raw.Split("\r\n");
                var code=head.Any(s=>s.Equals("Host: "+server.LocalEndpoint,StringComparison.OrdinalIgnoreCase))?ParseReturn(head[0],state):null;
                var denied=head[0].StartsWith("GET /?")&&head[0].Contains("state="+state)&&head[0].Contains("error=");
                var text=code==null?"Keine Freigabe. Dieses Fenster kann geschlossen werden.":"Anmeldung empfangen. Bitte in SaarOSS Video Studio Pro fortfahren.";
                await socket.WriteAsync(Encoding.UTF8.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/plain; charset=utf-8\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nConnection: close\r\nContent-Length: {Encoding.UTF8.GetByteCount(text)}\r\n\r\n{text}"),stop.Token);
                if(code!=null)return code;
                if(denied)throw new InvalidOperationException("Die Google-Anmeldung wurde nicht freigegeben.");
            }catch(OperationCanceledException)when(!ct.IsCancellationRequested){}catch(IOException){}
        }
    }
    internal static async Task<string> Login(string file,CancellationToken ct){
        if(!Engine.Local(file)||new FileInfo(file).Length>32768)throw new IOException("Bitte eine lokale Desktop-Client-JSON auswählen.");
        using var config=JsonDocument.Parse(await File.ReadAllTextAsync(file,ct));
        if(!config.RootElement.TryGetProperty("installed",out var c)||!c.TryGetProperty("client_id",out var ident)
          ||ident.GetString() is not string id||!Regex.IsMatch(id,@"\A[a-zA-Z0-9._-]+\.apps\.googleusercontent\.com\z"))
            throw new IOException("Eine OAuth-Clientdatei für eine Google-Desktop-App wird benötigt.");
        string verifier=B64(RandomNumberGenerator.GetBytes(64)),state=B64(RandomNumberGenerator.GetBytes(32));
        string challenge=B64(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        using var server=new TcpListener(IPAddress.Loopback,0);server.Start(3);
        string redirect=$"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}/";
        var uri="https://accounts.google.com/o/oauth2/v2/auth?client_id="+Uri.EscapeDataString(id)+"&redirect_uri="+Uri.EscapeDataString(redirect)+
            "&response_type=code&prompt=select_account&scope="+Uri.EscapeDataString(Scope)+"&state="+state+"&code_challenge="+challenge+"&code_challenge_method=S256";
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(ct);limit.CancelAfter(TimeSpan.FromMinutes(5));
        Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});
        string code=await Callback(server,state,limit.Token);server.Stop();
        var values=new Dictionary<string,string>{{"client_id",id},{"grant_type","authorization_code"},{"redirect_uri",redirect},{"code",code},{"code_verifier",verifier}};
        if(c.TryGetProperty("client_secret",out var secret)&&secret.GetString() is string clientSecret)values["client_secret"]=clientSecret;
        using var data=new FormUrlEncodedContent(values);
        using var reply=await Google.PostAsync("https://oauth2.googleapis.com/token",data,ct);
        if(!reply.IsSuccessStatusCode)throw new IOException("Google hat die Anmeldung nicht bestätigt. Bitte Desktop-Client und Testnutzer prüfen.");
        using var doc=JsonDocument.Parse(await reply.Content.ReadAsStringAsync(ct));
        return doc.RootElement.GetProperty("access_token").GetString()??throw new IOException("Kein Google-Zugriff erteilt.");
    }
    internal static bool Allowed(Uri? uri)=>uri!=null&&uri.IsAbsoluteUri&&uri.Scheme=="https"&&uri.IsDefaultPort&&uri.UserInfo==""&&uri.Fragment==""
        &&uri.Host is "www.googleapis.com" or "youtube.googleapis.com" &&uri.AbsolutePath=="/upload/youtube/v3/videos"&&uri.Query.Contains("upload_id=");
    internal static async Task<string> Send(string key,Stream stream,string title,string body,bool kids,IProgress<double> progress,CancellationToken ct,HttpClient? transport=null){
        if(!Valid(title,body)||stream.Length==0)throw new IOException("Video oder Titel prüfen.");
        var client=transport??Google;
        using var post=new HttpRequestMessage(HttpMethod.Post,Insert);
        post.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
        post.Headers.Add("X-Upload-Content-Length",stream.Length.ToString(CultureInfo.InvariantCulture));
        post.Headers.Add("X-Upload-Content-Type","video/mp4");
        var meta=new{snippet=new{title,description=body,categoryId="20"},status=new{privacyStatus="private",selfDeclaredMadeForKids=kids}};
        post.Content=new StringContent(JsonSerializer.Serialize(meta),Encoding.UTF8,"application/json");
        using var init=await client.SendAsync(post,ct);
        if(!init.IsSuccessStatusCode)throw new IOException($"YouTube hat die Anfrage abgelehnt (HTTP {(int)init.StatusCode}). API, Konto und Kontingent prüfen.");
        if(!Allowed(init.Headers.Location))throw new IOException("Die Upload-Adresse wurde nicht akzeptiert. Es wurden keine Videodaten übertragen.");
        byte[] chunk=new byte[8*1024*1024];
        long total=stream.Length;stream.Position=0;
        while(stream.Position<total){
            ct.ThrowIfCancellationRequested();
            long start=stream.Position;int count=(int)Math.Min(chunk.Length,total-start);
            await stream.ReadExactlyAsync(chunk.AsMemory(0,count),ct);
            using var put=new HttpRequestMessage(HttpMethod.Put,init.Headers.Location);
            put.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
            put.Content=new ByteArrayContent(chunk,0,count);
            put.Content.Headers.ContentType=new MediaTypeHeaderValue("video/mp4");
            put.Content.Headers.ContentRange=new ContentRangeHeaderValue(start,start+count-1,total);
            using var result=await client.SendAsync(put,ct);
            if((int)result.StatusCode==308&&stream.Position<total&&result.Headers.TryGetValues("Range",out var ranges)
                &&ranges.SingleOrDefault()==$"bytes=0-{stream.Position-1}"){
                progress.Report((double)stream.Position/total);continue;
            }
            if(!result.IsSuccessStatusCode||stream.Position!=total)throw new IOException($"Upload unterbrochen (HTTP {(int)result.StatusCode}). Bitte YouTube Studio vor einem neuen Versuch prüfen.");
            using var reply=JsonDocument.Parse(await result.Content.ReadAsStringAsync(ct));
            if(!reply.RootElement.TryGetProperty("id",out var id)||id.GetString() is not string code||!Regex.IsMatch(code,@"\A[A-Za-z0-9_-]{6,32}\z")||
                !reply.RootElement.TryGetProperty("status",out var status)||status.GetProperty("privacyStatus").GetString()!="private")
                throw new IOException("Die private Ablage wurde nicht bestätigt. Bitte YouTube Studio direkt prüfen.");
            progress.Report(1);return code;
        }
        throw new IOException("Upload nicht bestätigt.");
    }
}
