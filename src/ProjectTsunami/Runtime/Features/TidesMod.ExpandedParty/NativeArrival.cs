// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer

using System;
using System.Reflection;
using Game.Character;
using HarmonyLib;
using InXile;
using InXile.Combat;
using InXile.SaveLoad;
using ProjectTsunami.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TidesMod.ExpandedParty
{
    // A linked exit admits one matching entrance. While the game computes
    // that formation, adjust only overlapping extra slots before the native placement.
    internal static class NativeArrival
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public |
            BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        private static readonly FieldInfo RemoveMembers = typeof(SceneTransition).GetField("removeCompanions", Instance);
        private static readonly FieldInfo Target = typeof(SceneTransitionManager).GetField("newSceneName", Instance);
        private static readonly PropertyInfo NewSession = typeof(SceneTransitionManager).GetProperty("IsNewSession", Instance);
        private static ModuleLog log;
        private static int capacity;
        private static bool warned;
        [ThreadStatic] private static Route pending;
        [ThreadStatic] private static Batch batch;

        private sealed class Route
        {
            internal string Destination;
            internal Scene From;
            internal int Count;
            internal float Time;
            internal bool Repeat;
            internal int FirstFrame, FirstPoint;
        }

        private sealed class Batch
        {
            internal StartPoint Point;
            internal int Frame, Next;
            internal Party Party;
            internal PartyMemberAI[] Roster;
        }

        internal static void Install(Harmony harmony, int maximum, ModuleLog logger)
        {
            if (harmony == null || logger == null) throw new ArgumentNullException("harmony/logger");
            if (maximum < 5 || maximum > 8) throw new ArgumentOutOfRangeException("maximum");
            if (log != null) throw new InvalidOperationException("Arrival handling is already installed.");

            MethodInfo exit = typeof(SceneTransition).GetMethod("TransitionToNewScene", Instance, null, Type.EmptyTypes, null);
            MethodInfo spawn = typeof(StartPoint).GetMethod("SpawnPartyHere", Instance, null, Type.EmptyTypes, null);
            MethodInfo position = typeof(PartyMemberAI).GetMethod("CalculateFormationPosition", Instance, null,
                new[] { typeof(Vector3), typeof(bool), typeof(bool), typeof(int).MakeByRefType() }, null);
            if (exit == null || spawn == null || position == null || position.ReturnType != typeof(Vector3)
                || exit.ReturnType != typeof(void) || spawn.ReturnType != typeof(void)
                || exit.GetMethodBody() == null || spawn.GetMethodBody() == null || position.GetMethodBody() == null
                || RemoveMembers == null || RemoveMembers.FieldType != typeof(bool)
                || Target == null || Target.FieldType != typeof(string)
                || NewSession == null || NewSession.PropertyType != typeof(bool) || !NewSession.CanRead)
                throw new MissingMemberException("Unsupported native party arrival interface.");

            // The owning module removes all three hooks on shutdown or partial installation.
            RuntimePatches.Add(harmony, position, null, new HarmonyMethod(typeof(NativeArrival), "Result"));
            harmony.Patch(spawn, new HarmonyMethod(typeof(NativeArrival), "Begin"),
                new HarmonyMethod(typeof(NativeArrival), "End"), null, new HarmonyMethod(typeof(NativeArrival), "EndOnFailure"));
            RuntimePatches.Add(harmony, exit, new HarmonyMethod(typeof(NativeArrival), "Depart"), null);
            capacity = maximum;
            warned = false;
            log = logger;
            log.LogInfo("EXPANDED_PARTY_ARRIVAL_INSTALLED maximum=" + maximum);
        }

        internal static void Shutdown()
        {
            capacity = 0;
            pending = null;
            batch = null;
            log = null;
        }

        private static void Fallback()
        {
            pending = null;
            batch = null;
            if (warned || log == null) return;
            warned = true;
            try { log.LogWarning("EXPANDED_PARTY_ARRIVAL_UNAVAILABLE nativePlacementPreserved=true"); }
            catch (Exception) { /* A failing logger must not interrupt a native transition. */ }
        }

        private static bool Blocked()
        {
            return GameState.ApplicationQuitting || GameState.s_playerCharacter == null || GameState.s_playerCharacter.PC == null
                || CombatState.IsInCombatIncludingStartupAndShutdown() || Cutscene.CutsceneActive
                || Conditionals.IsInConversation() || SaveLoadExecutor.IsSaving() || SaveLoadExecutor.IsLoadingData();
        }

        private static void Depart(SceneTransition __instance)
        {
            pending = null;
            try
            {
                if (log == null || batch != null || __instance == null || !__instance.isActiveAndEnabled
                    || (__instance.GetType() != typeof(SceneTransition) && __instance.GetType() != typeof(SceneTransition_Crisis))
                    || GameState.IsLoading || Blocked() || (bool)RemoveMembers.GetValue(__instance)
                    || __instance.gameObject.scene != SceneManager.GetActiveScene()) return;
                Party party = Party.GetInstance();
                int count = party == null ? 0 : party.GetPartyMemberCount();
                if (count < 5 || count > capacity) return;
                var map = WorldMap.Instance;
                var target = map == null ? null : map.GetMap(__instance.LinkedScene);
                if (target == null || target.IsBeta || target.Visibility == MapData.VisibilityType.DeveloperOnly
                    || string.IsNullOrEmpty(target.SceneName) || map.GetMapType(target) != __instance.LinkedScene) return;
                pending = new Route {
                    Count = count, From = SceneManager.GetActiveScene(),
                    Destination = target.SceneName, Time = Time.realtimeSinceStartup
                };
            }
            catch (Exception) { Fallback(); }
        }

        private static void Begin(StartPoint __instance)
        {
            Route route = pending;
            pending = null;
            batch = null;
            try
            {
                if (log == null || route == null || route.Count > capacity) return;
                float elapsed = Time.realtimeSinceStartup - route.Time;
                if (!(elapsed >= 0f && elapsed <= 180f) || !MonoBehaviourSingleton<SceneTransitionManager>.HasInstance()) return;
                var manager = SceneTransitionManager.GetInstance();
                if (manager == null || !manager.InTransition || (bool)NewSession.GetValue(manager, null)
                    || SaveLoadExecutor.IsSaving() || SaveLoadExecutor.IsLoadingData()) return;
                Scene scene = SceneManager.GetActiveScene();
                if (__instance == null || !__instance.isActiveAndEnabled || __instance.gameObject.scene != scene
                    || scene == route.From || !string.Equals(scene.name, route.Destination, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(scene.name, (string)Target.GetValue(manager), StringComparison.OrdinalIgnoreCase)) return;

                // GameState.IsLoading may still be true when the destination runs Start.
                // Start can place an exact exterior entrance, clear WaitingForStart and then
                // immediately apply its exterior fallback. Permit a single second placement
                // only on the very same start object and frame. Every other gate still runs.
                if (route.Repeat)
                {
                    if (Time.frameCount != route.FirstFrame || __instance.GetInstanceID() != route.FirstPoint) return;
                }
                else if (!StartPoint.s_WaitingForStart) return;
                if (Blocked() || __instance.Location == StartPoint.PointLocation.Respawn01
                    || __instance.Location == StartPoint.PointLocation.Respawn02
                    || __instance.Location == StartPoint.PointLocation.Respawn03) return;
                var player = GameState.s_playerCharacter;
                if (player.StartPointLink == StartPoint.PointLocation.ReferenceByName)
                {
                    if (string.IsNullOrEmpty(player.StartPointName)
                        || !string.Equals(player.StartPointName, __instance.gameObject.name, StringComparison.Ordinal)) return;
                }
                else if (player.StartPointLink != __instance.Location) return;

                Party party = Party.GetInstance();
                var roster = party == null ? null : party.PartyMembers;
                if (roster == null || roster.Length < route.Count || party.GetPartyMemberCount() != route.Count) return;
                var active = new PartyMemberAI[route.Count];
                for (int i = 0; i < active.Length; i++)
                {
                    var member = roster[i];
                    PC actor = member == null ? null : member.Mob as PC;
                    if (actor == null || actor.IsDead() || actor.IsReflection || !actor.gameObject.activeInHierarchy
                        || member.Secondary || member.Slot != i || !party.IsInParty(actor)
                        || (i == 0 && actor != player.PC)) return;
                    active[i] = member;
                }
                batch = new Batch { Point = __instance, Party = party, Roster = active, Frame = Time.frameCount };
                if (!route.Repeat && StartPoint.LocationIsExterior(__instance.Location))
                {
                    route.Repeat = true;
                    route.FirstPoint = __instance.GetInstanceID();
                    route.FirstFrame = Time.frameCount;
                    pending = route;
                }
            }
            catch (Exception) { Fallback(); }
        }

        private static void End() { batch = null; }
        private static void EndOnFailure(Exception __exception)
        {
            batch = null;
            if (__exception != null) pending = null;
        }

        // Only the exact overload and argument pattern used inside SpawnPartyHere.
        private static void Result(PartyMemberAI __instance, Vector3 __0, bool __1, bool __2, ref Vector3 __result)
        {
            Batch current = batch;
            if (current == null || log == null) return;
            try
            {
                int index = current.Next;
                if (current.Frame != Time.frameCount || current.Point == null || current.Point.transform.position != __0
                    || __1 || !__2 || current.Party != Party.GetInstance() || index >= current.Roster.Length
                    || current.Roster[index] != __instance || __instance.Slot != index
                    || current.Party.PartyMembers[index] != __instance)
                {
                    batch = null;
                    return;
                }
                current.Next++;
                if (index < 4 || index >= capacity) return;
                var mover = __instance.GetComponent<AbstractMover>();
                if (mover == null || mover.enabled || Blocked()) return;
                Vector3 proposal;
                if (TryProposal(current.Roster, index, __result, out proposal)) __result = proposal;
            }
            catch (Exception) { Fallback(); }
        }

        private static bool Valid(Vector3 point)
        {
            return !float.IsNaN(point.sqrMagnitude) && !float.IsInfinity(point.sqrMagnitude);
        }

        private static bool Agent(PartyMemberAI member, out NavMeshAgent agent)
        {
            PC actor = member == null ? null : member.Mob as PC;
            agent = actor == null ? null : actor.NavMeshAgent;
            return actor != null && !actor.IsDead() && !actor.IsReflection && actor.gameObject.activeInHierarchy
                && !member.Secondary && agent != null && agent.radius > 0f && agent.radius <= 2f
                && agent.height >= agent.radius * 2f && agent.height <= 8f && agent.areaMask != 0;
        }

        private static bool Clear(Vector3 point, PartyMemberAI[] roster, int slot, float radius, float margin)
        {
            for (int i = 0; i < slot; i++)
            {
                var previous = roster[i];
                Vector3 delta = previous.transform.position - point;
                float required = radius + previous.Mob.NavMeshAgent.radius + margin;
                if (Math.Abs(delta.y) < .65f && delta.x * delta.x + delta.z * delta.z < required * required) return false;
            }
            return true;
        }

        private static bool Solid(Collider hit, PartyMemberAI[] roster)
        {
            if (hit == null || hit.isTrigger) return true;
            PC actor = hit.GetComponentInParent<PC>();
            if (actor != null)
                foreach (var member in roster)
                    if (member != null && actor == member.Mob) return false;
            return true;
        }

        private static bool TryProposal(PartyMemberAI[] roster, int slot, Vector3 raw, out Vector3 proposal)
        {
            proposal = raw;
            if (roster == null || slot < 4 || slot >= capacity || slot >= roster.Length || !Valid(raw)) return false;
            NavMeshAgent agent;
            if (!Agent(roster[slot], out agent)) return false;
            for (int i = 0; i < slot; i++)
            {
                NavMeshAgent prior;
                if (!Agent(roster[i], out prior) || !Valid(roster[i].transform.position)) return false;
            }
            // Match the projection which the game performs immediately after this result.
            NavMeshHit ground;
            if (!NavMesh.SamplePosition(raw, out ground, 100f, -1) || !Valid(ground.position)) return false;
            Vector3 origin = ground.position;
            if (Clear(origin, roster, slot, agent.radius, 0f)) return false;

            int mask = agent.areaMask;
            Vector3 leader = roster[0].transform.position;
            NavMeshHit first, start;
            if (!NavMesh.SamplePosition(origin, out start, .15f, mask) || !NavMesh.SamplePosition(leader, out first, .55f, mask)
                || !Valid(start.position) || !Valid(first.position)) return false;
            Vector3 away = origin - leader;
            float angle = away.x * away.x + away.z * away.z < .001f ? 0f : Mathf.Atan2(away.z, away.x);
            var path = new NavMeshPath();
            for (int ring = 0; ring < 4; ring++)
            {
                float reach = Math.Max(.7f, agent.radius * 2f + .30f) + ring * .32f;
                if (reach > 1.8f) break;
                for (int j = 0; j < 16; j++)
                {
                    // Try either side of the original formation first.
                    float a = angle + Mathf.PI * (.5f + (j % 2) + (j / 2) * .125f);
                    var test = origin + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * reach;
                    NavMeshHit landing, blocked, actual;
                    if (!NavMesh.SamplePosition(test, out landing, .18f, mask) || !Valid(landing.position)
                        || !NavMesh.SamplePosition(landing.position, out actual, 100f, -1)
                        || !Valid(actual.position) || Vector3.Distance(actual.position, landing.position) > .02f) continue;
                    Vector3 point = actual.position, delta = point - origin;
                    float length = delta.magnitude;
                    if (Math.Abs(delta.y) > .35f || length < .25f || length > 1.85f) continue;
                    if (!Clear(point, roster, slot, agent.radius, .24f)) continue;
                    if (NavMesh.Raycast(start.position, point, out blocked, mask)) continue;
                    if (!NavMesh.CalculatePath(first.position, point, mask, path)
                        || path.status != NavMeshPathStatus.PathComplete) continue;
                    float radius = agent.radius;
                    Vector3 bottom = origin + Vector3.up * (radius + .1f);
                    Vector3 top = origin + Vector3.up * Math.Max(radius + .1f, agent.height - radius);
                    bool collision = false;
                    foreach (var hit in Physics.OverlapCapsule(bottom + delta, top + delta, radius, ~0, QueryTriggerInteraction.Collide))
                        if (Solid(hit, roster)) { collision = true; break; }
                    if (collision) continue;
                    foreach (var hit in Physics.CapsuleCastAll(bottom, top, radius, delta.normalized, length, ~0, QueryTriggerInteraction.Collide))
                        if (Solid(hit.collider, roster)) { collision = true; break; }
                    if (collision) continue;
                    proposal = landing.position;
                    return true;
                }
            }
            return false;
        }
    }
}
