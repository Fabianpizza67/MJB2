#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using System;
using System.Runtime.InteropServices;
using Unity.Collections;
using Unity.Jobs;
using Unity.Networking.Transport;
using UnityEngine;

namespace CityGame.Network.Sockets
{
    /// <summary>A plain IPv4 UDP socket for Unity Transport that does not mind when somebody at the other side is suddenly gone. See ServerSockets.</summary>
    public unsafe struct WindowsUdpInterface : INetworkInterface
    {
        private const string Library = "ws2_32.dll";
        private const int Ipv4 = 2;
        private const int Datagram = 2;
        private const int Udp = 17;
        private const uint Overlapped = 0x01;
        private const uint NotInherited = 0x80;
        private const uint NonBlocking = 0x8004667E;
        private const uint ReportUnreachable = 0x9800000C;
        private const int SocketLevel = 0xFFFF;
        private const int ReceiveBuffer = 0x1002;
        private const int SendBuffer = 0x1001;
        private const int BufferBytes = 1024 * 1024;
        private const int WouldBlock = 10035;
        private const int LargestPacket = 2048;

        /// <summary>Not more errors in one update than this, so a broken socket cannot hold up the game.</summary>
        private const int MostErrors = 256;

        private const int Failed = -1;

        [StructLayout(LayoutKind.Sequential)]
        private struct Address
        {
            public ushort family;
            public byte portHigh;
            public byte portLow;
            public fixed byte ip[4];
            public fixed byte zero[8];
        }

        private struct State
        {
            public IntPtr socket;
            public NetworkEndpoint local;
        }

        private NativeArray<State> state;

        [DllImport(Library)] private static extern int WSAStartup(ushort version, byte* data);
        [DllImport(Library)] private static extern int WSACleanup();
        [DllImport(Library)] private static extern int WSAGetLastError();
        [DllImport(Library)] private static extern IntPtr WSASocketW(int family, int type, int protocol, IntPtr info, uint group, uint flags);
        [DllImport(Library)] private static extern int WSAIoctl(IntPtr socket, uint code, uint* input, int inputSize, void* output, int outputSize, uint* returned, IntPtr overlapped, IntPtr routine);
        [DllImport(Library)] private static extern int ioctlsocket(IntPtr socket, uint command, uint* value);
        [DllImport(Library)] private static extern int setsockopt(IntPtr socket, int level, int option, int* value, int size);
        [DllImport(Library)] private static extern int bind(IntPtr socket, Address* address, int size);
        [DllImport(Library)] private static extern int getsockname(IntPtr socket, Address* address, int* size);
        [DllImport(Library)] private static extern int recvfrom(IntPtr socket, byte* data, int size, int flags, Address* from, int* fromSize);
        [DllImport(Library)] private static extern int sendto(IntPtr socket, byte* data, int size, int flags, Address* to, int toSize);
        [DllImport(Library)] private static extern int closesocket(IntPtr socket);

        public NetworkEndpoint LocalEndpoint => state.IsCreated ? state[0].local : default;

        public int Initialize(ref NetworkSettings settings, ref int packetPadding)
        {
            byte* data = stackalloc byte[512];
            if (WSAStartup(0x0202, data) != 0)
            {
                return Failed;
            }
            state = new NativeArray<State>(1, Allocator.Persistent);
            return 0;
        }

        public void Dispose()
        {
            if (state.IsCreated)
            {
                Close();
                state.Dispose();
                WSACleanup();
            }
        }

        private void Close()
        {
            State now = state[0];
            if (now.socket != IntPtr.Zero)
            {
                closesocket(now.socket);
                state[0] = default;
            }
        }

        public int Bind(NetworkEndpoint endpoint)
        {
            Close();
            if (endpoint.Family != NetworkFamily.Ipv4)
            {
                return Failed;
            }
            IntPtr socket = WSASocketW(Ipv4, Datagram, Udp, IntPtr.Zero, 0, Overlapped | NotInherited);
            if (socket == new IntPtr(-1))
            {
                Debug.LogError("The UDP socket could not be made (error " + WSAGetLastError() + ").");
                return Failed;
            }
            uint yes = 1;
            uint no = 0;
            uint returned = 0;
            int size = BufferBytes;
            setsockopt(socket, SocketLevel, ReceiveBuffer, &size, sizeof(int));
            setsockopt(socket, SocketLevel, SendBuffer, &size, sizeof(int));
            Address address = ToAddress(endpoint);
            int length = sizeof(Address);
            if (WSAIoctl(socket, ReportUnreachable, &no, sizeof(uint), null, 0, &returned, IntPtr.Zero, IntPtr.Zero) != 0
                || ioctlsocket(socket, NonBlocking, &yes) != 0 || bind(socket, &address, sizeof(Address)) != 0 || getsockname(socket, &address, &length) != 0)
            {
                Debug.LogError("The UDP port " + endpoint.Port + " could not be opened (error " + WSAGetLastError() + ").");
                closesocket(socket);
                return Failed;
            }
            state[0] = new State { socket = socket, local = ToEndpoint(address) };
            return 0;
        }

        public int Listen()
        {
            return 0;
        }

        public JobHandle ScheduleReceive(ref ReceiveJobArguments arguments, JobHandle dep)
        {
            dep.Complete();
            IntPtr socket = state[0].socket;
            if (socket == IntPtr.Zero)
            {
                return default;
            }
            PacketsQueue queue = arguments.ReceiveQueue;
            byte* data = stackalloc byte[LargestPacket];
            int errors = 0;
            // What does not fit waits in the buffer of the socket until the next update.
            while (queue.Count < queue.Capacity && errors < MostErrors)
            {
                Address from = default;
                int fromSize = sizeof(Address);
                int count = recvfrom(socket, data, LargestPacket, 0, &from, &fromSize);
                if (count < 0)
                {
                    if (WSAGetLastError() == WouldBlock)
                    {
                        break;
                    }
                    errors++;
                    continue;
                }
                if (count == 0)
                {
                    errors++;
                    continue;
                }
                if (!queue.EnqueuePacket(out PacketProcessor packet))
                {
                    break;
                }
                packet.EndpointRef = ToEndpoint(from);
                if (count > packet.BytesAvailableAtEnd)
                {
                    packet.Drop();
                    continue;
                }
                packet.AppendToPayload(data, count);
            }
            return default;
        }

        public JobHandle ScheduleSend(ref SendJobArguments arguments, JobHandle dep)
        {
            dep.Complete();
            IntPtr socket = state[0].socket;
            if (socket == IntPtr.Zero)
            {
                return default;
            }
            PacketsQueue queue = arguments.SendQueue;
            int count = queue.Count;
            for (int i = 0; i < count; i++)
            {
                PacketProcessor packet = queue[i];
                if (packet.Length <= 0)
                {
                    continue;
                }
                Address to = ToAddress(packet.EndpointRef);
                // A packet that cannot be sent is a lost packet; the layers above know what to do with that.
                sendto(socket, (byte*)packet.GetUnsafePayloadPtr() + packet.Offset, packet.Length, 0, &to, sizeof(Address));
            }
            return default;
        }

        private static Address ToAddress(NetworkEndpoint endpoint)
        {
            Address address = default;
            address.family = Ipv4;
            address.portHigh = (byte)(endpoint.Port >> 8);
            address.portLow = (byte)(endpoint.Port & 0xFF);
            NativeArray<byte> raw = endpoint.GetRawAddressBytes();
            for (int i = 0; i < 4 && i < raw.Length; i++)
            {
                address.ip[i] = raw[i];
            }
            raw.Dispose();
            return address;
        }

        private static NetworkEndpoint ToEndpoint(Address address)
        {
            NetworkEndpoint endpoint = NetworkEndpoint.AnyIpv4;
            NativeArray<byte> raw = new NativeArray<byte>(4, Allocator.Temp);
            for (int i = 0; i < 4; i++)
            {
                raw[i] = address.ip[i];
            }
            endpoint.SetRawAddressBytes(raw, NetworkFamily.Ipv4);
            raw.Dispose();
            endpoint.Port = (ushort)((address.portHigh << 8) | address.portLow);
            return endpoint;
        }
    }
}
#endif
