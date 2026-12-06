using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using SNSRModLoader;
using ModPlugin = ItsFrosti.SpeedrunRandomizer.Plugin;

[assembly: AssemblyTitle(ModPlugin.PluginName)]
[assembly: AssemblyProduct(ModPlugin.PluginName)]
[assembly: AssemblyVersion(ModPlugin.PluginVersion)]
[assembly: AssemblyFileVersion(ModPlugin.PluginVersion)]
[assembly: AssemblyInformationalVersion(ModPlugin.PluginVersion)]
[assembly: AssemblyDescription("Seeded Blueprints, Recipes and Spawn randomizers for Subnautica September 2018.")]
[assembly: ComVisible(false)]
[assembly: InternalsVisibleTo("Randomizer.Tests")]
[assembly: InternalsVisibleTo("Randomizer.RuntimeTests")]

namespace ItsFrosti.SpeedrunRandomizer
{
    [SNSRModLoader(PluginId, PluginName, PluginVersion, AutomaticUpdate = true, UpdateRepository = UpdateRepository, UpdateManifestUrl = UpdateManifestUrl)]
    [TargetVersion(GameVersion.September2018)]
    public sealed class Plugin : SNSRModLoader.Plugin
    {
        public const string PluginId = "ItsFrosti.SpeedrunRandomizer";
        public const string PluginName = "Speedrun Randomizer";
        public const string PluginVersion = "1.0.0";

        public const string UpdateRepository = "ItsFrostyYo/SubnauticaSpeedrunRandomizer";
        public const string UpdateManifestUrl = "https://raw.githubusercontent.com/" + UpdateRepository + "/main/dist/mod-updates.xml";

        internal static PluginContext Context { get; private set; }

        public override void Load(PluginContext context)
        {
            if (context.GameVersion != GameVersion.September2018)
                throw new NotSupportedException("Speedrun Randomizer requires Subnautica September 2018.");

            Context = context;
            PluginSettings.Initialize(context.Settings);
            Catalog.Load();
            MushroomSwap.Initialize(UnityEngine.Application.dataPath);
            context.Harmony.PatchAll(typeof(Plugin).Assembly);
            context.Logger.Info(PluginName + " v" + PluginVersion + " loaded. Seeded Blueprints, Recipes and Spawn ready for new games.");
        }

        public override void Unload()
        {
            RunManager.Reset();
            Context = null;
        }
    }
}
