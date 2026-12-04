using System.Collections.Generic;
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
        private List<(string id, Locale source)> sources;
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
            // The mod loader can instantiate an IMod without running its constructor.
            sources = new List<(string id, Locale source)>(4);
            foreach (string id in new[] { "en-US", "ko-KR", "ja-JP", "zh-CN" })
            {
                var source = new Locale(settings, id);
                localization.AddSource(id, source);
                sources.Add((id, source));
            }
            AssetDatabase.global.LoadSettings(nameof(LeftTurnBalancer), settings, defaults);

            updates.UpdateBefore<LaneBalancerSystem, CarNavigationSystem>(SystemUpdatePhase.GameSimulation);
            Debug.Log($"[LeftTurnBalancer] Loaded v{Version}.");
        }

        public void OnDispose()
        {
            if (localization != null && sources != null)
            {
                foreach (var entry in sources)
                    localization.RemoveSource(entry.id, entry.source);
            }
            sources = null;
            localization = null;
            settings?.UnregisterInOptionsUI();
            settings = null;
        }
    }
}
