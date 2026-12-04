using System.Reflection;
using Colossal.IO.AssetDatabase;
using Colossal.Localization;
using Game;
using Game.Modding;
using Game.SceneFlow;
using Game.Simulation;
using UnityEngine;

[assembly: AssemblyVersion("1.1.1.0")]

namespace LeftTurnBalancer
{
    public sealed class Mod : IMod
    {
        private static Settings settings;
        private Locale english;
        private Locale korean;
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
            english = new Locale(settings, false);
            korean = new Locale(settings, true);
            localization.AddSource("en-US", english);
            localization.AddSource("ko-KR", korean);
            AssetDatabase.global.LoadSettings(nameof(LeftTurnBalancer), settings, defaults);

            updates.UpdateBefore<LaneBalancerSystem, CarNavigationSystem>(SystemUpdatePhase.GameSimulation);
            Debug.Log("[LeftTurnBalancer] Loaded v1.1.1.");
        }

        public void OnDispose()
        {
            if (localization != null)
            {
                localization.RemoveSource("en-US", english);
                localization.RemoveSource("ko-KR", korean);
            }
            settings?.UnregisterInOptionsUI();
            settings = null;
        }
    }
}
