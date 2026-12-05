using System.Net;
using System.Numerics;
using DaemonMC.Blocks;
using DaemonMC.Entities;
using DaemonMC.Forms;
using DaemonMC.Level;
using DaemonMC.Network;
using DaemonMC.Network.Bedrock;
using DaemonMC.Network.Enumerations;
using DaemonMC.Network.Handler;
using DaemonMC.Network.RakNet;
using DaemonMC.Plugin;
using DaemonMC.Utils;
using DaemonMC.Utils.Game;
using DaemonMC.Utils.Text;
using Newtonsoft.Json;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace DaemonMC
{
    public class Player
    {
        private PlayerUtils _player;
        public string Username { get; set; } = "";
        public string NameTag { get; set; } = "";
        public Skin Skin { get; set; } = new Skin();
        public Guid UUID { get; set; } = new Guid();
        public string XUID { get; set; }
        public int GameMode { get; set; } = 0;
        public long EntityID { get; set; }
        internal long dataValue { get; set; }
        public long Tick { get; set; }
        public Vector3 Position { get; set; } = new Vector3(0, 100, 0);
        public Vector2 Rotation { get; set; } = new Vector2(0, 0);
        public float HeadRotation { get; set; } = 0;
        public bool onGround { get; set; }
        public int drawDistance { get; set; }
        public IPEndPoint ep { get; set; }
        public World CurrentWorld { get; set; }
        public AttributesValues Attributes { get; set; } = new AttributesValues(0.1f);
        public Dictionary<ActorData, Metadata> Metadata { get; set; } = new Dictionary<ActorData, Metadata>();
        public List<AuthInputData> InputData { get; set; } = new List<AuthInputData>();
        public List<AbilitiesData> Abilities { get; set; } = new List<AbilitiesData>() { new AbilitiesData(1, 262143, new PermissionSet(), 0.05f, 0.1f, 0.1f) };
        public PlayerInventory Inventory { get; set; }
        public Dictionary<Effects, bool> AllEffects { get; set; } = new Dictionary<Effects, bool>();
        public bool Spawned { get; set; } = false;
        public bool HaveBossBar { get; set; } = false;
        private int LastChunkX = 0;
        private int LastChunkZ = 0;
        internal Dictionary<long, MovementSync.MoveState> SentMovement { get; } = new();
        internal World? SentMovementWorld { get; set; }
        internal bool MoveOnGround { get; set; }

        private sealed record PlayerListCache(Skin Skin, string Username, string XUID, byte[] Bytes);
        private readonly System.Collections.Concurrent.ConcurrentDictionary<int, PlayerListCache> playerListCache = new();

        internal void SendPlayerListEntry(Player to)
        {
            var packet = new PlayerList
            {
                UUID = UUID,
                EntityId = EntityID,
                Username = Username,
                XUID = XUID,
                Skin = Skin
            };
            var encoder = PacketEncoderPool.Get(to);
            int protocol = encoder.protocolVersion;
            var skin = Skin;
            if (!playerListCache.TryGetValue(protocol, out var cached) || cached.Skin != skin || cached.Username != Username || cached.XUID != XUID)
            {
                cached = new PlayerListCache(skin, Username, XUID, packet.Serialize(protocol));
                playerListCache[protocol] = cached;
            }
            packet.EncodeSerialized(encoder, cached.Bytes);
        }

        public bool CanSee(Player other)
        {
            lock (SentMovement)
            {
                return SentMovementWorld == other.CurrentWorld && SentMovement.ContainsKey(other.EntityID);
            }
        }

        public void SendToViewers(Packet packet, bool includeSelf = true)
        {
            var world = CurrentWorld;
            if (world == null) return;
            var serialized = new Dictionary<int, byte[]>(1);
            foreach (var other in world.OnlinePlayers.Values.ToArray())
            {
                if (other == this ? !includeSelf : !other.CanSee(this)) continue;
                World.SendSerialized(packet, other, serialized);
            }
        }

        public Player()
        {
            _player = new PlayerUtils(this);
            Inventory = new PlayerInventory(this);
        }

        internal void spawn()
        {
            _player.SendStartGame();
            SendGameRules();
            UpdateAttributes();
            SendMetadata(true);
            SendAbilities();
            CurrentWorld.AddPlayer(this);
            SendHud(HudElements.AirBubbles, false); //tempfix for bubbles. todo fix
        }

        public void Send(Packet packet)
        {
            PacketEncoder encoder = PacketEncoderPool.Get(this);
            packet.EncodePacket(encoder);
        }

        public void SendPlayStatus(int status)
        {
            var packet = new PlayStatus
            {
                Status = status,
            };
            Send(packet);
        }

        public void UpdateChunkRadius(int radius)
        {
            drawDistance = radius;
            var packet = new ChunkRadiusUpdated
            {
                Radius = drawDistance,
            };
            Send(packet);
        }

        public void UpdateAttributes()
        {
            var packet = new UpdateAttributes
            {
                EntityId = EntityID,
                Attributes = new List<AttributeValue> { Attributes.Movement_speed() },
                Tick = Tick
            };
            Send(packet);
        }

        public void SendMetadata(bool broadcast = true)
        {
            if (dataValue == 0)
            {
                NameTag = Username;
                Metadata[ActorData.NAME] = new Metadata(Username);
                Metadata[ActorData.NAMETAG_ALWAYS_SHOW] = new Metadata((byte) 1);
                SetFlag(ActorFlags.CAN_SHOW_NAME, true);
                SetFlag(ActorFlags.HAS_COLLISION, true);
                SetFlag(ActorFlags.HAS_GRAVITY, true);
                SetFlag(ActorFlags.FIRE_IMMUNE, true);
            }

            Metadata[ActorData.RESERVED_0] = new Metadata(dataValue);

            var packet = new SetActorData
            {
                EntityId = EntityID,
                Metadata = Metadata,
                Tick = Tick
            };

            if (broadcast)
            {
                SendToViewers(packet);
            }
            else
            {
                Send(packet);
            }
        }

        public void SendGameRules()
        {
            var packet = new GameRulesChanged
            {
                GameRules = CurrentWorld.GameRules
            };
            Send(packet);
        }

        public void Kick(string msg)
        {
            _ = Task.Run(async () => {
                await Task.Delay(500);
                var packet = new Disconnect
                {
                    Message = msg
                };
                Send(packet);
                await Task.Delay(500);
                PacketEncoder encoder2 = PacketEncoderPool.Get(this);
                var packet2 = new RakDisconnect
                {
                };
                packet2.EncodePacket(encoder2);
                Server.RemovePlayer(EntityID);
                RakSessionManager.deleteSession(ep);
            });
        }

        public void SendMessage(string message)
        {
            var packet = new TextMessage
            {
                MessageType = 0,
                Message = message
            };
            Send(packet);
        }

        public void SendChatMessage(string message, string from)
        {
            var packet = new TextMessage
            {
                MessageType = 1,
                Message = message,
                Username = from
            };
            Send(packet);
        }

        public void SendPopup(string message)
        {
            var packet = new TextMessage
            {
                MessageType = 3,
                Message = message
            };
            Send(packet);
        }

        public void SendJukeboxPopup(string message)
        {
            var packet = new TextMessage
            {
                MessageType = 4,
                Message = message
            };
            Send(packet);
        }

        public void SendTip(string message)
        {
            var packet = new TextMessage
            {
                MessageType = 5,
                Message = message
            };
            Send(packet);
        }

        public void SendTitle(string title, string subtitle = "", int fadeInTime = 1, int stayTime = 1, int fadeOutTime = 1)
        {
            var packet = new SetTitle
            {
                Type = 2,
                Text = title,
                FadeIn = fadeInTime * 20,
                Stay = stayTime * 20,
                FadeOut = fadeOutTime * 20,
                XUID = XUID
            };
            Send(packet);

            if (subtitle != "")
            {
                var packet2 = new SetTitle
                {
                    Type = 3,
                    Text = subtitle,
                    FadeIn = fadeInTime * 20,
                    Stay = stayTime * 20,
                    FadeOut = fadeOutTime * 20,
                    XUID = XUID
                };
                Send(packet2);
            }
        }

        public void SendActionBarTitle(string title, int fadeInTime = 1, int stayTime = 1, int fadeOutTime = 1)
        {
            var packet = new SetTitle
            {
                Type = 4,
                Text = title,
                FadeIn = fadeInTime * 20,
                Stay = stayTime * 20,
                FadeOut = fadeOutTime * 20,
                XUID = XUID
            };
            Send(packet);
        }

        public void ClearTitle()
        {
            var packet = new SetTitle
            {
                Type = 0,
                XUID = XUID
            };
            Send(packet);
        }

        public void Teleport(Vector3 position)
        {
            _ = TeleportAsync(position);
        }

        public void ResendChunk(int chunkX, int chunkZ) => _player.ResendChunk(chunkX, chunkZ);

        public void ResendChunks() => _player.ResendChunks();

        public async Task TeleportAsync(Vector3 position, int timeoutSeconds = 5)
        {
            var world = CurrentWorld;
            int chunkX = (int)Math.Floor(position.X / 16.0);
            int chunkZ = (int)Math.Floor(position.Z / 16.0);

            int landingSubChunk = world.GetLandingSubChunk(position);
            bool waitForChunk = !_player.ClientHasChunk(chunkX, chunkZ);
            bool wasImmobile = (dataValue & (1L << (int)ActorFlags.NOAI)) != 0;

            Task<bool>? arrival = null;
            if (waitForChunk)
            {
                arrival = _player.WaitForSubChunk(chunkX, landingSubChunk, chunkZ, TimeSpan.FromSeconds(timeoutSeconds));
                if (!wasImmobile)
                {
                    SetFlag(ActorFlags.NOAI, true);
                    SendMetadata(true);
                }
            }

            Position = position;
            LastChunkX = chunkX;
            LastChunkZ = chunkZ;
            Send(new MovePlayer
            {
                ActorRuntimeId = EntityID,
                Position = position,
                Teleport = true,
                Tick = Tick
            });
            _player.SendChunks();

            if (arrival == null)
            {
                return;
            }

            if (!await arrival)
            {
                Log.debug($"{Username} teleport to X:{position.X} Y:{position.Y} Z:{position.Z} released before sub chunk {chunkX}:{landingSubChunk}:{chunkZ} arrived");
            }

            if (!wasImmobile && CurrentWorld == world && Server.OnlinePlayers.ContainsValue(this))
            {
                SetFlag(ActorFlags.NOAI, false);
                SendMetadata(true);
            }
        }

        public void MoveTo(Vector3 position)
        {
            Position = position;
            var packet = new MovePlayer
            {
                ActorRuntimeId = EntityID,
                Position = position,
                Tick = Tick
            };
            Send(packet);
        }

        public void SetFlag(ActorFlags flag, bool enable)
        {
            if (enable)
            {
                dataValue |= (1L << (int)flag);
            }
            else
            {
                dataValue &= ~(1L << (int)flag);
            }
        }

        public void SendLevelEvent(Vector3 pos, LevelEvents value, int data = 0)
        {
            var packet = new LevelEvent
            {
                EventID = value,
                Position = pos,
                Data = data
            };
            Send(packet);
        }

        public void PlayAnimation(string animationID, bool broadcast = true)
        {
            Animation animation = ResourcePackManager.Animations[animationID];
            var packet = new AnimateEntity
            {
                Animation = animation.AnimationName,
                Controller = animation.ControllerName,
                RuntimeId = EntityID
            };

            if (broadcast)
            {
                SendToViewers(packet);
            }
            else
            {
                Send(packet);
            }
        }

        public void SetGameMode(int gameMode)
        {
            GameMode = gameMode;
            SetPlayerGameType packet = new SetPlayerGameType()
            {
                GameMode = gameMode
            };
            Send(packet);
        }

        public void SendAbilities(byte playerPermissions = 3, byte commandPermissions = 0)
        {
            UpdateAbilities packet = new UpdateAbilities()
            {
                EntityId = EntityID,
                PlayerPermissions = playerPermissions,
                CommandPermissions = commandPermissions,
                Layers = Abilities,
            };
            Send(packet);
        }

        public void SetPermissions(PermissionSet permissions)
        {
            Abilities[0].AbilityValues = permissions;
            SendAbilities();
        }

        private void SendEntities()
        {
            foreach (var entity in CurrentWorld.Entities.Values)
            {
                _ = Task.Run(async () => {
                    await Task.Delay(2000);
                    if (entity is CustomEntity customEntity)
                    {
                        var packet = new PlayerList
                        {
                            Action = 1,
                            UUID = customEntity.UUID,
                        };
                        Send(packet);
                    }

                    if (ResourcePackManager.Animations.TryGetValue(entity.SpawnAnimation, out Animation spawnAnimation))
                    {
                        var packet1 = new AnimateEntity
                        {
                            Animation = spawnAnimation.AnimationName,
                            Controller = spawnAnimation.ControllerName,
                            RuntimeId = entity.EntityId
                        };
                        Send(packet1);
                    }
                    else
                    {
                        Log.warn($"Unable to find spawn animation by key:{entity.SpawnAnimation}. Make sure animation is registered.");
                    }
                });
            }
        }

        public void ChangeWorld(World world)
        {
            doChangeWorld(world, new Vector3(world.SpawnX, world.SpawnY, world.SpawnZ));
        }

        public void ChangeWorld(World world, Vector3 position)
        {
            doChangeWorld(world, position);
        }

        public void ChangeDimension(Dimension dimension)
        {
            ChangeWorld(CurrentWorld.GetDimension(dimension));
        }

        public void ChangeDimension(Dimension dimension, Vector3 position)
        {
            ChangeWorld(CurrentWorld.GetDimension(dimension), position);
        }

        public Dimension Dimension => CurrentWorld.Dimension;

        private uint loadingScreenId = 0;
        private bool joinedEventFired = false;

        public async void doChangeWorld(World world, Vector3 position)
        {
            if (world == CurrentWorld)
            {
                Teleport(position);
                return;
            }

            bool dimensionChange = world.Dimension != CurrentWorld.Dimension;

            CurrentWorld.RemovePlayer(this);
            foreach (var player in CurrentWorld.OnlinePlayers.Values)
            {
                var packet = new PlayerList
                {
                    Action = 1,
                    UUID = player.UUID,
                };
                Send(packet);
                var packet3 = new RemoveActor
                {
                    EntityId = player.EntityID
                };
                Send(packet3);
            }
            foreach (var entity in CurrentWorld.Entities.Values)
            {
                if (entity is CustomEntity customEntity)
                {
                    var packet = new PlayerList
                    {
                        Action = 1,
                        UUID = customEntity.UUID,
                    };
                    Send(packet);
                }
                var packet3 = new RemoveActor
                {
                    EntityId = entity.EntityId
                };
                Send(packet3);
            }
            _player.ClearChunkCache();
            CurrentWorld = world;

            if (dimensionChange)
            {
                Position = position;
                LastChunkX = (int)Math.Floor(position.X / 16.0);
                LastChunkZ = (int)Math.Floor(position.Z / 16.0);

                Send(new ChangeDimension
                {
                    Dimension = (int)world.Dimension,
                    Position = position,
                    LoadingScreenId = ++loadingScreenId
                });
                SendPlayStatus(3);

                Send(new PlayerAction
                {
                    EntityId = EntityID,
                    Action = (int)PlayerActionType.ChangeDimensionAck
                });//yeah great

                world.AddPlayer(this);
                _player.SendChunks();
                SendEntities();
                Log.debug($"{Username} changed dimension to {world.Dimension} in '{world.LevelName}'");
                return;
            }

            world.AddPlayer(this);
            SendEntities();
            await Task.Delay(500);
            await TeleportAsync(position);
        }

        public void SetNameTag(string nameTag)
        {
            NameTag = nameTag;
            Metadata[ActorData.NAME] = new Metadata(nameTag);
            SendMetadata();
        }

        public void SendBlock(Block block, int x, int y, int z)
        {
            var packet = new UpdateBlock()
            {
                Block = block,
                Position = new Vector3(x, y, z)
            };
            Send(packet);
        }

        public void SendBlock(Block block, Vector3 playerPos)
        {
            SendBlock(block, (int)(playerPos.X < 0 ? playerPos.X - 1 : playerPos.X), (int)playerPos.Y, (int)(playerPos.Z < 0 ? playerPos.Z - 1 : playerPos.Z));
        }

        public void SendSound(LevelSoundEvent sound, Vector3 playerPos)
        {
            var packet = new LevelSoundEventPacket()
            {
                EventID = (int)sound,
                Position = playerPos
            };
            Send(packet);
        }

        public void SendForm(Form form, Action<Player, string> callback)
        {
            var packet = new ModalFormRequest()
            {
                ID = form.Id,
                Data = JsonConvert.SerializeObject(form, new JsonSerializerSettings() { ContractResolver = FormManager.contractResolver })
            };
            FormManager.PendingForms[form.Id] = (form, callback);
            Send(packet);
        }

        public void SetMapData(long mapId, Image<Rgba32> image)
        {
            var pixels = new uint[MapSize * MapSize];
            if (image.Width == MapSize && image.Height == MapSize)
            {
                CopyPixels(image, pixels);
            }
            else
            {
                using var resized = image.Clone(ctx => ctx.Resize(MapSize, MapSize));
                CopyPixels(resized, pixels);
            }

            var state = _maps.AddOrUpdate(mapId, _ => new MapState(pixels, new(), new()), (_, old) => old with { Pixels = pixels });
            SendMap(mapId, state, texture: true, decorations: state.Decorations.Count > 0);
        }

        public void SetMapDecorations(long mapId, IEnumerable<MapDecoration> decorations, IEnumerable<MapTrackedObject>? trackedObjects = null)
        {
            var list = decorations.ToList();
            var tracked = trackedObjects?.ToList() ?? new List<MapTrackedObject>();
            var state = _maps.AddOrUpdate(mapId, _ => new MapState(null, list, tracked), (_, old) => old with { Decorations = list, TrackedObjects = tracked });
            SendMap(mapId, state, texture: false, decorations: true);
        }

        public void ClearMapDecorations(long mapId) => SetMapDecorations(mapId, Array.Empty<MapDecoration>());

        public void RemoveMapData(long mapId)
        {
            _maps.TryRemove(mapId, out _);
        }

        private const int MapSize = 128;
        private record MapState(uint[]? Pixels, List<MapDecoration> Decorations, List<MapTrackedObject> TrackedObjects);
        private readonly System.Collections.Concurrent.ConcurrentDictionary<long, MapState> _maps = new();

        private static void CopyPixels(Image<Rgba32> image, uint[] pixels)
        {
            image.ProcessPixelRows(rows =>
            {
                for (int y = 0; y < MapSize; y++)
                {
                    var row = rows.GetRowSpan(y);
                    for (int x = 0; x < MapSize; x++)
                    {
                        pixels[y * MapSize + x] = row[x].PackedValue;
                    }
                }
            });
        }

        private void SendMapData(long mapId)
        {
            if (_maps.TryGetValue(mapId, out var state))
            {
                SendMap(mapId, state, texture: true, decorations: true);
            }
        }

        private void SendMap(long mapId, MapState state, bool texture, bool decorations)
        {
            bool withTexture = texture && state.Pixels != null;
            Send(new ClientboundMapItemData
            {
                MapId = mapId,
                CreationMapIds = withTexture || state.Pixels == null ? new[] { mapId } : Array.Empty<long>(),
                UpdateDecorations = decorations,
                Decorations = decorations ? state.Decorations : new(),
                TrackedObjects = decorations ? state.TrackedObjects : new(),
                Width = MapSize,
                Height = MapSize,
                Pixels = withTexture ? state.Pixels! : Array.Empty<uint>()
            });
        }

        public void ShowBossBar(string title, float split, float percent = 0)
        {
            if (HaveBossBar)
            {
                HideBossBar();
            }
            var attributes = new AttributesValues() { Health = split };
            var pk = new AddActor
            {
                EntityId = 999990745,
                ActorType = "minecraft:spider",
                Position = Position,
                Metadata = new Dictionary<ActorData, Metadata>() { { ActorData.RESERVED_038, new Metadata(0.0f) } },
                Attributes = new List<AttributeValue> { attributes.Health_value() },
            };
            Send(pk);
            var packet = new BossEvent()
            {
                EventType = BossEventType.Add,
                EntityId = 999990745,
                PlayerId = EntityID,
                Title = title,
                Health = percent,
            };
            Send(packet);
        }

        public void HideBossBar()
        {
            var pk = new RemoveActor
            {
                EntityId = 999990745,
            };
            Send(pk);
            var packet = new BossEvent()
            {
                EventType = BossEventType.Hide,
                EntityId = 999990745,
                PlayerId = EntityID,
            };
            Send(packet);
        }

        public void SetBossBarValue(float percent)
        {
            var packet = new BossEvent()
            {
                EventType = BossEventType.UpdatePercent,
                EntityId = 999990745,
                PlayerId = EntityID,
                Health = percent,
            };
            Send(packet);
        }

        public void SetBossBarTitle(string title)
        {
            var packet = new BossEvent()
            {
                EventType = BossEventType.UpdateName,
                EntityId = 999990745,
                PlayerId = EntityID,
                Title = title,
            };
            Send(packet);
        }

        public void SetBossBarColor(BossBarColor color)
        {
            var packet = new BossEvent()
            {
                EventType = BossEventType.UpdateStyle,
                EntityId = 999990745,
                PlayerId = EntityID,
                Color = color,
            };
            Send(packet);
        }

        public void Transfer(string address, ushort port)
        {
            var packet = new TransferPlayer()
            {
                IpAddress = address,
                Port = port
            };
            Send(packet);
        }

        public void SendTime(int time)
        {
            var packet = new SetTime()
            {
                Time = time,
            };
            Send(packet);
        }

        public void SendHud(HudElements element, bool visible)
        {
            SendHud(new Dictionary<HudElements, bool>() { { element, visible } });
        }

        public void SendHud(Dictionary<HudElements, bool> elements)
        {
            var packet = new SetHud
            {
                HudElements = elements,
            };
            Send(packet);
        }

        public void SendToast(string title, string content)
        {
            var packet = new ToastRequest();
            packet.Title = title;
            packet.Body = content;
            Send(packet);
        }

        public void UpdateVisibleEffects()
        {
            long effectsData = 0;

            foreach (var effect in AllEffects)
            {
                if (effect.Value)
                {
                    effectsData = (effectsData << 7) | (((int)effect.Key & 0x3F) << 1) | 0;
                }
            }

            Metadata[ActorData.VISIBLE_MOB_EFFECTS] = new Metadata(effectsData);

            SendMetadata();
        }

        public void AddEffect(Effects effect, int duration = -1, bool showParticles = true)
        {
            if (AllEffects.ContainsKey(effect))
            {
                Log.warn($"Effect '{effect}' already applied to {Username}");
                return;
            }

            AllEffects.Add(effect, showParticles);

            if (showParticles)
            {
                UpdateVisibleEffects();
            }

            var packet = new MobEffect
            {
                EntityId = EntityID,
                EventId = 1,
                EffectId = (int)effect,
                ShowParticles = showParticles,
                Duration = duration,
                Tick = Tick
            };
            Send(packet);

            if (duration > 0)
            {
                _ = Task.Run(async () => {
                    await Task.Delay(duration * 50);
                    Log.debug($"Effect '{effect}' removed from {Username}");
                    AllEffects.Remove(effect);
                    UpdateVisibleEffects();
                });
            }
        }

        public void RemoveEffect(Effects effect)
        {
            if (!AllEffects.Remove(effect))
            {
                Log.warn($"Couldn't remove effect '{effect}' from {Username}. Effect is not applied.");
                return;
            }

            var packet = new MobEffect
            {
                EntityId = EntityID,
                EventId = 3,
                EffectId = (int)effect,
                Tick = Tick
            };
            Send(packet);

            Log.debug($"Effect '{effect}' removed from {Username}");
            AllEffects.Remove(effect);
            UpdateVisibleEffects();
        }

        ///////////////////////////// Packet handler /////////////////////////////

        internal void HandlePacket(Packet packet)
        {
            if (packet is ItemStackRequest itemStackRequest)
            {
                //Log.dump(itemStackRequest);
                var itemStack = itemStackRequest.ItemStack;

                foreach (var stack in itemStack)
                {
                    var actions = stack.Actions;

                    foreach (var action in actions)
                    {
                        switch (action.ActionsType)
                        {
                            case ItemStackRequestActionType.Take:
                                InventoryTransactionHandler.TakeAction(this, (TakeAction)action, stack);
                                break;
                            case ItemStackRequestActionType.Place:
                                InventoryTransactionHandler.PlaceAction(this, (PlaceAction)action, stack);
                                break;
                            case ItemStackRequestActionType.Destroy:
                                InventoryTransactionHandler.DestoryAction(this, (DestoryAction)action);
                                break;
                            case ItemStackRequestActionType.CraftCreative:
                                InventoryTransactionHandler.CreaftCreativeAction(this, (CraftCreativeAction)action, stack);
                                break;
                            case ItemStackRequestActionType.CraftResults_DEPRECATEDASKTYLAING:
                                //still sent from client but couldn't find use
                                break;
                            default:
                                Log.warn($"Unhandled inventory action {action.ActionsType} with RequestId {stack.RequestId}");
                               // InventoryTransactionHandler.DeclineRequest(this, stack.RequestId); nope
                               // todo resend player inventory
                                return;
                        }
                    }
                }
            }

            if (packet is PlayerAuthInput playerAuthInput)
            {
                Tick = playerAuthInput.Tick;
                if (!InputData.SequenceEqual(playerAuthInput.InputData))
                {
                    Log.debug($"Data: {string.Join(" | ", playerAuthInput.InputData)}");
                    _player.UpdateFlags(playerAuthInput.InputData);
                    InputData = playerAuthInput.InputData;
                }
                if (Vector3.Distance(Position, playerAuthInput.Position) > 0.01f || Vector2.Distance(Rotation, playerAuthInput.Rotation) > 0.01f)
                {
                    Rotation = playerAuthInput.Rotation;
                    HeadRotation = playerAuthInput.HeadRotation;

                    PluginManager.PlayerMove(this, playerAuthInput);

                    MoveOnGround = playerAuthInput.InputData.Contains(AuthInputData.VerticalCollision);

                    int currentChunkX = (int)Math.Floor(Position.X / 16.0);
                    int currentChunkZ = (int)Math.Floor(Position.Z / 16.0);

                    if (currentChunkX == LastChunkX && currentChunkZ == LastChunkZ)
                        return; // No movement, no update needed

                    LastChunkX = currentChunkX;
                    LastChunkZ = currentChunkZ;

                    _player.SendChunks();
                }
            }

            if (packet is RequestChunkRadius requestChunkRadius)
            {
                var chunkRadius = Math.Min(DaemonMC.DrawDistance, requestChunkRadius.Radius);

                Log.debug($"{Username} requested chunks with radius {requestChunkRadius.Radius} (sent {chunkRadius}). Max radius = {requestChunkRadius.MaxRadius}");

                UpdateChunkRadius(chunkRadius);

                _player.SendChunks();
            }

            if (packet is SubChunkRequest subChunkRequest)
            {
                _player.HandleSubChunkRequest(subChunkRequest);
            }

            if (packet is TextMessage textMessage)
            {
                PluginManager.PlayerSentMessage(this, textMessage);
            }

            if (packet is ServerboundLoadingScreen serverboundLoadingScreen)
            {
                if (serverboundLoadingScreen.ScreenType == 4 && !joinedEventFired)
                {
                    joinedEventFired = true;
                    PluginManager.PlayerJoined(this);
                    SendEntities();
                }
            }

            if (packet is PlayerSkin playerSkin)
            {
                PluginManager.PlayerSkinChanged(this, playerSkin);
            }

            if (packet is CommandRequest commandRequest)
            {
                CommandManager.Execute(commandRequest.Command.Substring(1), this);
            }

            if (packet is EmoteList emoteList) //todo save these values
            {
                Log.debug($"Received emote ids from {Username}");
                SendToViewers(emoteList);
            }

            if (packet is Interact interact)
            {
                Log.debug($"{Username} interacted id:{interact.Action} at {interact.InteractPosition}");
                if (interact.Action == 6)
                {
                    var pk = new ContainerOpen
                    {
                        ContainerId = 0,
                        ContainerType = 255,
                        EntityId = EntityID
                    };
                    Send(pk);
                }
            }

            if (packet is ContainerClose containerClose)
            {
                var pk = new ContainerClose
                {
                    ContainerId = 0,
                    ContainerType = 255,
                };
                Send(pk);
            }

            if (packet is Emote emote)
            {
                Log.debug($"{Username} emoted id:{emote.EmoteID}");
                SendToViewers(emote);
            }

            if (packet is Animate animate)
            {
                SendToViewers(animate);
                Log.debug($"{Username} animation action:{animate.Action}");
            }

            if (packet is InventoryTransaction inventoryTransaction)
            {
                if (inventoryTransaction.Transaction.Type is TransactionType.ItemUseOnEntityTransaction)
                {
                    if (CurrentWorld.Entities.TryGetValue(inventoryTransaction.Transaction.EntityId, out Entity entity))
                    {
                        PluginManager.PlayerAttackedEntity(this, entity);
                    }
                    if (CurrentWorld.OnlinePlayers.TryGetValue(inventoryTransaction.Transaction.EntityId, out Player player))
                    {
                        PluginManager.PlayerAttackedPlayer(this, player);
                    }
                }
            }

            if (packet is MobEquipment mobEquipment)
            {
                if (Inventory.Inventory.TryGetValue(mobEquipment.Slot, out var expectedItem))
                {
                    if (expectedItem.Name != mobEquipment.Item.Name)
                    {
                        Log.warn($"{mobEquipment.EntityId} Inventory mismatch. Expected {Inventory.Inventory[mobEquipment.Slot].Name}, player have {mobEquipment.Item.Name}. Resending item from server side inventory...");
                        Inventory.Send(0, mobEquipment.Slot, expectedItem);
                    }
                    Log.debug($"{mobEquipment.EntityId} holding {mobEquipment.Item.Name} in slot {mobEquipment.Slot}");
                    Inventory.HandSlot = mobEquipment.Slot;
                    var pk1 = new MobEquipment
                    {
                        EntityId = mobEquipment.EntityId,
                        Item = expectedItem,
                        Slot = 0,
                    };
                    SendToViewers(pk1, includeSelf: false);
                }
                else
                {
                    Kick("Inventory error");
                }
            }

            if (packet is MapInfoRequest mapInfoRequest)
            {
                SendMapData(mapInfoRequest.MapId);
            }

            if (packet is ModalFormResponse formResponse)
            {
                if (FormManager.PendingForms.TryGetValue(formResponse.ID, out var entry))
                {
                    FormManager.Process(this, formResponse, entry);
                }
                else
                {
                    Log.warn($"Received response for unknown form ID: {formResponse.ID}");
                }
            }

            if (packet is ClientMovementPredictionSync clientMovementPredictionSync)
            {
                Log.debug($"ClientMovementPredictionSync: {string.Join(" | ", clientMovementPredictionSync.ActorData)}");
            }
        }
    }
}
