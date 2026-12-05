using System.Numerics;
using DaemonMC.Network.Enumerations;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace DaemonMC.Utils.Game
{
    public class MapDecoration
    {
        public MapIcon Icon { get; set; } = MapIcon.MarkerWhite;
        public byte Rotation { get; set; } //0-15. step 22.5 degrees clockwise
        public sbyte X { get; set; }
        public sbyte Y { get; set; }
        public string Label { get; set; } = ""; // Text shown next to the icon
        public Color Color { get; set; } = Color.White;

        public static MapDecoration AtPixel(MapIcon icon, float pixelX, float pixelY, float yaw = 0, string label = "")
        {
            return new MapDecoration
            {
                Icon = icon,
                X = ToWire(pixelX),
                Y = ToWire(pixelY),
                Rotation = RotationFromYaw(yaw),
                Label = label
            };
        }

        public static MapDecoration AtWorld(MapIcon icon, Vector3 position, float yaw, Vector3 mapCenter, int scale = 0,
            string label = "", MapIcon? offMapIcon = null)
        {
            float blocksPerPixel = 1 << Math.Clamp(scale, 0, 4);
            float pixelX = (position.X - mapCenter.X) / blocksPerPixel + 64;
            float pixelY = (position.Z - mapCenter.Z) / blocksPerPixel + 64;

            bool outside = pixelX < 0 || pixelX > 128 || pixelY < 0 || pixelY > 128;
            var decoration = AtPixel(outside && offMapIcon != null ? offMapIcon.Value : icon, pixelX, pixelY, yaw, label);
            return decoration;
        }

        public static MapDecoration ForPlayer(Player player, Vector3 mapCenter, int scale = 0,
            MapIcon icon = MapIcon.MarkerWhite, string label = "", MapIcon? offMapIcon = MapIcon.SmallSquareWhite)
        {
            return AtWorld(icon, player.Position, player.Rotation.Y, mapCenter, scale, label, offMapIcon);
        }

        private static sbyte ToWire(float pixel) => (sbyte)Math.Clamp((int)MathF.Round(pixel * 2 - 128), -128, 127);

        private static byte RotationFromYaw(float yaw)
        {
            float normalized = ((yaw % 360) + 360) % 360;
            return (byte)((int)MathF.Round(normalized * 16 / 360) & 15);
        }

        internal uint PackedColor => Color.ToPixel<Rgba32>().PackedValue;
    }

    public class MapTrackedObject
    {
        public MapTrackedObjectType Type { get; set; }
        public long EntityId { get; set; }
        public Vector3 BlockPosition { get; set; }

        public static MapTrackedObject ForEntity(long entityId) => new() { Type = MapTrackedObjectType.Entity, EntityId = entityId };
        public static MapTrackedObject ForBlock(Vector3 position) => new() { Type = MapTrackedObjectType.Block, BlockPosition = position };
        public static MapTrackedObject None() => new() { Type = MapTrackedObjectType.Other };
    }
}
