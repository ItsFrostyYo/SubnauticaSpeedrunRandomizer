using System.Collections.Generic;

namespace ItsFrosti.SpeedrunRandomizer
{
    internal static class UpgradeChains
    {
        // The reference mod's complete vanilla-chain list, using the 2018 TechTypes.
        internal static readonly Dictionary<TechType, TechType> Bases = new Dictionary<TechType, TechType> {
            { TechType.VehicleHullModule2, TechType.VehicleHullModule1 }, { TechType.VehicleHullModule3, TechType.VehicleHullModule2 },
            { TechType.ExoHullModule2, TechType.ExoHullModule1 },
            { TechType.CyclopsHullModule2, TechType.CyclopsHullModule1 }, { TechType.CyclopsHullModule3, TechType.CyclopsHullModule2 },
            { TechType.HeatBlade, TechType.Knife }, { TechType.RepulsionCannon, TechType.PropulsionCannon },
            { TechType.SwimChargeFins, TechType.Fins }, { TechType.UltraGlideFins, TechType.Fins },
            { TechType.DoubleTank, TechType.Tank }, { TechType.PlasteelTank, TechType.DoubleTank },
            { TechType.HighCapacityTank, TechType.DoubleTank }
        };
    }
}
