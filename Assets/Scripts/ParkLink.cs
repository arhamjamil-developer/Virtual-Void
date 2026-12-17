using System;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

// One room per host socket. Only discovery goes to the LAN. All state is unicast.
// Each packet repeats the current state so a lost join, start or pose can recover.
internal sealed class ParkLink : IDisposable
{
    public struct Pose
    {
        public Vector3 position;
        public float yaw;
        public bool riding, waving, canFight, guarding;
        public uint swing;
        public byte hostHP, guestHP;
    }

    const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    const int PortBase = 42120;
    const int Magic = 0x56565002;
    const int Payload = 4 + 8 + 8 + 4 + 1 + 16 + 1 + 4 + 2;
    const int TagSize = 12;
    enum Kind : byte { Hello, Waiting, Playing, Full, Leave }

    public string Code { get; private set; }
    public bool Host { get; private set; }
    public bool Connected => confirmed;
    public bool Started { get; private set; }
    public string Error { get; private set; }
    public Pose Remote { get; private set; }
    public uint Revision { get; private set; }

    UdpClient udp;
    IPEndPoint peer;
    readonly ulong localId = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(),0);
    ulong peerId;
    uint sequence;
    bool confirmed;
    HMACSHA256 mac;
    float opened, nextSend, lastSeen;
    readonly System.Collections.Generic.List<IPEndPoint> discovery = new();
    readonly byte[] buffer = new byte[Payload+TagSize];
    readonly BinaryWriter writer;

    public static string Normalize(string code) =>
        code.Trim().Replace(" ", "").Replace("-", "").ToUpperInvariant();

    public static bool Valid(string code) =>
        code.Length == 6 && Array.TrueForAll(code.ToCharArray(), c => Alphabet.Contains(c));

    public ParkLink(string invite = null, bool reopen = false)
    {
        Host = invite == null || reopen;
        writer = new BinaryWriter(new MemoryStream(buffer));
        opened = lastSeen = Time.realtimeSinceStartup;
        try
        {
            if(reopen)
            {
                Code = Normalize(invite);
                if(!Valid(Code)) throw new ArgumentException("Invalid rematch code.");
                udp = new UdpClient(PortBase + Alphabet.IndexOf(Code[0]));
            }
            else if(Host)
            {
                // The first character selects a port, allowing concurrent rooms on one PC.
                using var rng = RandomNumberGenerator.Create();
                var bytes = new byte[6];
                rng.GetBytes(bytes);
                for(int i=0; i<32; i++)
                {
                    bytes[0]++;
                    Code = new string(Array.ConvertAll(bytes, b => Alphabet[b & 31]));
                    try { udp = new UdpClient(PortBase + (bytes[0] & 31)); break; }
                    catch(SocketException e) when (e.SocketErrorCode == SocketError.AddressAlreadyInUse) { }
                }
                if(udp == null) throw new IOException("All lobby ports are in use.");
            }
            else
            {
                Code = Normalize(invite);
                if(!Valid(Code)) throw new ArgumentException("Invalid lobby code.");
                udp = new UdpClient(0);
                udp.EnableBroadcast = true;
                int port = PortBase + Alphabet.IndexOf(Code[0]);
                discovery.Add(new IPEndPoint(IPAddress.Loopback,port));
                discovery.Add(new IPEndPoint(IPAddress.Broadcast,port));
                try
                {
                    foreach(var adapter in NetworkInterface.GetAllNetworkInterfaces())
                    {
                        if(adapter.OperationalStatus != OperationalStatus.Up || adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                        foreach(var ip in adapter.GetIPProperties().UnicastAddresses)
                        {
                            if(ip.Address.AddressFamily != AddressFamily.InterNetwork || ip.IPv4Mask == null) continue;
                            var address = ip.Address.GetAddressBytes();
                            var mask = ip.IPv4Mask.GetAddressBytes();
                            if(mask[3] >= 254) continue;
                            for(int i=0;i<4;i++) address[i] |= (byte)~mask[i];
                            var endpoint = new IPEndPoint(new IPAddress(address),port);
                            if(!discovery.Contains(endpoint)) discovery.Add(endpoint);
                        }
                    }
                }
                catch(NetworkInformationException) { } // Loopback and limited broadcast still work.
                catch(NotImplementedException) { }
                catch(NotSupportedException) { }
            }
            mac = new HMACSHA256(Encoding.ASCII.GetBytes("MainPark/" + Code));
        }
        catch { Dispose(); throw; }
    }

    public void StartGame()
    {
        if(Host && confirmed) { Started=true; nextSend=0; }
    }

    public void Tick(Pose local)
    {
        if(udp == null || Error != null) return;
        float now = Time.realtimeSinceStartup;
        try
        {
            for(int i=0;i<32 && udp.Available>0;i++)
            {
                IPEndPoint from = null;
                byte[] data = udp.Receive(ref from);
                Receive(data,from,now);
                if(Error != null) return;
            }
        }
        catch(SocketException e)
        {
            // Windows can report an ICMP port-unreachable while discovering a host.
            if(e.SocketErrorCode != SocketError.ConnectionReset && e.SocketErrorCode != SocketError.WouldBlock)
                Error="Network unavailable. Check your connection.";
        }

        if(!Host && peer == null && now-opened > 7) Error="Room not found. Check code and Wi-Fi.";
        if(peer != null && now-lastSeen > (confirmed ? 10 : 3))
        {
            if(Host && !Started) ResetGuest();
            else Error="Connection lost.";
        }
        if(Error != null || now < nextSend) return;
        if(peer != null)
        {
            Send(peer, Started ? Kind.Playing : Kind.Waiting, peerId,local);
            nextSend = now + (Started ? .05f : .25f);
        }
        else if(!Host)
        {
            foreach(var dest in discovery) Send(dest,Kind.Hello,0,default);
            nextSend=now+.55f;
        }
    }

    void Receive(byte[] bytes,IPEndPoint from,float now)
    {
        if(bytes.Length != buffer.Length || BitConverter.ToInt32(bytes,0) != Magic) return;
        var tag=mac.ComputeHash(bytes,0,Payload);
        int diff=0;
        for(int i=0;i<TagSize;i++) diff |= tag[i] ^ bytes[Payload+i];
        if(diff!=0) return;
        using var reader=new BinaryReader(new MemoryStream(bytes));
        reader.ReadInt32();
        ulong sender=reader.ReadUInt64(), target=reader.ReadUInt64();
        uint serial=reader.ReadUInt32();
        var kind=(Kind)reader.ReadByte();
        if(sender==localId || sender==0) return;
        if(Host && kind==Kind.Hello && target==0)
        {
            if(peer==null)
            {
                peer=from; peerId=sender; lastSeen=now; nextSend=0;
            }
            else if(sender!=peerId) Send(from,Kind.Full,sender,default);
            return;
        }
        if(target!=localId || serial<=Revision) return;
        if(peer==null)
        {
            if(Host || from.Port != discovery[0].Port) return;
            if(kind==Kind.Full){ Error="Lobby full. Try a different code."; return; }
            if(kind!=Kind.Waiting) return;
            peer=from; peerId=sender; nextSend=0;
        }
        if(!peer.Equals(from) || sender!=peerId) return;
        if(kind==Kind.Leave)
        {
            if(Host && !Started) ResetGuest();
            else Error=Host ? "Guest left the park." : "Host closed the lobby.";
            return;
        }
        if(kind!=Kind.Waiting && kind!=Kind.Playing) return;
        var p = new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
        float yaw=reader.ReadSingle();
        byte flags=reader.ReadByte();
        // Unity can return slightly negative Euler angles for rotations near zero.
        if(!(p.sqrMagnitude < 1000000f && yaw>=-360 && yaw<=360)) return;
        confirmed=true; lastSeen=now; Revision=serial;
        Remote=new Pose{
            position=p, yaw=yaw, riding=(flags&1)!=0, waving=(flags&2)!=0,
            canFight=(flags&4)!=0, guarding=(flags&8)!=0, swing=reader.ReadUInt32(),
            hostHP=reader.ReadByte(), guestHP=reader.ReadByte()
        };
        if(!Host && kind==Kind.Playing) Started=true;
    }

    void ResetGuest()
    {
        peer=null; peerId=0; confirmed=false; Revision=0; Remote=default;
    }

    void Send(IPEndPoint dest,Kind kind,ulong target,Pose pose)
    {
        writer.BaseStream.Position=0;
        writer.Write(Magic); writer.Write(localId); writer.Write(target);
        writer.Write(++sequence); writer.Write((byte)kind);
        writer.Write(pose.position.x); writer.Write(pose.position.y); writer.Write(pose.position.z);
        writer.Write(pose.yaw);
        writer.Write((byte)((pose.riding ? 1 : 0) | (pose.waving ? 2 : 0) |
            (pose.canFight ? 4 : 0) | (pose.guarding ? 8 : 0)));
        writer.Write(pose.swing);
        writer.Write(pose.hostHP);
        writer.Write(pose.guestHP);
        Buffer.BlockCopy(mac.ComputeHash(buffer,0,Payload),0,buffer,Payload,TagSize);
        try { udp.Send(buffer,buffer.Length,dest); }
        catch(SocketException) { } // An unavailable adapter must not block discovery on the others.
    }

    // Both players have already received the round result. A normal Leave
    // would send the winner back to solo before the room can be reopened.
    public void CloseRound()
    {
        peer=null;
        Dispose();
    }

    public void Dispose()
    {
        if(peer!=null && udp!=null)
            for(int i=0;i<3;i++) Send(peer,Kind.Leave,peerId,default);
        udp?.Close(); udp=null;
        writer.Dispose(); mac?.Dispose();
    }
}
