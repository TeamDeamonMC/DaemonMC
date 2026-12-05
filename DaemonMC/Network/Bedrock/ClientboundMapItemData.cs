using System.Numerics;
using DaemonMC.Utils.Game;

namespace DaemonMC.Network.Bedrock
{
    public class ClientboundMapItemData : Packet
    {
        public override int Id => (int) Info.Bedrock.ClientboundMapItemData;

        private const uint TextureUpdate = 0x02;
        private const uint DecorationUpdate = 0x04;
        private const uint CreationUpdate = 0x08;

        public long MapId { get; set; }
        public byte Dimension { get; set; } = 0;
        public bool IsLocked { get; set; } = false;
        public Vector3 Origin { get; set; } = Vector3.Zero;
        public long[] CreationMapIds { get; set; } = Array.Empty<long>();
        public byte Scale { get; set; } = 0;
        public bool UpdateDecorations { get; set; } = false;
        public List<MapTrackedObject> TrackedObjects { get; set; } = new();
        public List<MapDecoration> Decorations { get; set; } = new();
        public int Width { get; set; } = 128;
        public int Height { get; set; } = 128;
        public int XOffset { get; set; } = 0;
        public int YOffset { get; set; } = 0;
        public uint[] Pixels { get; set; } = Array.Empty<uint>();

        protected override void Decode(PacketDecoder decoder)
        {

        }

        protected override void Encode(PacketEncoder encoder)
        {
            bool hasTexture = Pixels.Length > 0;
            bool hasCreation = CreationMapIds.Length > 0;
            bool hasDecorations = UpdateDecorations || Decorations.Count > 0 || TrackedObjects.Count > 0;

            encoder.WriteSignedVarLong(MapId);

            if (encoder.protocolVersion >= Info.v1_26_40)
            {
                encoder.WriteByte(Dimension);
                encoder.WriteBool(IsLocked);
                encoder.WriteSignedVarInt((int)Origin.X);
                encoder.WriteSignedVarInt((int)Origin.Y);
                encoder.WriteSignedVarInt((int)Origin.Z);

                encoder.WriteBool(hasCreation);
                if (hasCreation) encoder.WriteCreationIds(CreationMapIds);

                encoder.WriteBool(true); // scale
                encoder.WriteByte(Scale);

                var paired = Decorations.Select((_, i) => i < TrackedObjects.Count ? TrackedObjects[i] : MapTrackedObject.None()).ToList();
                encoder.WriteBool(hasDecorations);
                if (hasDecorations) encoder.WriteTrackedObjects(paired, true);
                encoder.WriteBool(hasDecorations);
                if (hasDecorations) encoder.WriteDecorations(Decorations, true);

                foreach (var value in new[] { Width, Height, XOffset, YOffset })
                {
                    encoder.WriteBool(hasTexture);
                    if (hasTexture) encoder.WriteSignedVarInt(value);
                }

                encoder.WriteBool(hasTexture);
                if (hasTexture)
                {
                    encoder.WriteVarInt((uint)Pixels.Length);
                    foreach (var pixel in Pixels)
                    {
                        encoder.WriteInt(unchecked((int)pixel));
                    }
                }
            }
            else
            {
                uint flags = (hasTexture ? TextureUpdate : 0) | (hasDecorations ? DecorationUpdate : 0) | (hasCreation ? CreationUpdate : 0);
                encoder.WriteVarInt(flags);
                encoder.WriteByte(Dimension);
                encoder.WriteBool(IsLocked);
                encoder.WriteSignedVarInt((int)Origin.X);
                encoder.WriteSignedVarInt((int)Origin.Y);
                encoder.WriteSignedVarInt((int)Origin.Z);

                if (hasCreation)
                {
                    encoder.WriteCreationIds(CreationMapIds);
                }
                if (flags != 0)
                {
                    encoder.WriteByte(Scale);
                }
                if (hasDecorations)
                {
                    encoder.WriteTrackedObjects(TrackedObjects, false);
                    encoder.WriteDecorations(Decorations, false);
                }
                if (hasTexture)
                {
                    encoder.WriteSignedVarInt(Width);
                    encoder.WriteSignedVarInt(Height);
                    encoder.WriteSignedVarInt(XOffset);
                    encoder.WriteSignedVarInt(YOffset);
                    encoder.WriteVarInt((uint)Pixels.Length);
                    foreach (var pixel in Pixels)
                    {
                        encoder.WriteVarInt(pixel);
                    }
                }
            }
        }
    }
}
