namespace DaemonMC.Network.Bedrock
{
    public class MapInfoRequest : Packet
    {
        public override int Id => (int) Info.Bedrock.MapInfoRequest;
        private const int MaxPixels = 128 * 128;
        public long MapId { get; set; }
        public List<(uint Color, ushort Index)> ClientPixels { get; set; } = new();

        protected override void Decode(PacketDecoder decoder)
        {
            MapId = decoder.ReadSignedVarLong();

            int count = decoder.ReadInt();
            if (count < 0 || count > MaxPixels)
            {
                return;
            }
            for (int i = 0; i < count; i++)
            {
                uint color = unchecked((uint)decoder.ReadInt());
                ushort index = decoder.ReadShort();
                ClientPixels.Add((color, index));
            }
        }

        protected override void Encode(PacketEncoder encoder)
        {
            encoder.WriteSignedVarLong(MapId);
            encoder.WriteInt(ClientPixels.Count);
            foreach (var (color, index) in ClientPixels)
            {
                encoder.WriteInt(unchecked((int)color));
                encoder.WriteShort(index);
            }
        }
    }
}
