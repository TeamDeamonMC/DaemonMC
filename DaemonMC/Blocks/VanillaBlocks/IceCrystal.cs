namespace DaemonMC.Blocks
{
    public class IceCrystal : Block
    {
        public IceCrystal()
        {
            Name = "minecraft:ice_crystal";

            BlastResistance = 1.5;
            Brightness = 4;
            FlameEncouragement = 0;
            Flammability = 0;
            Friction = 0.6000000238418579;
            Hardness = 1.5;
            Opacity = 1;

            States["minecraft:block_face"] = "down";
        }
    }
}
