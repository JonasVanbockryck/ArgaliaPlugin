using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;
using Il2CppSystem.Collections.Generic;
using UnityEngine.ProBuilder;


namespace ArgaliaPlugin
{
    internal class ArgaliaPassive : MonoBehaviour
    {
        public static void Setup(Harmony harmony)
        {
            ClassInjector.RegisterTypeInIl2Cpp<ArgaliaPassive>();
            harmony.PatchAll(typeof(ArgaliaPassive));
        }

        private const int GaliaID = 10799673;

     

        [HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.ChangeAttackDamage))]
        [HarmonyPostfix]
        private static void ReduceAmmoTakenDMG(BattleUnitModel __instance, BattleUnitModel target, CoinModel coin, ref int __result)
        {
            if (target.GetUnitID() == GaliaID && coin.IsConsumeBullet())
            {
           
                __result = 0;
            }
        }

        [HarmonyPatch(typeof(SkillModel), nameof(SkillModel.OnStartBehaviour))]
        [HarmonyPostfix]
        private static void SetAffinity(BattleActionModel action, BATTLE_EVENT_TIMING timing)
        {
            if (action.Model.GetUnitID() != GaliaID) return;
            if (_galiaBonusAttr == ATTRIBUTE_TYPE.NONE) return;

            SkillModel skill = action._skill;
            ATTRIBUTE_TYPE sinType_before = skill.GetAttributeType();
            if (sinType_before == _galiaBonusAttr) return;

            SkillAbility_1021305UpgradeAttribute skillAbility = new();
            skillAbility.OnReplace(_galiaBonusAttr);
            skill.AddTemporarySkillAbility(skillAbility);
            Singleton<SinManager>.Instance.UpdateSkillType(action);

            if (action._expectedToEarnMap.TryGetValue(sinType_before, out int amount_before))
            {
                action._expectedToEarnMap[sinType_before] = 0;
                action._expectedToEarnMap[_galiaBonusAttr] = amount_before;
            }
        }

        [HarmonyPatch(typeof(StageController), nameof(StageController.BeforeCompleteCommand))]
        [HarmonyPrefix]
        private static void ChooseAffinity()
        {
            RefreshGaliaAffinity();
        }

        [HarmonyPatch(typeof(SinManager.ResonanceManager), nameof(SinManager.ResonanceManager.GetSumOfPerfectResonance))]
        [HarmonyPostfix]
        private static void GaliaPerfectStackSum(UNIT_FACTION faction, ATTRIBUTE_TYPE targetType, ref int __result)
        {
            if (!HasTempoSin) return;
            if (targetType != _galiaBonusAttr) return;
            if (!IsGaliaOnField(faction)) return;

            int total = CountTotalAttribute(faction, targetType);

            if (total >= 3 && total > __result)
            {
                __result = total;
            }
        }

        [HarmonyPatch(typeof(SinManager.ResonanceManager), nameof(SinManager.ResonanceManager.GetMaxPerfectResonance))]
        [HarmonyPostfix]
        private static void GaliaPerfectStackMax(UNIT_FACTION faction, ATTRIBUTE_TYPE targetType, ref int __result)
        {
            if (!HasTempoSin) return;
            if (targetType != _galiaBonusAttr) return;
            if (!IsGaliaOnField(faction)) return;

            int total = CountTotalAttribute(faction, targetType);
            if (total >= 3 && total > __result)
            {
                __result = total;
            }
        }

        [HarmonyPatch(typeof(SinManager.ResonanceManager), nameof(SinManager.ResonanceManager.GetMaxPerfectResonanceOfAll))]
        [HarmonyPostfix]
        private static void GaliaPerfectStackOfAll(UNIT_FACTION faction, ref int __result, ref ATTRIBUTE_TYPE attribute)
        {
            if (!HasTempoSin) return;
            if (!IsGaliaOnField(faction)) return;

            int total = CountTotalAttribute(faction, _galiaBonusAttr);
            if (total < 3) return;

            if (total > __result || (total == __result && attribute != _galiaBonusAttr))
            {
                __result = total;
                attribute = _galiaBonusAttr;
            }
        }

        [HarmonyPatch(typeof(SinManager.ResonanceManager), nameof(SinManager.ResonanceManager.GetPerfectResonanceStack))]
        [HarmonyPostfix]
        private static void GaliaPerfectStack(BattleActionModel checkAction, ref int __result)
        {
            int n = GaliaPerfectCount(checkAction);
            if (n > __result)
            {
                __result = n;
            }
        }

        [HarmonyPatch(typeof(SinManager.ResonanceManager), "GetExpectedPerfectResonanceStack", new[] { typeof(BattleActionModel) })]
        [HarmonyPostfix]
        private static void GaliaExpectedPerfectStack(BattleActionModel checkAction, ref int __result)
        {
            // Dashboard preview: the wheel can be used at any point before the turn is committed
            RefreshGaliaAffinity();

            int n = GaliaPerfectCount(checkAction);
            if (n > __result)
            {
                __result = n;
            }
        }

        private static int GaliaPerfectCount(BattleActionModel action)
        {
            if (action == null || action.Model == null) return 0;

            // Galia's skills stay Neutral until they start, so use the picked sin for them
            bool isGalia = action.Model.GetUnitID() == GaliaID;
            var attr = isGalia && HasTempoSin ? _galiaBonusAttr : action.GetSkillAttributeType();
            if ((int)attr >= 11) return 0;

            var faction = action.Model.Faction;
            if (!IsGaliaOnField(faction)) return 0;

            if (HasTempoSin && attr == _galiaBonusAttr)
            {
                int total = CountTotalAttribute(faction, attr);
                return total >= 3 ? total : 0;
            }

            var list = Singleton<SinManager>.Instance.GetAttributeResonanceList(faction, attr);
            int n = list != null ? list.Count : 0;
            return n >= 3 ? n : 0;
        }

        private static bool IsGaliaOnField(UNIT_FACTION faction)
        {
            foreach (var targetModel in BattleObjectManager.Instance.GetAliveList(false))
            {
                if (targetModel.GetUnitID() == GaliaID && targetModel.Faction == faction) return true;
            }
            return false;
        }

        // Sin picked on the action wheel. NONE = nothing picked yet
        private static ATTRIBUTE_TYPE _galiaBonusAttr = ATTRIBUTE_TYPE.NONE;

        // Neutral can be picked, but it is not a sin and must never resonate
        private static bool HasTempoSin => _galiaBonusAttr <= ATTRIBUTE_TYPE.VIOLET;

        // Buffs given by argaliaActionWheel.lua, which keeps exactly one of them active
        private static readonly (string buffId, ATTRIBUTE_TYPE attribute)[] WheelBuffs =
        {
            ("FroggoArgaliaBuffWrath", ATTRIBUTE_TYPE.CRIMSON),
            ("FroggoArgaliaBuffLust", ATTRIBUTE_TYPE.SCARLET),
            ("FroggoArgaliaBuffSloth", ATTRIBUTE_TYPE.AMBER),
            ("FroggoArgaliaBuffGluttony", ATTRIBUTE_TYPE.SHAMROCK),
            ("FroggoArgaliaBuffGloom", ATTRIBUTE_TYPE.AZURE),
            ("FroggoArgaliaBuffPride", ATTRIBUTE_TYPE.INDIGO),
            ("FroggoArgaliaBuffEnvy", ATTRIBUTE_TYPE.VIOLET),
            ("FroggoArgaliaBuffNeutral", ATTRIBUTE_TYPE.NEUTRAL),
        };

        // Parsed once, on first use in battle (Lethe has registered its custom buffs by then)
        private static BUFF_UNIQUE_KEYWORD[] _wheelKeywords;

        private static void RefreshGaliaAffinity()
        {
            _galiaBonusAttr = GetWheelAffinity(UNIT_FACTION.PLAYER);
        }

        private static ATTRIBUTE_TYPE GetWheelAffinity(UNIT_FACTION faction)
        {
            _wheelKeywords ??= System.Array.ConvertAll(WheelBuffs,
                buff => Lethe.EnumInjections.CustomBuffs.ParseBuffUniqueKeyword(buff.buffId, default));

            foreach (var unit in BattleObjectManager.Instance.GetAliveList(false))
            {
                if (unit.GetUnitID() != GaliaID || unit.Faction != faction) continue;

                for (int i = 0; i < _wheelKeywords.Length; i++)
                {
                    // default = Lethe could not find the buff
                    if (_wheelKeywords[i] == default) continue;
                    if (unit.GetActivatedBuffStack(_wheelKeywords[i], true) > 0) return WheelBuffs[i].attribute;
                }
            }
            return ATTRIBUTE_TYPE.NONE;
        }

        private static int CountTotalAttribute(UNIT_FACTION faction, ATTRIBUTE_TYPE targetType)
        {
            if (targetType == ATTRIBUTE_TYPE.NONE) return 0;

            int count = 0;
            foreach (var unit in BattleObjectManager.Instance.GetAliveList(false))
            {
                if (unit.Faction != faction) continue;

                var actions = unit.GetSinActionList();
                if (actions == null) continue;

                foreach (var action in actions)
                {
                    if (action == null) continue;

                    if (unit.GetUnitID() == GaliaID)
                    {
                        count += 2;
                    }
                    else
                    {
                        var sin = action.currentSelectSin;
                        if (sin == null) continue;

                        var skill = sin.GetSkill();
                        if (skill != null && skill.GetAttributeType() == targetType)
                        {
                            count++;
                        }
                    }
                }
            }
            return count;
        }
    }   
}