// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Character;
using InXile;
using InXile.Inventory;
using InXile.Merchants;
using UnityEngine;
using UnityEngine.UI;
using inXile.UI;
using inXile.UI.TTON;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        private static readonly FieldInfo exFogImage = typeof(MapWindow).GetField("fogImage",BindingFlags.NonPublic|BindingFlags.Instance);
        private static RawImage exFogLayer;
        private static Color exFogOriginal, exFogTransparent;
        private static void ExRestoreFog()
        {
            if (exFogLayer != null && exFogLayer.color == exFogTransparent) exFogLayer.color = exFogOriginal;
            exFogLayer = null;
        }
        private static void ExMapLayer()
        {
            if (ex.Terrain == 0 || exFogImage == null || !ExClear() || CombatInProgress() || !UIManager.CreatedInstance
                || !Windows.IsWindowActiveInHierarchy(typeof(MapWindow))) { ExRestoreFog(); return; }
            MapWindow window = Windows.GetWindow<MapWindow>();
            RawImage image = window == null ? null : exFogImage.GetValue(window) as RawImage;
            if (exFogLayer != image) ExRestoreFog();
            if (image == null || !image.isActiveAndEnabled || image.texture == null || image == exFogLayer) return;
            AreaMapRender render = exMapRender.GetValue(window) as AreaMapRender;
            if (render == null || render.FogRenderTexture != image.texture || image.color.a <= 0) return;
            // Only the map overlay becomes transparent. Fog, visibility, events and icons remain native.
            exFogLayer = image;
            exFogOriginal = exFogTransparent = image.color;
            exFogTransparent.a = 0;
            image.color = exFogTransparent;
        }

        private static readonly HashSet<int> exTrapCache = new HashSet<int>();
        private static float exNextScan;
        private static bool ExWatchTraps()
        {
            if (ex.Notify == 0 || Time.realtimeSinceStartup < exNextScan || FogOfWar.Instance == null
                || exPlayer.GetComponent<TimeController>() == null) return false;
            exNextScan = Time.realtimeSinceStartup + .45f;
            bool pause = false;
            Vector3 origin = exPlayer.transform.position;
            foreach (Collider hit in Physics.OverlapSphere(origin,6f,~0,QueryTriggerInteraction.Collide))
            {
                if (hit == null || hit.gameObject.scene != exScene || !hit.enabled || !hit.isTrigger) continue;
                TrapTriggerGeneric trap = hit.GetComponentInParent<TrapTriggerGeneric>();
                if (trap == null || !trap.isActiveAndEnabled || Math.Abs(hit.bounds.center.y - origin.y) > 2f
                    || !FogOfWar.PointVisibleInFog(trap.transform.position)) continue;
                if (exTrapCache.Add(trap.GetInstanceID())) pause = true;
            }
            if (pause && !GameState.Paused) GameState.Paused = true;
            return pause;
        }

        private static void ExRestPoints(PC __0, ref int __1)
        {
            if (ex.Rest == 100 || __1 <= 0) return;
            try
            {
                if (!ExClear() || CombatInProgress() || !ExMember(__0)) return;
                int capacity = 0;
                foreach (Stat st in exPools)
                {
                    if (st == Stat.Health) continue;
                    StatPool pool = __0.GetStat(st);
                    if (pool == null || pool.Current < 0 || pool.Maximum < pool.Current || pool.Maximum > 9999) return;
                    capacity += pool.Maximum-pool.Current;
                }
                if (capacity >= __1) __1 = ExplorationPolicy.Scale(__1,ex.Rest,capacity,false);
            }
            catch { ex.Rest = 100; exErrors++; }
        }

        private static bool ExRewardHook()
        {
            return ExHook("shins",typeof(Scripts),"GivePlayerMoney","ExReward",null,typeof(int));
        }

        private static void ExReward(ref int __0)
        {
            // The editor requests an absolute wallet balance. Only scale ordinary gameplay awards.
            if (DirectWalletChange || ex.Shins == 100 || __0 <= 0) return;
            try
            {
                if (!ExStandard() || exPlayer.shins < 0 || PartyInventory.GetInstance() == null
                    || PartyInventory.GetInstance().Money == null || PartyInventory.GetInstance().Money.Amount != exPlayer.shins) return;
                __0 = ExplorationPolicy.Scale(__0,ex.Shins,int.MaxValue - exPlayer.shins,false);
            }
            catch { ex.Shins = 100; exErrors++; }
        }

        private static readonly Type exTransaction = typeof(PlayerToMerchantMoneyBasedTrade).GetNestedType("TransactionData",BindingFlags.NonPublic);
        private static PropertyInfo exPrice, exSeller, exBuyer;
        private static bool ExPriceHook()
        {
            if (exTransaction == null) return false;
            exPrice = exTransaction.GetProperty("Price");
            exSeller = exTransaction.GetProperty("Seller");
            exBuyer = exTransaction.GetProperty("Buyer");
            return exPrice != null && exSeller != null && exBuyer != null && exPrice.GetSetMethod(true) != null
                && exPrice.PropertyType == typeof(int) && ExHook("price",exTransaction,"DetermineCost",null,"ExQuote");
        }

        private static void ExQuote(object __instance)
        {
            if (ex.Sales == 100 && ex.Buys == 100) return;
            try
            {
                if (!ExStandard()) return;
                TradeParty seller = exSeller.GetValue(__instance,null) as TradeParty;
                TradeParty buyer = exBuyer.GetValue(__instance,null) as TradeParty;
                int rate = seller is PlayerPartyTradeParty && buyer is MerchantTradeParty ? ex.Sales
                    : seller is MerchantTradeParty && buyer is PlayerPartyTradeParty ? ex.Buys : 100;
                if (rate == 100 || seller.Money == null || seller.Money.Amount < 0) return;
                int raw = (int)exPrice.GetValue(__instance,null);
                int scaled = ExplorationPolicy.Scale(raw,rate,int.MaxValue-seller.Money.Amount,false);
                if (scaled != raw) exPrice.SetValue(__instance,scaled,null);
            }
            catch { ex.Buys = ex.Sales = 100; exErrors++; }
        }

        private void ExUtilityMenu()
        {
            string here = Clean(GUIUtils.GetSceneDisplayName(scene.name));
            See(here,Clean(scene.name));
            if (WorldTime.Instance != null) See(T("exDays"),N(WorldTime.Instance.GetDaysPassed())+" · "+T("exDayHint"));
            Vector3 original = hero.transform.position;
            if (ExMapSupported() && exFogImage != null && FogOfWar.Instance != null)
                ExToggle("Terrain",delegate {return ex.Terrain;},delegate(int n){ex.Terrain=n; if (n==0) ExRestoreFog();},null,null);
            if (!ExConflict(KeyCode.M))
            {
                Vector3? prior = exMarker;
                int before = prior.HasValue ? 1 : 0;
                Edit(T("exMark"),here+" · "+T("exMarkHint"),before,0,1,1-before,"exSession",
                    delegate {return ExClear() && exMarker == prior && hero.transform.position == original && !ExConflict(KeyCode.M);},
                    delegate(int value) { exMarker = value == 0 ? (Vector3?)null : original; return Readback(exMarker.HasValue?1:0,value); });
            }
            ExToggle("Notify",delegate {return ex.Notify;},delegate(int n){ex.Notify=n;},null,null);
            ExToggle("Avoid",delegate {return ex.Avoid;},delegate(int n){ex.Avoid=n;},null,null);
            See(T("triggers"),N(exTrapCache.Count)+" · "+T("triggerInfo"));
            ExPercent("Rest",delegate {return ex.Rest;},delegate(int n){ex.Rest=n;},50,200,delegate {
                return ExHook("rest",typeof(RestWindow),"Initialize","ExRestPoints",null,typeof(PC),typeof(int));
            });
            ExPercent("Sales",delegate {return ex.Sales;},delegate(int n){ex.Sales=n;},50,200,ExPriceHook);
            ExPercent("Buys",delegate {return ex.Buys;},delegate(int n){ex.Buys=n;},50,200,ExPriceHook);
            ExPercent("Shins",delegate {return ex.Shins;},delegate(int n){ex.Shins=n;},50,300,ExRewardHook);
            if (AwardScaling.Ready) See(T("xpPercent"),N(AwardScaling.Scale)+"% · "+T("world"));
        }

        private static Type ExStatsApi()
        {
            foreach (Assembly mod in AppDomain.CurrentDomain.GetAssemblies())
            {
                string name = mod.GetName().Name;
                if (name != "Assembly-CSharp" && name != "Assembly-CSharp-firstpass" && name != "Steamworks.NET") continue;
                Type type = mod.GetType("Steamworks.SteamUserStats",false);
                if (type != null) return type;
            }
            return null;
        }

        private void ExAchievementMenu()
        {
            ExPrivacyMenu();
            bool local = !Conditionals.IsBeta() && MonoBehaviourSingleton<AchievementManager>.HasInstance();
            bool steam = SteamManagerInXile.Instance != null && SteamManagerInXile.Instance.IsSteamEnabled();
            See(T("achievement"),T(local?"managerReady":"managerMissing")+" · "+T(steam?"steamReady":"steamUnknown"));
            See(T("exGate"),T("exNoGate")+" · "+T("awardsUnknown"));
            // A local event flag can be set even when no storefront received it.
            // Only a successful read may present an account state.
            Type stats = steam && local ? ExStatsApi() : null;
            MethodInfo attr = stats == null ? null : stats.GetMethod("GetAchievementDisplayAttribute",new[] {typeof(string),typeof(string)});
            MethodInfo read = stats == null ? null : stats.GetMethod("GetAchievement",new[] {typeof(string),typeof(bool).MakeByRefType()});
            if (attr == null || read == null || !attr.IsStatic || !read.IsStatic || read.ReturnType != typeof(bool))
            {
                See(T("exSearch"),T("exService"));
                return;
            }
            int count = 0;
            foreach (string key in Enum.GetNames(typeof(Achievement)))
            {
                try
                {
                    string title = attr.Invoke(null,new object[] {key,"name"}) as string;
                    if (string.IsNullOrEmpty(title)) continue;
                    string description = attr.Invoke(null,new object[] {key,"desc"}) as string;
                    string hidden = attr.Invoke(null,new object[] {key,"hidden"}) as string;
                    object[] args = new object[] {key,false};
                    bool success = (bool)read.Invoke(null,args);
                    bool unlocked = success && (bool)args[1];
                    if (!unlocked && hidden != "0") continue;
                    string state = T(!success ? "awardsUnknown" : unlocked ? "exUnlocked" : "exLocked");
                    See(Clean(title),state+" · "+Clean(description),key);
                    ++count;
                }
                catch { incomplete = true; break; }
            }
            if (count == 0) See(T("exSearch"),T("exService"));
        }
    }
}
