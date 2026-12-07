using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SilksongAssist
{
    internal static class Prices
    {
        internal static int Scale(int price, float multiplier)
        {
            if (price <= 0 || Mathf.Approximately(multiplier, 1f))
            {
                return price;
            }

            long scaled = (long)Math.Round(price * (double)multiplier, MidpointRounding.AwayFromZero);
            return (int)Math.Max(1, Math.Min(int.MaxValue, scaled));
        }
    }

    /// <summary>
    /// Lets the death sequence run untouched, then puts the balance back and
    /// empties the corpse, so no corpse-restoring trip is required.
    /// </summary>
    [HarmonyPatch(typeof(HeroController), "Die", new[] { typeof(bool), typeof(bool) })]
    internal static class KeepRosariesPatch
    {
        private static void Postfix(ref IEnumerator __result)
        {
            if (!AssistPlugin.KeepRosariesOnDeath.Value || __result == null)
            {
                return;
            }

            __result = new RosaryRestore(__result);
        }
    }

    internal sealed class RosaryRestore : IEnumerator
    {
        private readonly IEnumerator _inner;
        private readonly int _geo;

        internal RosaryRestore(IEnumerator inner)
        {
            _inner = inner;
            PlayerData data = PlayerData.instance;
            _geo = data == null ? 0 : data.geo;
        }

        public object Current => _inner.Current;

        public bool MoveNext()
        {
            bool more = _inner.MoveNext();
            if (!more)
            {
                PlayerData data = PlayerData.instance;
                if (data != null)
                {
                    data.geo = _geo;
                    data.HeroCorpseMoneyPool = 0;
                }
            }

            return more;
        }

        public void Reset()
        {
            _inner.Reset();
        }
    }

    [HarmonyPatch(typeof(ShopItem), "get_Cost")]
    internal static class ShopPricePatch
    {
        private static void Postfix(ref int __result)
        {
            if (AssistPlugin.ShopPricesEnabled.Value)
            {
                __result = Prices.Scale(__result, AssistPlugin.ShopPriceMultiplier.Value);
            }
        }
    }

    /// <summary>The caravan and wish shops compute their cost in a nested type.</summary>
    [HarmonyPatch]
    internal static class OtherShopPricePatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            MethodBase hunter = CostOf("CaravanTroupeHunter+ShopItemInfo");
            if (hunter != null)
            {
                yield return hunter;
            }

            MethodBase quest = CostOf("SimpleQuestsShopOwner+ShopItemInfo");
            if (quest != null)
            {
                yield return quest;
            }
        }

        private static MethodBase CostOf(string typeName)
        {
            Type type = AccessTools.TypeByName(typeName);
            return type == null ? null : AccessTools.Method(type, "GetCost", Type.EmptyTypes);
        }

        private static void Postfix(ref int __result)
        {
            if (AssistPlugin.ShopPricesEnabled.Value)
            {
                __result = Prices.Scale(__result, AssistPlugin.ShopPriceMultiplier.Value);
            }
        }
    }

    /// <summary>
    /// Station fares are passed to a yes/no prompt. The overload is located by its
    /// shape, and only prompts that mention rosaries are scaled.
    /// </summary>
    [HarmonyPatch]
    internal static class StationPricePatch
    {
        private static readonly string[] RosaryWords = { "rosar", "rosár", "rosari", "розар" };

        private static MethodBase TargetMethod()
        {
            foreach (MethodInfo method in typeof(DialogueYesNoBox).GetMethods(
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                ParameterInfo[] parameters = method.GetParameters();
                if (method.Name == "Open"
                    && parameters.Length == 13
                    && parameters[4].ParameterType == typeof(CurrencyType)
                    && parameters[5].ParameterType == typeof(int))
                {
                    return method;
                }
            }

            return null;
        }

        private static void Prefix(string text, CurrencyType currencyType, ref int currencyAmount)
        {
            if (!AssistPlugin.StationPricesEnabled.Value
                || currencyType != CurrencyType.Money
                || currencyAmount <= 0
                || string.IsNullOrEmpty(text))
            {
                return;
            }

            string lower = text.ToLowerInvariant();
            for (int i = 0; i < RosaryWords.Length; i++)
            {
                if (lower.Contains(RosaryWords[i]))
                {
                    currencyAmount = Prices.Scale(currencyAmount, AssistPlugin.StationPriceMultiplier.Value);
                    return;
                }
            }
        }
    }
}
