namespace DaemonMC.Blocks
{
    public class CalciteDoubleSlab : Block
    {
        public CalciteDoubleSlab()
        {
            Name = "minecraft:calcite_double_slab";

            BlastResistance = 0.75;
            Brightness = 0;
            FlameEncouragement = 0;
            Flammability = 0;
            Friction = 0.6000000238418579;
            Hardness = 0.75;
            Opacity = 1;

            States["minecraft:vertical_half"] = "bottom";
        }
    }
}
