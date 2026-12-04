using System.Reflection;
using Colossal.IO.AssetDatabase;
using Colossal.Localization;
using Game;
using Game.Modding;
using Game.SceneFlow;
using Game.Simulation;
using UnityEngine;

[assembly: AssemblyVersion("1.1.1.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

namespace LeftTurnBalancer
{
    public sealed class Mod : IMod
    {
        private static Settings settings;
        private const string Version = "1.2.0";
        private static readonly string[] LocaleIds = { "en-US", "ko-KR", "ja-JP", "zh-CN" };
        private readonly Locale[] sources = new Locale[LocaleIds.Length];
        private LocalizationManager localization;

        internal static bool BalancingEnabled => settings != null && settings.BalanceLeftTurns;
        internal static uint BalanceRevision { get; private set; }

        internal static void BalanceChanged(Settings source)
        {
            if (object.ReferenceEquals(settings, source)) BalanceRevision++;
        }

        public void OnLoad(UpdateSystem updates)
        {
            var defaults = new Settings(this);
            settings = new Settings(this);
            settings.RegisterInOptionsUI();
            localization = GameManager.instance.localizationManager;
            for (int i = 0; i < sources.Length; i++)
            {
                sources[i] = new Locale(settings, LocaleIds[i]);
                localization.AddSource(LocaleIds[i], sources[i]);
            }
            AssetDatabase.global.LoadSettings(nameof(LeftTurnBalancer), settings, defaults);

            updates.UpdateBefore<LaneBalancerSystem, CarNavigationSystem>(SystemUpdatePhase.GameSimulation);
            Debug.Log($"[LeftTurnBalancer] Loaded v{Version}.");
        }

        public void OnDispose()
        {
            if (localization != null)
            {
                for (int i = 0; i < sources.Length; i++)
                {
                    if (sources[i] == null) continue;
                    localization.RemoveSource(LocaleIds[i], sources[i]);
                    sources[i] = null;
                }
                localization = null;
            }
            settings?.UnregisterInOptionsUI();
            settings = null;
        }
    }
}
