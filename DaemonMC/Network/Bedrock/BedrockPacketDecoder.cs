using DaemonMC.Network.RakNet;
using DaemonMC.Utils;
using DaemonMC.Utils.Text;

namespace DaemonMC.Network.Bedrock
{
    public class BedrockPacketDecoder
    {
        public static void BedrockDecoder(PacketDecoder decoder)
        {
            var session = RakSessionManager.getSession(decoder.clientEp);

            if (session.encryptor != null)
            {
                decoder.buffer = session.encryptor.Decrypt(decoder.buffer);

                if (decoder.buffer == null) //decryption failed
                {
                    Server.RemovePlayer(session.EntityID);
                    RakSessionManager.deleteSession(decoder.clientEp, "Decryption failed");
                    PacketDecoderPool.Return(decoder);
                    return;
                }

                if (!session.encryptor.validated)
                {
                    session.encryptor.Validate(decoder.buffer, decoder.clientEp);
                }
            }

            if (session != null)
            {
                if (session.initCompression)
                {
                    CompressionTypes compression = (CompressionTypes)decoder.ReadByte();
                    if (compression != CompressionTypes.None)
                    {
                        var compressedData = decoder.buffer.Skip(decoder.readOffset).ToArray();
                        switch (compression)
                        {
                            case CompressionTypes.ZLib:
                                decoder.buffer = Compression.DecompressZLib(compressedData);
                                break;
                            case CompressionTypes.Snappy:
                                decoder.buffer = Compression.DecompressSnappy(compressedData);
                                break;
                        }
                        decoder.readOffset = 0;
                    }
                }
            }
            else
            {
                return;
            }

            while (decoder.readOffset < decoder.buffer.Length)
            {
                var size = decoder.ReadVarInt(); //packet size
                var startOffset = decoder.readOffset;

                var pkid = (Info.Bedrock)decoder.ReadVarInt();
                Log.packetIn(decoder.clientEp, pkid);

                switch (pkid)
                {
                    case Info.Bedrock.PlayStatus:
                        new PlayStatus().DecodePacket(decoder, PacketHandler.Client);
                        break;
                    case Info.Bedrock.PlayerAction:
                        new PlayerAction().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.RequestNetworkSettings:
                        new RequestNetworkSettings().DecodePacket(decoder, PacketHandler.Bedrock);
                        break;
                    case Info.Bedrock.NetworkSettings:
                        new NetworkSettings().DecodePacket(decoder, PacketHandler.Client);
                        break;
                    case Info.Bedrock.Login:
                        new Login().DecodePacket(decoder, PacketHandler.Bedrock);
                        break;
                    case Info.Bedrock.ClientToServerHandshake:
                        new ClientToServerHandshake().DecodePacket(decoder, PacketHandler.Bedrock);
                        break;
                    case Info.Bedrock.PacketViolationWarning:
                        new PacketViolationWarning().DecodePacket(decoder, PacketHandler.Bedrock);
                        break;
                    case Info.Bedrock.ClientCacheStatus:
                        new ClientCacheStatus().DecodePacket(decoder, PacketHandler.Bedrock);
                        break;
                    case Info.Bedrock.ResourcePacksInfo:
                        new ResourcePacksInfo().DecodePacket(decoder, PacketHandler.Client);
                        break;
                    case Info.Bedrock.ResourcePackClientResponse:
                        new ResourcePackClientResponse().DecodePacket(decoder, PacketHandler.Bedrock);
                        break;
                    case Info.Bedrock.ResourcePackStack:
                        new ResourcePackStack().DecodePacket(decoder, PacketHandler.Client);
                        break;
                    case Info.Bedrock.RequestChunkRadius:
                        new RequestChunkRadius().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.SubChunkRequest:
                        new SubChunkRequest().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.MovePlayer:
                        new MovePlayer().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.ServerboundLoadingScreen:
                        new ServerboundLoadingScreen().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.Interact:
                        new Interact().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.TextMessage:
                        new TextMessage().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.PlayerAuthInput:
                        new PlayerAuthInput().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.PlayerSkin:
                        new PlayerSkin().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.ResourcePackChunkRequest:
                        new ResourcePackChunkRequest().DecodePacket(decoder, PacketHandler.Bedrock);
                        break;
                    case Info.Bedrock.CommandRequest:
                        new CommandRequest().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.BossEvent:
                        new BossEvent().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.MapInfoRequest:
                        new MapInfoRequest().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.SetLocalPlayerAsInitialized:
                        new SetLocalPlayerAsInitialized().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.EmoteList:
                        new EmoteList().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.Emote:
                        new Emote().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.Animate:
                        new Animate().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.InventoryTransaction:
                        new InventoryTransaction().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.ModalFormResponse:
                        new ModalFormResponse().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.ContainerClose:
                        new ContainerClose().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.MobEquipment:
                        new MobEquipment().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.ItemStackRequest:
                        new ItemStackRequest().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.ClientMovementPredictionSync:
                        new ClientMovementPredictionSync().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.SetPlayerInventoryOptions:
                        new SetPlayerInventoryOptions().DecodePacket(decoder);
                        break;
                    case Info.Bedrock.Disconnect:
                        new Disconnect().DecodePacket(decoder, PacketHandler.Client);
                        break;


                    default:
                        Log.error($"[Server] Unknown Bedrock packet: {pkid}");
                        ToDataTypes.HexDump(decoder.buffer, decoder.buffer.Length);
                        break;
                }

                int expectedOffset = startOffset + size;
                if (decoder.readOffset < expectedOffset)
                {
                    Log.warn($"{expectedOffset - decoder.readOffset} bytes left while reading {pkid}.");
                }
                else if (decoder.readOffset > expectedOffset)
                {
                    Log.warn($"Read {decoder.readOffset - expectedOffset} bytes past the end of {pkid}.");
                }
                decoder.readOffset = expectedOffset;
            }

            PacketDecoderPool.Return(decoder);
        }
    }
}
