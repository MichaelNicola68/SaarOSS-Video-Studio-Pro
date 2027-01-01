using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Studio;

internal sealed record PhoneNetwork(string Name,IPAddress Address,int Prefix){
    public override string ToString()=>$"{Address}   ·   {Name}";
    internal static bool Private(IPAddress ip)=>ip.GetAddressBytes() is [10,_,_,_] or [192,168,_,_] or [172,>=16 and <=31,_,_];
    internal bool OnLink(IPAddress remote)=>Address.Equals(IPAddress.Loopback)?remote.Equals(Address):
        Private(remote)&&Prefix is >0 and <=32&&new System.Net.IPNetwork(Mask(Address,Prefix),Prefix).Contains(remote);
    static IPAddress Mask(IPAddress addr,int prefix){
        var b=addr.GetAddressBytes();
        BinaryPrimitives.WriteUInt32BigEndian(b,BinaryPrimitives.ReadUInt32BigEndian(b)&(uint.MaxValue<<(32-prefix)));
        return new IPAddress(b);
    }
    internal static PhoneNetwork[] List(){
        List<PhoneNetwork> result=[];
        foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
            if(nic.OperationalStatus!=OperationalStatus.Up||nic.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
            try{
                foreach(var item in nic.GetIPProperties().UnicastAddresses)
                    if(Private(item.Address)&&item.PrefixLength>0)result.Add(new(nic.Name,item.Address,item.PrefixLength));
            }catch(NetworkInformationException){}
        }
        return result.DistinctBy(x=>x.Address).ToArray();
    }
}

internal static class PhoneWire{
    internal static async Task<int> Receive(SslStream s,CancellationToken ct){
        var data=new byte[4];await s.ReadExactlyAsync(data,ct).ConfigureAwait(false);
        return BinaryPrimitives.ReadInt32BigEndian(data);
    }
    internal static Task Send(SslStream s,int n,CancellationToken ct){
        byte[] data=new byte[4];BinaryPrimitives.WriteInt32BigEndian(data,n);
        return s.WriteAsync(data,ct).AsTask();
    }
    // Only the baseline JPEG profile and exact negotiated dimensions are accepted.
    internal static bool Frame(ReadOnlySpan<byte> b,int width,int height){
        if(b.Length<32||b[0]!=255||b[1]!=216||b[^2]!=255||b[^1]!=217)return false;
        int pos=2;bool found=false;
        while(pos+4<=b.Length){
            if(b[pos++]!=255)return false;
            var id=b[pos++];int len=BinaryPrimitives.ReadUInt16BigEndian(b[pos..]);
            if(len<2||pos+len>b.Length)return false;
            if(id==0xda)return found;
            if(id==0xc0){
                if(found||len!=17||b[pos+2]!=8||b[pos+7]!=3||
                   BinaryPrimitives.ReadUInt16BigEndian(b[(pos+3)..])!=height||
                   BinaryPrimitives.ReadUInt16BigEndian(b[(pos+5)..])!=width)return false;
                found=true;
            }else if(id is not (0xc4 or 0xdb or 0xdd or 0xfe or >=0xe0 and <=0xef))return false;
            pos+=len;
        }
        return false;
    }
}

internal sealed class PhoneInvite:IDisposable{
    readonly RSA key=RSA.Create(2048);
    readonly X509Certificate2 certificate;
    readonly TcpListener listener;
    readonly PhoneNetwork network;
    internal readonly int Slot,Code,Port;
    internal readonly string Pin;
    public PhoneInvite(PhoneNetwork adapter,int slot){
        if(slot is not (1 or 2))throw new ArgumentOutOfRangeException(nameof(slot));
        Slot=slot;network=adapter;
        Code=slot*100000000+RandomNumberGenerator.GetInt32(100000000);
        var req=new CertificateRequest("CN=SaarOSS StudioCam",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection{new Oid("1.3.6.1.5.5.7.3.1")},false));
        using var transient=req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1),DateTimeOffset.UtcNow.AddDays(1));
        // SChannel needs a key container for server credentials on Windows.
        var pfx=transient.Export(X509ContentType.Pfx);
        try{certificate=X509CertificateLoader.LoadPkcs12(pfx,null,X509KeyStorageFlags.UserKeySet);}
        finally{CryptographicOperations.ZeroMemory(pfx);}
        Pin=certificate.GetCertHashString(HashAlgorithmName.SHA256)[..16];
        listener=new(adapter.Address,IPAddress.IsLoopback(adapter.Address)?0:38470+slot);
        listener.ExclusiveAddressUse=true;
        try{listener.Start(3);Port=((IPEndPoint)listener.LocalEndpoint).Port;}
        catch{Dispose();throw;}
    }
    public async Task<PhoneLink> Accept(CancellationToken cancel){
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromMinutes(3));
        for(int i=0;i<5;i++){
            var client=await listener.AcceptTcpClientAsync(limit.Token).ConfigureAwait(false);
            SslStream? ssl=null;bool keep=false;
            try{
                if(client.Client.RemoteEndPoint is not IPEndPoint peer||!network.OnLink(peer.Address))continue;
                client.NoDelay=true;
                using var hello=CancellationTokenSource.CreateLinkedTokenSource(limit.Token);
                hello.CancelAfter(TimeSpan.FromSeconds(8));var ct=hello.Token;
                ssl=new SslStream(client.GetStream(),false);
                await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions{
                    ServerCertificate=certificate,EnabledSslProtocols=SslProtocols.Tls12|SslProtocols.Tls13,
                    AllowRenegotiation=false,AllowTlsResume=false},ct).ConfigureAwait(false);
                var magic=await PhoneWire.Receive(ssl,ct);var pass=await PhoneWire.Receive(ssl,ct);
                int hd=await PhoneWire.Receive(ssl,ct),front=await PhoneWire.Receive(ssl,ct);
                if(magic!=0x53564331||pass!=Code||hd is not (0 or 1)||front is not (0 or 1)){
                    await PhoneWire.Send(ssl,0,ct);continue;
                }
                await PhoneWire.Send(ssl,1,ct);
                var phone=new PhoneLink(Slot,hd==1,front==1,client,ssl);keep=true;
                listener.Stop();return phone;
            }catch(Exception e)when(e is OperationCanceledException or IOException or SocketException or AuthenticationException){
                
                limit.Token.ThrowIfCancellationRequested();
            }finally{if(!keep){ssl?.Dispose();client.Dispose();}}
        }
        throw new IOException("Fünf erfolglose Verbindungen. Bitte neu koppeln.");
    }
    public void Dispose(){listener.Stop();certificate.Dispose();key.Dispose();}
}

internal sealed record PhoneFrame(byte[] Data,long Timestamp);
internal sealed class PhoneLink:IDisposable{
    readonly CancellationTokenSource life=new();
    readonly TcpClient client;
    readonly SslStream stream;
    readonly int w,h;
    internal readonly int Slot;
    internal readonly string Name;
    readonly object gate=new();
    int mode=2,generation;
    PhoneFrame? latest;
    volatile bool lost;
    internal bool Connected=>!lost;
    internal event Action? Disconnected;
    public PhoneLink(int slot,bool hd,bool front,TcpClient tcp,SslStream ssl){
        Slot=slot;w=hd?1280:640;h=hd?720:480;
        Name=$"Handy {slot}  ·  {(front?"Front":"Rückseite")}  ·  {w} × {h}";
        client=tcp;stream=ssl;_=Task.Run(Poll);
    }
    internal PhoneFrame? Latest{get{lock(gate)return latest;}}
    internal void SetMode(int state){
        lock(gate){mode=state;generation++;latest=null;}
    }
    async Task Poll(){
        try{
            var ct=life.Token;
            while(!ct.IsCancellationRequested){
                int request,id;lock(gate){request=mode;id=generation;}
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(5));var token=timeout.Token;
                var stamp=Stopwatch.GetTimestamp();
                await PhoneWire.Send(stream,request,token);
                int n=await PhoneWire.Receive(stream,token);
                if(request==2){
                    if(n!=2)break;
                    await Task.Delay(150,ct);continue;
                }
                if(n is <32 or >1572864)break;
                byte[] jpeg=new byte[n];await stream.ReadExactlyAsync(jpeg,token);
                if(!PhoneWire.Frame(jpeg,w,h))break;
                lock(gate){if(generation==id)latest=new(jpeg,stamp);}
                var wait=(request==3?90:32)-(int)Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
                if(wait>0)await Task.Delay(wait,ct);
            }
        }catch(Exception e)when(e is IOException or SocketException or OperationCanceledException or ObjectDisposedException or AuthenticationException){}
        finally{lost=true;client.Dispose();stream.Dispose();SetMode(2);Disconnected?.Invoke();}
    }
    public void Dispose(){lost=true;life.Cancel();client.Dispose();}
}

