using UnityEngine;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.Flight
{
    /// <summary>
    /// 筋斗云区域飞行许可策略。
    /// </summary>
    public enum FlightZonePolicy
    {
        NoFly = 0,
        RestrictedWind = 1,
        FreeFlight = 2
    }

    /// <summary>
    /// 区域飞行规则解析器：
    /// 自动读取 map_tiers_nine_heaven.json 中各重的 flightRule，并兼容标准枚举名与策划细化标签。
    /// </summary>
    public static class CloudFlightRuleResolver
    {
        public static FlightZonePolicy ResolveCurrentZonePolicy(out float ceilingOffsetM, out string zoneHint)
        {
            ceilingOffsetM = 28f;
            zoneHint = "";

            string realm = WorldMapRegistry.GetCurrentRealmId();
            if (realm == "Underworld")
            {
                zoneHint = "幽冥地府阴气沉重，难以唤出筋斗云";
                return FlightZonePolicy.NoFly;
            }
            if (realm == "CelestialCourt")
            {
                zoneHint = "天庭云海自由纵云";
                return FlightZonePolicy.FreeFlight;
            }

            var tier = WorldMapRegistry.GetCurrentNineHeavenTier();
            if (tier == null)
                return FlightZonePolicy.FreeFlight;

            return ParseFlightRule(tier.flightRule, out ceilingOffsetM, out zoneHint);
        }

        public static FlightZonePolicy ParseFlightRule(string rule, out float ceilingOffsetM, out string zoneHint)
        {
            ceilingOffsetM = 24f;
            zoneHint = "";
            if (string.IsNullOrEmpty(rule))
                return FlightZonePolicy.FreeFlight;

            string r = rule.Trim();

            if (r == "FreeFlight" || r == "SealedFirstPass_RevisitAllowed" || r == "UnlocksCloudRideAfterBoss")
            {
                ceilingOffsetM = 999f;
                return FlightZonePolicy.FreeFlight;
            }

            if (r == "NoFly" || r == "NoFly_SacredGallery")
            {
                ceilingOffsetM = 0f;
                zoneHint = "此地天规禁空，无法唤出筋斗云";
                return FlightZonePolicy.NoFly;
            }

            if (r == "RestrictedWind" || r == "NoFly_LightningHazard")
            {
                ceilingOffsetM = 14f;
                zoneHint = "雷泽罡风凛冽，仅可低空掠飞";
                return FlightZonePolicy.RestrictedWind;
            }

            if (r == "ThermalUpdraft_Restricted" || r == "BlizzardLowVis" || r == "HighAltitudeWind_Partial")
            {
                ceilingOffsetM = 18f;
                zoneHint = "高空罡风强劲，超出限高将急耗云力";
                return FlightZonePolicy.RestrictedWind;
            }

            return FlightZonePolicy.FreeFlight;
        }
    }
}
