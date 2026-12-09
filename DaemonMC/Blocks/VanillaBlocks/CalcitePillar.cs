namespace DaemonMC.Blocks
{
    public class CalcitePillar : Block
    {
        public CalcitePillar()
        {
            Name = "minecraft:calcite_pillar";

            BlastResistance = 0.75;
            Brightness = 0;
            FlameEncouragement = 0;
            Flammability = 0;
            Friction = 0.6000000238418579;
            Hardness = 0.75;
            Opacity = 1;

            States["pillar_axis"] = "y";
        }
    }
}
