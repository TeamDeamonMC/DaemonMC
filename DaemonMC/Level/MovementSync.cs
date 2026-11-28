using System.Numerics;
using DaemonMC.Network.Bedrock;

namespace DaemonMC.Level
{
    internal static class MovementSync
    {
        internal readonly record struct MoveState(Vector3 Position, Vector2 Rotation, float HeadRotation, bool OnGround);
private const ushort FullUpdate = 0x01 | 0x02 | 0x04 | 0x08 | 0x10 | 0x20;
        private const ushort OnGroundFlag = 0x40;
        private const float DespawnMargin = 16f;

        internal static void Tick(IEnumerable<Player> onlinePlayers)
        {
            var worlds = new HashSet<World>();
            foreach (var player in onlinePlayers)
            {
                if (player.CurrentWorld != null) worlds.Add(player.CurrentWorld);
            }

            foreach (var world in worlds)
            {
                Player[] players = world.OnlinePlayers.Values.ToArray();
                foreach (var viewer in players)
                {
                    lock (viewer.SentMovement)
                    {
                        SyncViewer(viewer, world, players);
                    }
                }
            }
        }

        internal static float ViewRange(Player viewer) => (Math.Max(viewer.drawDistance, 2) / 2 + 1) * 16f;

        private static void SyncViewer(Player viewer, World world, Player[] players)
        {
            var sent = viewer.SentMovement;
            if (viewer.SentMovementWorld != world)
            {
                sent.Clear();
                viewer.SentMovementWorld = world;
            }

            float spawnRange = ViewRange(viewer);
            float spawnRangeSquared = spawnRange * spawnRange;
            float despawnRangeSquared = (spawnRange + DespawnMargin) * (spawnRange + DespawnMargin);
            Vector2 viewerXZ = new(viewer.Position.X, viewer.Position.Z);

            foreach (var mover in players)
            {
                if (mover == viewer || !mover.Spawned) continue;

                float distanceSquared = Vector2.DistanceSquared(viewerXZ, new Vector2(mover.Position.X, mover.Position.Z));
                var state = new MoveState(mover.Position, mover.Rotation, mover.HeadRotation, mover.MoveOnGround);

                if (!sent.TryGetValue(mover.EntityID, out var last))
                {
                    if (distanceSquared <= spawnRangeSquared)
                    {
                        Spawn(viewer, mover);
                        sent[mover.EntityID] = state;
                    }
                    continue;
                }

                if (distanceSquared > despawnRangeSquared)
                {
                    viewer.Send(new RemoveActor { EntityId = mover.EntityID });
                    sent.Remove(mover.EntityID);
                    continue;
                }

                if (last == state) continue;

                sent[mover.EntityID] = state;
                viewer.Send(new MoveActorDelta
                {
                    EntityId = mover.EntityID,
                    Header = (ushort)(FullUpdate | (state.OnGround ? OnGroundFlag : 0)),
                    Position = state.Position,
                    Rotation = state.Rotation,
                    YheadRotation = state.HeadRotation,
                });
            }

            if (sent.Count > players.Length + 16)
            {
                var present = players.Select(p => p.EntityID).ToHashSet();
                foreach (var id in sent.Keys.Where(id => !present.Contains(id)).ToList())
                {
                    sent.Remove(id);
                }
            }
        }

        private static void Spawn(Player viewer, Player mover)
        {
            viewer.Send(new AddPlayer
            {
                UUID = mover.UUID,
                Username = mover.Username,
                EntityId = mover.EntityID,
                Position = mover.Position,
                Metadata = mover.Metadata,
                Layers = mover.Abilities,
                Item = mover.Inventory.GetHand()
            });
            viewer.Send(new MobArmorEquipment
            {
                EntityId = mover.EntityID,
                Head = mover.Inventory.Head,
                Chest = mover.Inventory.Chest,
                Legs = mover.Inventory.Legs,
                Feet = mover.Inventory.Feets
            });
        }
    }
}
