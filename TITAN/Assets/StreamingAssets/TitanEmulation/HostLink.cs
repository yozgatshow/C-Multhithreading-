using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Antmicro.Renode.Peripherals.Titan
{
    internal enum HostRequest : byte
    {
        Closed = 0,
        Step = 1,
        Reset = 2,
    }

    /// <summary>
    /// Client end of the connection to TITAN. The simulation listens on the loopback interface and Renode connects to it,
    /// so the emulator never opens a port of its own. Counterpart: Assets/Titan/Emulation/Bridge/BridgeProtocol.cs.
    /// Frames are: u32 length of what follows, u8 type, payload. Everything is little-endian.
    /// </summary>
    internal sealed class HostLink : IDisposable
    {
        public const ushort ProtocolVersion = 1;

        private const uint Magic = 0x4E415454; // "TTAN"
        private const int MaxFrame = 4096;
        private const byte Hello = 0x10;
        private const byte Welcome = 0x04;

        private readonly TcpClient client;
        private readonly NetworkStream stream;
        private readonly byte[] input = new byte[MaxFrame];
        private readonly MemoryStream output = new MemoryStream(MaxFrame);
        private readonly BinaryWriter writer;

        private HostLink(TcpClient client)
        {
            this.client = client;
            client.NoDelay = true;
            stream = client.GetStream();
            writer = new BinaryWriter(output);
            Reader = new BinaryReader(new MemoryStream(input));
        }

        /// <summary>Positioned at the payload of the frame returned by the last <see cref="Receive"/>.</summary>
        public BinaryReader Reader { get; }

        /// <summary>Length of one simulation step, µs. Chosen by the host.</summary>
        public uint StepMicroseconds { get; private set; }

        public static HostLink Connect(int port, string token)
        {
            var client = new TcpClient();
            client.Connect(IPAddress.Loopback, port);
            var link = new HostLink(client);

            var hello = link.BeginFrame(Hello);
            hello.Write(Magic);
            hello.Write(ProtocolVersion);
            hello.Write((byte)token.Length);
            hello.Write(Encoding.ASCII.GetBytes(token));
            link.SendFrame();

            if(link.ReceiveType() != Welcome)
            {
                link.Dispose();
                throw new InvalidOperationException("TITAN refused the connection.");
            }
            link.StepMicroseconds = link.Reader.ReadUInt32();
            return link;
        }

        public BinaryWriter BeginFrame(byte type)
        {
            output.SetLength(0);
            writer.Write(0u);
            writer.Write(type);
            return writer;
        }

        public void SendFrame()
        {
            writer.Flush();
            var length = (int)output.Length;
            output.Position = 0;
            writer.Write((uint)(length - sizeof(uint)));
            writer.Flush();
            stream.Write(output.GetBuffer(), 0, length);
        }

        /// <summary>Blocks until the host asks for something. A closed or broken connection reads as Closed.</summary>
        public HostRequest Receive()
        {
            var type = ReceiveType();
            return type == (byte)HostRequest.Step || type == (byte)HostRequest.Reset ? (HostRequest)type : HostRequest.Closed;
        }

        public void Dispose()
        {
            client.Dispose();
        }

        private byte ReceiveType()
        {
            try
            {
                if(!ReadExactly(sizeof(uint)))
                {
                    return 0;
                }
                var length = BitConverter.ToUInt32(input, 0);
                if(length < 1 || length > MaxFrame || !ReadExactly((int)length))
                {
                    return 0;
                }
                Reader.BaseStream.Position = 0;
                return Reader.ReadByte();
            }
            catch(IOException)
            {
                return 0;
            }
        }

        private bool ReadExactly(int count)
        {
            var received = 0;
            while(received < count)
            {
                var chunk = stream.Read(input, received, count - received);
                if(chunk == 0)
                {
                    return false;
                }
                received += chunk;
            }
            return true;
        }
    }
}
