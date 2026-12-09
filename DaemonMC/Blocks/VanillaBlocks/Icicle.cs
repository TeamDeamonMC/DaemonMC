namespace DaemonMC.Blocks
{
    public class Icicle : Block
    {
        public Icicle()
        {
            Name = "minecraft:icicle";

            BlastResistance = 0.5;
            Brightness = 0;
            FlameEncouragement = 0;
            Flammability = 0;
            Friction = 0.6000000238418579;
            Hardness = 0.5;
            Opacity = 1;

            States["attached_bit"] = (byte)0;
            States["dripstone_thickness"] = "tip";
            States["hanging"] = (byte)0;
        }
    }
}
