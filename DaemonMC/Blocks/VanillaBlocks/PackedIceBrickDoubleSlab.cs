namespace DaemonMC.Blocks
{
    public class PackedIceBrickDoubleSlab : Block
    {
        public PackedIceBrickDoubleSlab()
        {
            Name = "minecraft:packed_ice_brick_double_slab";

            BlastResistance = 0.5;
            Brightness = 0;
            FlameEncouragement = 0;
            Flammability = 0;
            Friction = 0.6000000238418579;
            Hardness = 0.5;
            Opacity = 1;

            States["minecraft:vertical_half"] = "bottom";
        }
    }
}
