using System;
using NUnit.Framework;
using Titan.Emulation.Serial;
using Titan.Simulation.Control;

namespace Titan.Tests.Emulation
{
    public sealed class SerialLinkTests
    {
        /// <summary>Recorded from the firmware running in Renode.</summary>
        private static readonly byte[] RecordedHello = Convert.FromBase64String("pRmBAQDoAwB6AwpUSVRBTi1KT0lOVCAwLjEuMBex");

        [Test]
        public void RecordedHello_IsUnderstood()
        {
            var parser = new SerialFrameParser();
            Assert.That(Feed(parser, RecordedHello, RecordedHello.Length), Is.EqualTo(1));
            Assert.That(parser.Type, Is.EqualTo(McuFrameType.Hello));
            Assert.That(McuProtocol.TryReadHello(parser.Payload, parser.Length, out McuIdentity identity), Is.True);
            Assert.That(identity.ProtocolVersion, Is.EqualTo(1));
            Assert.That(identity.ControlRateHz, Is.EqualTo(1000));
            Assert.That(identity.CoreClockHz, Is.EqualTo(168_000_000));
            Assert.That(identity.Name, Is.EqualTo("TITAN-JOINT 0.1.0"));
        }

        [Test]
        public void EveryDamagedByte_IsDetected_AndTheNextFrameGetsThrough()
        {
            var frame = new byte[McuProtocol.MaxFrame];
            int length = McuProtocol.WriteSetTarget(frame, JointTarget.Position(0.7, 1.5));
            for (int position = 2; position < length; position++)
            {
                var parser = new SerialFrameParser();
                var damaged = (byte[])frame.Clone();
                damaged[position] ^= 0x10;
                Assert.That(Feed(parser, damaged, length), Is.Zero, "Byte " + position);
                Assert.That(parser.RejectedFrames, Is.EqualTo(1));
                Assert.That(Feed(parser, frame, length), Is.EqualTo(1));
            }
        }

        [Test]
        public void ImpossibleLength_IsRejected()
        {
            var parser = new SerialFrameParser();
            Feed(parser, new byte[] { McuProtocol.StartByte, McuProtocol.MaxPayload + 1 }, 2);
            Assert.That(parser.RejectedFrames, Is.EqualTo(1));
        }

        [Test]
        public void SerialLine_IsAsSlowAs115200Baud()
        {
            var line = new SerialLine(115200, 256);
            var buffer = new byte[256];
            line.Enqueue(buffer, 0, 200);

            int transferred = 0;
            for (int milliseconds = 0; milliseconds < 10; milliseconds++)
            {
                transferred += line.Transfer(0.001, buffer, 0);
            }

            // 11 520 bytes per second.
            Assert.That(transferred, Is.EqualTo(115));
        }

        [Test]
        public void IdleSerialLine_DoesNotSaveUpTime()
        {
            var line = new SerialLine(115200, 256);
            var buffer = new byte[256];
            Assert.That(line.Transfer(1.0, buffer, 0), Is.Zero);
            line.Enqueue(buffer, 0, 100);
            Assert.That(line.Transfer(0.001, buffer, 0), Is.EqualTo(11));
        }

        private static int Feed(SerialFrameParser parser, byte[] data, int length)
        {
            int frames = 0;
            for (int i = 0; i < length; i++)
            {
                frames += parser.Push(data[i]) ? 1 : 0;
            }

            return frames;
        }
    }
}
