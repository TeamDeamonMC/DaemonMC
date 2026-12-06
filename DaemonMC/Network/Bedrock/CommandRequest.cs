namespace DaemonMC.Network.Bedrock
{
    public class CommandRequest : Packet
    {
        public override int Id => (int) Info.Bedrock.CommandRequest;

        public string Command { get; set; } = "";
        public string OriginType { get; set; } = "player";
        public Guid CommandUUID { get; set; } = Guid.Empty;
        public string RequestId { get; set; } = "";
        public long PlayerId { get; set; } = 0;
        public bool Internal { get; set; } = false;
        public string Version { get; set; } = "";

        private static readonly string[] LegacyOriginTypes = ["player", "block", "minecartblock", "devconsole", "test", "automationplayer", "clientautomation", "dedicatedserver", "entity", "virtual", "gameargument", "entityserver"];

        protected override void Decode(PacketDecoder decoder)
        {
            Command = decoder.ReadString();
            if (decoder.protocolVersion >= Info.v1_21_130)
            {
                OriginType = decoder.ReadString();
                CommandUUID = decoder.ReadUUID();
                RequestId = decoder.ReadString();
                PlayerId = decoder.ReadLong();
                Internal = decoder.ReadBool();
                Version = decoder.ReadString();
            }
            else
            {
                int type = decoder.ReadSignedVarInt();
                OriginType = type >= 0 && type < LegacyOriginTypes.Length ? LegacyOriginTypes[type] : type.ToString();
                CommandUUID = decoder.ReadUUID();
                RequestId = decoder.ReadString();
                if (type == 3 || type == 4)
                {
                    PlayerId = decoder.ReadSignedVarLong();
                }
                Internal = decoder.ReadBool();
                Version = decoder.ReadSignedVarInt().ToString();
            }
        }

        protected override void Encode(PacketEncoder encoder)
        {

        }
    }
}
