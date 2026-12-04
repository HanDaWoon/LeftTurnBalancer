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
        private readonly string language;

        public Locale(Settings settings, string language)
        {
            this.settings = settings;
            this.language = language;
        }

        internal static (string title, string general, string option, string description) Labels(string language) =>
            language switch
            {
                "ko-KR" => ("좌회전 차로 분산", "일반", "좌회전 차로 분산",
                    "전용 차로와 직좌 차로가 모두 같은 경로에 연결된 교차로에서 승용차와 배송 차량의 좌회전을 분산합니다."),
                "ja-JP" => ("左折車線の分散", "一般", "左折車を分散",
                    "左折専用車線と直進・左折兼用車線が同じ経路につながる交差点で、乗用車と配送車の左折を分散します。"),
                "zh-CN" => ("左转车道分流", "常规", "分流左转车辆",
                    "当左转专用车道和直行左转共用车道都能接入同一路线时，让私家车和配送车辆分流左转。"),
                _ => ("Left Turn Balancer", "General", "Balance left-turn traffic",
                    "Spread private cars and delivery trucks across eligible left-turn lanes when both lanes connect to the same route.")
            };

        public IEnumerable<KeyValuePair<string, string>> ReadEntries(IList<IDictionaryEntryError> errors,
            Dictionary<string, int> indexCounts)
        {
            var labels = Labels(language);
            return new Dictionary<string, string>
            {
                [settings.GetSettingsLocaleID()] = labels.title,
                [settings.GetOptionTabLocaleID("General")] = labels.general,
                [settings.GetOptionLabelLocaleID(nameof(Settings.BalanceLeftTurns))] = labels.option,
                [settings.GetOptionDescLocaleID(nameof(Settings.BalanceLeftTurns))] = labels.description
            };
        }

        public void Unload() { }
    }
}
