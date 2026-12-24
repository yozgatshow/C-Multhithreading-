using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Titan.Emulation;
using Titan.Emulation.Bridge;
using Titan.Emulation.Renode;

namespace Titan.Tests.Emulation
{
    /// <summary>The connection rules, checked with a stand-in for the emulator.</summary>
    public sealed class LockStepServerTests
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

        [Test]
        public void ClientWithoutTheToken_IsTurnedAway_AndTheRealOneStillGetsIn()
        {
            using (var server = new LockStepServer(0.001))
            {
                Task accept = server.AcceptAsync(Timeout, CancellationToken.None);
                using (TcpClient intruder = SayHello(server.Port, new string('0', server.Token.Length)))
                {
                    Assert.That(ReadByte(intruder), Is.EqualTo(-1), "The connection must be closed.");
                }

                using (TcpClient emulator = SayHello(server.Port, server.Token))
                {
                    Assert.That(ReadByte(emulator), Is.EqualTo(5), "Length of the welcome frame.");
                    Assert.That(accept.Wait(Timeout), Is.True);
                }
            }
        }

        [Test]
        public void SilentClient_DoesNotBlockTheServerForEver()
        {
            using (var server = new LockStepServer(0.001))
            using (var client = new TcpClient())
            {
                Task accept = server.AcceptAsync(TimeSpan.FromSeconds(1), CancellationToken.None);
                client.Connect(IPAddress.Loopback, server.Port);
                var failure = Assert.Throws<AggregateException>(() => accept.Wait(Timeout));
                Assert.That(failure.InnerException, Is.TypeOf<EmulationException>());
            }
        }

        [Test]
        public void StepLength_MustBeAWholeNumberOfMicroseconds()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new LockStepServer(0.0000015));
        }

        [Test]
        public void ScriptPath_WithBlanks_IsEscapedForTheRenodeConsole()
        {
            string path = Path.Combine(Path.GetTempPath(), "Öykü Yılmaz (1)", "a.resc");
            string expected = path.Replace(Path.DirectorySeparatorChar, '/').Replace(" ", "\\ ");
            Assert.That(RenodeProcess.EscapePath(path), Is.EqualTo(expected));
        }

        [Test]
        public void ConfiguredPathThatLeadsNowhere_IsReported()
        {
            Assert.Throws<EmulationException>(() => RenodeInstallation.Find(Path.Combine(Path.GetTempPath(), "no-renode-here")));
        }

        private static TcpClient SayHello(int port, string token)
        {
            var client = new TcpClient();
            client.Connect(IPAddress.Loopback, port);
            client.ReceiveTimeout = (int)Timeout.TotalMilliseconds;
            var writer = new BinaryWriter(client.GetStream());
            writer.Write((uint)(1 + 4 + 2 + 1 + token.Length));
            writer.Write((byte)0x10);
            writer.Write(0x4E415454u);
            writer.Write((ushort)1);
            writer.Write((byte)token.Length);
            writer.Write(Encoding.ASCII.GetBytes(token));
            writer.Flush();
            return client;
        }

        private static int ReadByte(TcpClient client)
        {
            try
            {
                return client.GetStream().ReadByte();
            }
            catch (IOException)
            {
                return -1;
            }
        }
    }
}
