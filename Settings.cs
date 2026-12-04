using System.Collections.Generic;
using Colossal;
using Colossal.IO.AssetDatabase;
using Game.Modding;

namespace LeftTurnBalancer
{
    [FileLocation(nameof(LeftTurnBalancer))]
    public sealed class Settings : ModSetting
    {
        private bool balanceLeftTurns;
        public bool BalanceLeftTurns
        {
            get => balanceLeftTurns;
            set
            {
                if (balanceLeftTurns == value) return;
                balanceLeftTurns = value;
                Mod.BalanceChanged(this);
            }
        }
        public Settings(IMod mod) : base(mod) { SetDefaults(); }

        public override void SetDefaults()
        {
            BalanceLeftTurns = false;
        }
    }

    internal sealed class Locale : IDictionarySource
    {
        private readonly Settings settings;
        private readonly bool korean;

        public Locale(Settings settings, bool korean)
        {
            this.settings = settings;
            this.korean = korean;
        }

        public IEnumerable<KeyValuePair<string, string>> ReadEntries(IList<IDictionaryEntryError> errors,
            Dictionary<string, int> indexCounts)
        {
            return new Dictionary<string, string>
            {
                [settings.GetSettingsLocaleID()] = korean ? "좌회전 차로 분산" : "Left Turn Balancer",
                [settings.GetOptionTabLocaleID("General")] = korean ? "일반" : "General",
                [settings.GetOptionLabelLocaleID(nameof(Settings.BalanceLeftTurns))] =
                    korean ? "좌회전 차로 분산" : "Balance left-turn traffic",
                [settings.GetOptionDescLocaleID(nameof(Settings.BalanceLeftTurns))] = korean
                    ? "승용차와 배송 차량은 좌회전할 때 다음 경로로 이어지는 좌회전 전용 차로를 우선합니다."
                    : "Private cars and delivery trucks prefer the left-only lane when it connects to the next part of their route."
            };
        }

        public void Unload() { }
    }
}
