using System.Net;
using DaemonMC.Network.NetherNet;
using DaemonMC.Network.RakNet;
using DaemonMC.Utils;

namespace DaemonMC.Network
{
    internal static class PacketBatcher
    {
        private const int MaxBatchBytes = 512 * 1024;
        internal static volatile bool Enabled;
        private static readonly ParallelOptions FlushParallelism = new() { MaxDegreeOfParallelism = Environment.ProcessorCount };

        internal static void Queue(IPEndPoint ep, RakSession session, byte[] packet, bool immediate)
        {
            lock (session.Sync)
            {
                var pending = session.PendingBatch;
                if (pending.Length > 0 && pending.Length + packet.Length > MaxBatchBytes)
                {
                    FlushLocked(ep, session);
                }

                WriteVarInt(pending, (uint)packet.Length);
                pending.Write(packet, 0, packet.Length);

                if (immediate || !Enabled || !session.initCompression || session.isClient)
                {
                    FlushLocked(ep, session);
                }
            }
        }

        internal static void Flush(IPEndPoint ep, RakSession session)
        {
            lock (session.Sync)
            {
                FlushLocked(ep, session);
            }
        }

         internal static void FlushAll()
        {
            Parallel.ForEach(RakSessionManager.sessions, FlushParallelism, entry =>
            {
                if (entry.Value.PendingBatch.Length > 0)
                {
                    Flush(entry.Key, entry.Value);
                }
            });
        }

        private static void FlushLocked(IPEndPoint ep, RakSession session)
        {
            var pending = session.PendingBatch;
            if (pending.Length == 0) return;

            byte[] batch = pending.ToArray();
            pending.SetLength(0);

            byte[] finalPacket;
            if (session.initCompression)
            {
                byte[] body = DaemonMC.Compression switch
                {
                    CompressionTypes.ZLib => Compression.CompressZLib(batch),
                    CompressionTypes.Snappy => Compression.CompressSnappy(batch),
                    _ => batch,
                };
                finalPacket = new byte[body.Length + 1];
                finalPacket[0] = (byte)DaemonMC.Compression;
                Buffer.BlockCopy(body, 0, finalPacket, 1, body.Length);
            }
            else
            {
                finalPacket = batch;
            }

            if (ep is NetherNetEndPoint netherNetEp)
            {
                NetherNetTransport.Send(netherNetEp, finalPacket);
                return;
            }

            if (session.encryptor != null && session.encryptor.validated)
            {
                finalPacket = session.encryptor.Encrypt(finalPacket);
            }

            var encoder = PacketEncoderPool.Get(ep);
            new GamePacket { Payload = finalPacket }.EncodePacket(encoder);
        }

        private static void WriteVarInt(MemoryStream stream, uint value)
        {
            while (value >= 0x80)
            {
                stream.WriteByte((byte)(value | 0x80));
                value >>= 7;
            }
            stream.WriteByte((byte)value);
        }
    }
}
