// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Character;
using InXile;
using InXile.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using inXile.UI;
using inXile.UI.TTON;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        private static readonly KeyCode[][] exLayouts = {
            new[] {KeyCode.W,KeyCode.S,KeyCode.A,KeyCode.D},
            new[] {KeyCode.I,KeyCode.K,KeyCode.J,KeyCode.L}
        };
        private static readonly FieldInfo exGait = typeof(PADLMover).GetField("forceMoveSpeed",BindingFlags.Instance|BindingFlags.NonPublic);
        private static readonly FieldInfo exMapImage = typeof(MapWindow).GetField("mapImage",BindingFlags.Instance|BindingFlags.NonPublic);
        private static readonly FieldInfo exMapRender = typeof(MapWindow).GetField("mapRender",BindingFlags.Instance|BindingFlags.NonPublic);
        private static readonly PropertyInfo exOrigin = typeof(AreaMapRender).GetProperty("worldOrigin",BindingFlags.Instance|BindingFlags.NonPublic);
        private static readonly PropertyInfo exMapX = typeof(AreaMapRender).GetProperty("MapBoundsX",BindingFlags.Instance|BindingFlags.NonPublic);
        private static readonly PropertyInfo exMapY = typeof(AreaMapRender).GetProperty("MapBoundsY",BindingFlags.Instance|BindingFlags.NonPublic);
        private sealed class ExIntent
        {
            internal PartyMemberAI[] selection;
            internal Vector3 destination;
            internal float expires;
        }
        private static ExIntent exPending;
        private static Vector3? exMarker;
        private static bool exHeld, exWaitRelease, exTimingPending;
        private static float exNextOrder, exToggleTime, exFollowUntil;
        private static int exRejectedMoves, exDirection;
        private static CameraMoveInfo exTracking;
        private static PartyMemberAI exFollowTarget;
        private static PartyMemberAI[] exFollowSelection;
        private static readonly ExplorationPolicy.Timing exWalkSamples = new ExplorationPolicy.Timing();
        private static readonly ExplorationPolicy.Timing exRunSamples = new ExplorationPolicy.Timing();
        private static readonly ExplorationPolicy.Timing exFrameSamples = new ExplorationPolicy.Timing();

        private static bool ExSpeedHook()
        {
            return exGait != null && exGait.FieldType == typeof(PADLMover.ForceMoveSpeed)
                && ExHook("pace",typeof(PADLMover),"get_Speed",null,"ExMovementRate");
        }

        // A completed ordinary move can leave FORCE_RUN set. Only the current live task can disambiguate it.
        private static bool ExOrdinaryMove(PartyMemberAI actor)
        {
            var command = actor.GetCurrentBehaviorData();
            if (command == null || command.myType != AIBehaviorController.BehaviorData.ActionType.COMMAND) return false;
            var tree = command.GetActiveBehaviorTree();
            if (tree == null || tree.Group != (int)AIBehaviorController.BehaviorGroups.SIMPLE_MOVE) return false;
            var tasks = tree.GetActiveTasks();
            var move = tasks != null && tasks.Count == 1 ? tasks[0] as MoveToPoint : null;
            return move != null && move.GetType() == typeof(MoveToPoint)
                && move.executeAsWalk != null && !move.executeAsWalk.Value
                && move.executeAsRun != null && !move.executeAsRun.Value
                && move.joystickMode != null && !move.joystickMode.Value
                && move.willAttack != null && !move.willAttack.Value
                && move.willUse != null && !move.willUse.Value;
        }

        private static void ExMovementRate(PADLMover __instance, ref float __result)
        {
            if (__result <= .01f || ex.Gait == 0 && ex.Walk == 100 && ex.Run == 100 && ex.Hidden == 100) return;
            try
            {
                if (__instance == null || __instance.Frozen || CombatInProgress() || !ExClear()) return;
                PartyMemberAI member = __instance.GetComponent<PartyMemberAI>();
                PC pc = member == null ? null : member.Mob as PC;
                Party roster = Party.GetInstance();
                if (pc == null || pc.IsReflection || pc.IsDead() || roster == null || !roster.IsInParty(member)
                    || member.Secondary || !member.IsMoving || member.IsUsingAbility || member.IsThinking) return;
                PADLMover.ForceMoveSpeed forced = (PADLMover.ForceMoveSpeed)exGait.GetValue(__instance);
                // Scripted forced movement has priority over a player preference.
                if (forced != PADLMover.ForceMoveSpeed.USE_DEFAULT
                    && (forced != PADLMover.ForceMoveSpeed.FORCE_RUN || !ExOrdinaryMove(member))) return;
                bool hidden = false;
                if (ex.Hidden != 100)
                    foreach (Fettle f in pc.GetFettles())
                        if (f is Fettle_Imperceptible && ((Fettle_Imperceptible)f).IsUntargetable()) { hidden = true; break; }
                float normalWalk = __instance.WalkSpeed, normalRun = __instance.RunSpeed;
                if (normalWalk <= 0 || normalRun < normalWalk || normalRun > 100) return;
                bool walk = ex.Gait == 1 || ex.Gait == 0 && __result <= normalWalk;
                int factor = ExplorationPolicy.GaitFactor(hidden,walk,ex.Walk,ex.Run,ex.Hidden);
                float native = __result;
                // Change only the transient animation drive. The same result feeds
                // root motion and gait. Preserve deceleration, script fields and agent caps.
                if (ex.Gait == 1) native = Math.Min(native,normalWalk);
                __result = Math.Min(normalRun*1.75f,native * factor / 100f);
                if (exTimingPending && member.Selected && ex.Gait == exDirection && __result > .1f)
                {
                    float dt = Time.realtimeSinceStartup - exToggleTime;
                    if (dt >= 0 && dt <= 2)
                    {
                        (walk ? exWalkSamples : exRunSamples).Record(dt);
                        exFrameSamples.Record(Time.unscaledDeltaTime);
                    }
                    exTimingPending = false;
                }
            }
            catch { ex.Gait = 0; ex.Hidden = ex.Walk = ex.Run = 100; exErrors++; }
        }

        private static bool ExMovementClear(bool map,bool controller17=false)
        {
            if (exOpen || !exFocused || !ExClear() || CombatInProgress() || !UIManager.CreatedInstance
                || !MonoBehaviourSingleton<InputManager>.HasInstance() || !MonoBehaviourSingleton<InterruptManager>.HasInstance()
                || MonoBehaviourSingleton<InterruptManager>.GetInstance().HasInputBlockingInterrupt()
                // This manager is created lazily on first targeting. A missing instance
                // cannot own a routine. Avoid creating it just to test movement.
                || (MonoBehaviourSingleton<AbilityTargetingRoutineManager>.HasInstance() && AbilityTargetingRoutineManager.HasRoutine)
                || GameCursor.ActiveCursorIsTargetting || GameState.s_playerCharacter.Casting || GameState.s_playerCharacter.Attacking) return false;
            InputManager input = MonoBehaviourSingleton<InputManager>.GetInstance();
            if (input == null || (!controller17 && input.IsGamepadActive()) || input.DisableInputForConversation || input.DisableInputForCutscene) return false;
            EventSystem events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject != null
                && events.currentSelectedGameObject.GetComponentInParent<InputField>() != null) return false;
            if (map) return Windows.IsWindowActiveInHierarchy(typeof(MapWindow)) && UIManager.Instance.ActiveWindows.Count == 1;
            return !GameState.Paused && InputBlocker.Instance != null && !InputBlocker.Instance.InputBlocked
                && !Windows.IsAnyWindowVisible() && !Windows.IsAnyWindowOpen();
        }

        private static bool ExChord()
        {
            return (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
                && Input.GetKey(KeyCode.LeftAlt) && !Input.GetKey(KeyCode.RightAlt)
                && !Input.GetKey(KeyCode.AltGr) && !Input.GetKey(KeyCode.LeftWindows) && !Input.GetKey(KeyCode.RightWindows)
                && !Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.RightShift);
        }

        private static bool ExConflict(KeyCode key)
        {
            if (GameState.Controls == null || GameState.Controls.Controls == null) return true;
            foreach (List<KeyControl> map in GameState.Controls.Controls)
                if (map != null)
                    foreach (KeyControl binding in map)
                        if (binding.KeyCode == key && binding.CtrlKey && binding.AltKey && !binding.ShiftKey) return true;
            return false;
        }

        private static bool ExKeyboardAllowed(int layout)
        {
            if (layout == 0) return true;
            if (layout < 1 || layout > exLayouts.Length) return false;
            foreach (KeyCode key in exLayouts[layout-1]) if (ExConflict(key)) return false;
            return true;
        }

        private static bool ExMapSupported()
        {
            return exMapImage != null && exMapRender != null && exOrigin != null && exMapX != null && exMapY != null;
        }

        private static bool ExLocalPoint(MapWindow window,out Vector3 target)
        {
            return ExMapPick(window,Input.mousePosition,out target);
        }

        private static bool ExMapPick(MapWindow window,Vector3 screenPoint,out Vector3 target)
        {
            target = Vector3.zero;
            if (window == null || !ExMapSupported() || Camera.main == null) return false;
            RawImage image = exMapImage.GetValue(window) as RawImage;
            AreaMapRender render = exMapRender.GetValue(window) as AreaMapRender;
            if (image == null || !image.isActiveAndEnabled || render == null || image.texture != render.RenderTexture
                || image.canvas == null || render.LevelWidth <= 0 || render.LevelHeight <= 0) return false;
            RectTransform rect = image.rectTransform;
            Camera camera = image.canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : image.canvas.worldCamera;
            if (image.canvas.renderMode != RenderMode.ScreenSpaceOverlay && camera == null) camera = UIManager.Camera;
            if (!RectTransformUtility.RectangleContainsScreenPoint(rect,screenPoint,camera)) return false;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,screenPoint,camera,out local)) return false;
            Rect pixels = rect.rect, uv = image.uvRect;
            float u = uv.x + (local.x-pixels.xMin)/pixels.width*uv.width;
            float v = uv.y + (local.y-pixels.yMin)/pixels.height*uv.height;
            if (!ExplorationPolicy.ValidSample(u,v)) return false;
            Vector3 start = (Vector3)exOrigin.GetValue(render,null);
            Vector3 x = (Vector3)exMapX.GetValue(render,null), y = (Vector3)exMapY.GetValue(render,null);
            if (Mathf.Abs(Vector3.Dot(x.normalized,y.normalized)) > .001f) return false;
            Vector3 sample = start + u*x + v*y;
            int layer = LayerMask.NameToLayer("Walkable");
            if (layer < 0) return false;
            Vector3 axis = Camera.main.transform.forward;
            RaycastHit[] hits = Physics.RaycastAll(sample-500f*axis,axis,1000f,1 << layer,QueryTriggerInteraction.Ignore);
            if (hits.Length != 1) return false;
            target = hits[0].point;
            float x2,y2;
            render.WorldToMap(target,out x2,out y2);
            return Math.Abs(x2/render.LevelWidth-u) < .002f && Math.Abs(y2/render.LevelHeight-v) < .002f;
        }

        private static PartyMemberAI[] ExSelection()
        {
            Party party = Party.GetInstance();
            if (party == null) return null;
            List<PartyMemberAI> list = new List<PartyMemberAI>(8);
            foreach (PartyMemberAI member in party.PartyMembers)
            {
                if (member == null || !member.Selected) continue;
                PC actor = member.Mob as PC;
                if (actor == null || actor.IsDead() || actor.IsReflection || member.Secondary || !member.isActiveAndEnabled
                    || !party.IsSelected(member) || member.IsUsingAbility || member.IsThinking || member.IsPerformingCommand && !member.IsMoving
                    || actor.NavMeshAgent == null || !actor.NavMeshAgent.isActiveAndEnabled || !actor.NavMeshAgent.isOnNavMesh
                    || actor.NavMeshAgent.isOnOffMeshLink || actor.NavMeshAgent.pathPending || list.Contains(member)) return null;
                list.Add(member);
            }
            return list.Count > 0 && list.Count <= 8 && list.Count == party.GetSelectedPartyMemberCount() ? list.ToArray() : null;
        }

        private static bool ExSameSelection(PartyMemberAI[] a,PartyMemberAI[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i=0; i<a.Length; i++) if (a[i] == null || !ReferenceEquals(a[i],b[i])) return false;
            return true;
        }

        private static bool ExHazard(Collider collider)
        {
            return collider != null && (collider.GetComponentInParent<TriggerSceneTransition>() != null
                || collider.GetComponentInParent<SceneTransition>() != null
                || collider.GetComponentInParent<TriggerTTON>() != null
                || ex.Avoid != 0 && collider.GetComponentInParent<TrapTriggerGeneric>() != null);
        }

        private static bool ExRoute(PartyMemberAI member,Vector3 suggested,bool keys,out Vector3 result,bool controller17=false,Action<Vector3[]> showPath=null)
        {
            result = Vector3.zero;
            Vector3 from = member.transform.position;
            NavMeshAgent agent = ((PC)member.Mob).NavMeshAgent;
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(suggested,out hit,.6f,agent.areaMask) || FogOfWar.Instance == null
                || !FogOfWar.Instance.PointRevealed(hit.position) || !FogOfWar.Instance.PointVisible(hit.position)) return false;
            NavMeshPath path = new NavMeshPath();
            if (!agent.CalculatePath(hit.position,path) || path.status != NavMeshPathStatus.PathComplete) return false;
            Vector3[] corners = path.corners;
            if (corners.Length < 2 || corners.Length > 64) return false;
            float length = 0;
            for (int i=1; i<corners.Length; i++)
            {
                Vector3 delta = corners[i]-corners[i-1];
                length += delta.magnitude;
                if (delta.magnitude <= .001f) continue;
                foreach (RaycastHit surface in Physics.SphereCastAll(corners[i-1]+Vector3.up*.6f,Math.Max(.2f,agent.radius),
                    delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Collide))
                    if (ExHazard(surface.collider) || controller17 && surface.collider!=null &&
                        surface.collider.GetComponentInParent<TrapTriggerGeneric>()!=null) return false;
            }
            if (!ExplorationPolicy.ValidPosition(hit.position.y-from.y,Vector3.Distance(from,hit.position),length,keys)) return false;
            if(showPath!=null)showPath(corners);
            result = hit.position;
            return true;
        }

        private static bool ExOrder(PartyMemberAI[] selected,Vector3 end,bool keys,bool controller17=false)
        {
            if (selected == null || !ExMovementClear(false,controller17)) return false;
            Vector3[] targets = new Vector3[selected.Length];
            Vector3 shift = end - selected[0].transform.position;
            // Translate the selected formation as a unit. Do not force unselected followers.
            for (int i=0; i<selected.Length; i++)
            {
                PartyMemberAI member = selected[i];
                if (!ExRoute(member,member.transform.position+shift,keys,out targets[i],controller17)) return false;
                for (int j=0; j<i; j++)
                    if (Vector3.Distance(targets[i],targets[j]) < ((PC)member.Mob).NavMeshAgent.radius
                        + ((PC)selected[j].Mob).NavMeshAgent.radius) return false;
            }
            if (!ExSameSelection(selected,ExSelection()) || !ExMovementClear(false,controller17)) return false;
            for (int i=0; i<selected.Length; ++i)
                selected[i].IssueMoveCommand(targets[i]);
            if (ex.Follow == 1)
            {
                if (!ExSameSelection(selected,exFollowSelection)) ExReleaseFollow();
                exFollowSelection = selected;
                exFollowTarget = selected[0];
                exFollowUntil = Time.realtimeSinceStartup + 1f;
            }
            return true;
        }

        private static void ExReleaseFollow()
        {
            if (exTracking != null && CameraControl.Instance != null && ReferenceEquals(CameraControl.Instance.ObjectToFollow,exTracking))
                CameraControl.Instance.StopTrackingObject(exTracking);
            exFollowTarget = null;
            exFollowSelection = null;
            exTracking = null;
        }

        private static void ExReleaseWalking()
        {
            ExReleaseFollow();
            exPending = null;
            exHeld = false;
            exWaitRelease = true;
            exNextOrder = 0;
            exTimingPending = false;
        }

        private static bool ExManualCameraInput()
        {
            return Input.GetAxisRaw("Mouse ScrollWheel") != 0 || GameInput.GetControl(MappedControl.PAN_CAMERA)
                || GameInput.GetControl(MappedControl.PAN_CAMERA_LEFT) || GameInput.GetControl(MappedControl.PAN_CAMERA_RIGHT)
                || GameInput.GetControl(MappedControl.PAN_CAMERA_UP) || GameInput.GetControl(MappedControl.PAN_CAMERA_DOWN)
                || GameInput.GetControl(MappedControl.ZOOM_IN) || GameInput.GetControl(MappedControl.ZOOM_OUT);
        }

        private static bool ExFollowingSelection()
        {
            Party party = Party.GetInstance();
            if (party == null || exFollowSelection == null || party.GetSelectedPartyMemberCount() != exFollowSelection.Length) return false;
            foreach (PartyMemberAI ai in exFollowSelection)
                if (ai == null || !ai.Selected || !party.IsInParty(ai) || !party.IsSelected(ai)) return false;
            return true;
        }

        private static bool ExEdgePan(CameraControl control)
        {
            if (!control.PanningAllowed || GameState.Option.CamMode == CameraControl.CameraMode.CENTER_ONLY) return false;
            // Match Torment's mouse edge band in keyboard mode, even with smoothing off.
            Vector3 p = Input.mousePosition;
            return p.x > -30 && p.x < 5 || p.y > -30 && p.y < 5
                || p.x > Screen.width-5 && p.x < Screen.width+30 || p.y > Screen.height-5 && p.y < Screen.height+30;
        }

        private static void ExDriveCamera()
        {
            if (exFollowTarget == null && exTracking == null) return;
            CameraControl control = CameraControl.Instance;
            if (ex.Follow == 0 || control == null || !control.PlayerControlEnabled || exFollowTarget == null
                || !ExFollowingSelection() || ExManualCameraInput() || ExEdgePan(control)
                || control.IsCameraBusy && !ReferenceEquals(exTracking,control.ObjectToFollow))
            {
                ExReleaseFollow();
                return;
            }
            if (!exFollowTarget.IsMoving)
            {
                if (exTracking != null || Time.realtimeSinceStartup >= exFollowUntil) ExReleaseFollow();
                return;
            }
            if (exTracking == null)
                exTracking = control.SmoothFocusOnObject(exFollowTarget.gameObject,CameraCompleteType.MANUAL_REMOVE,
                    CameraInputBlockType.NON_BLOCKING,CameraPriorityType.BASIC,CameraOnInterruptType.DESTROY);
        }

        private static void ExToggleGait()
        {
            if (ex.Gait == 0 || ExConflict(KeyCode.G) || !ExMovementClear(false)) return;
            ex.Gait = ex.Gait == 1 ? 2 : 1;
            exDirection = ex.Gait;
            exToggleTime = Time.realtimeSinceStartup;
            exTimingPending = true;
        }

        private static void ExWalkTick()
        {
            if (ex.MapClick == 1 && ExChord() && Input.GetMouseButtonDown(1) && !ExConflict(KeyCode.Mouse1) && ExMovementClear(true))
            {
                MapWindow map = Windows.GetWindow<MapWindow>();
                Vector3 destination;
                PartyMemberAI[] original = ExSelection();
                if (original != null && ExLocalPoint(map,out destination))
                {
                    exPending = new ExIntent {selection=original,destination=destination,expires=Time.realtimeSinceStartup+1.5f};
                    map.Close();
                }
                else exRejectedMoves++;
                return;
            }
            if (!ExMovementClear(false))
            {
                if (exPending != null && Time.realtimeSinceStartup < exPending.expires && !exOpen && exFocused
                    && !CombatInProgress() && ExClear() && Windows.IsWindowActiveInHierarchy(typeof(MapWindow))) return;
                ExReleaseWalking();
                return;
            }
            if (ExWatchTraps()) { ExReleaseWalking(); return; }
            if (exTimingPending && Time.realtimeSinceStartup-exToggleTime > 2f) exTimingPending = false;
            if (exPending != null)
            {
                ExIntent intent = exPending;
                exPending = null;
                if (!(Time.realtimeSinceStartup <= intent.expires && ExSameSelection(intent.selection,ExSelection())
                    && ExOrder(intent.selection,intent.destination,false))) exRejectedMoves++;
                return;
            }
            if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
            {
                ExReleaseWalking();
                return;
            }
            ExDriveCamera();
            if (!ExChord()) { exWaitRelease = false; exHeld = false; return; }
            if (exWaitRelease) return;
            if (exMarker.HasValue && Input.GetKeyDown(KeyCode.M) && !ExConflict(KeyCode.M))
            {
                if (!ExOrder(ExSelection(),exMarker.Value,false)) exRejectedMoves++;
                return;
            }
            if (ex.Gait != 0 && Input.GetKeyDown(KeyCode.G)) ExToggleGait();
            if (ex.Keys == 0 || Camera.main == null) return;
            KeyCode[] layout = exLayouts[ex.Keys-1];
            float x = (Input.GetKey(layout[3]) ? 1 : 0) - (Input.GetKey(layout[2]) ? 1 : 0);
            float z = (Input.GetKey(layout[0]) ? 1 : 0) - (Input.GetKey(layout[1]) ? 1 : 0);
            if (x == 0 && z == 0) { exHeld = false; return; }
            if (exHeld && Time.realtimeSinceStartup < exNextOrder) return;
            exHeld = true;
            exNextOrder = Time.realtimeSinceStartup+.15f;
            if (!ExKeyboardAllowed(ex.Keys) || ExManualCameraInput()) return;
            Transform cam = Camera.main.transform;
            Vector3 right = cam.right, up = cam.up;
            right.y = up.y = 0;
            Vector3 heading = (x*right.normalized+z*up.normalized).normalized;
            PartyMemberAI[] selected = ExSelection();
            if (selected == null || heading.sqrMagnitude < .8f
                || !ExOrder(selected,selected[0].transform.position+heading*1.25f,true)) exRejectedMoves++;
        }

        private void CameraSmoothing17()
        {
            ExSetting("Pan",delegate {return ex.Pan;},delegate(int n){ex.Pan=n; exPanTail=Vector3.zero;},0,150,40,"ms","pan",ExPanHook);
            ExSetting("Zoom",delegate {return ex.Zoom;},delegate(int n){ex.Zoom=n; exZoomTail=0;},0,150,40,"ms","zoom",ExZoomHook);
        }

        private void ExMovementMenu()
        {
            ExSetting("Keys",delegate {return ex.Keys;},delegate(int n){ex.Keys=n;},0,2,1,T("exLayout"),"keys",null);
            if (!ExKeyboardAllowed(ex.Keys)) See(T("exKeys"),T("exConflict"));
            if (ExMapSupported())
                ExToggle("Map",delegate {return ex.MapClick;},delegate(int n){ex.MapClick=n;},null,"map");
            ExToggle("Follow",delegate {return ex.Follow;},delegate(int n){ex.Follow=n;},null,"follow");
            ExSetting("Gait",delegate {return ex.Gait;},delegate(int n){ex.Gait=n;},0,2,1,T("exGaitModes"),null,ExSpeedHook);
            ExPercent("Walk",delegate {return ex.Walk;},delegate(int n){ex.Walk=n;},50,175,ExSpeedHook);
            ExPercent("Run",delegate {return ex.Run;},delegate(int n){ex.Run=n;},50,175,ExSpeedHook);
            ExPercent("Hidden",delegate {return ex.Hidden;},delegate(int n){ex.Hidden=n;},50,175,ExSpeedHook);
            CameraSmoothing17();
            See(T("exSample"),T("exWalk")+" "+exWalkSamples.Summary()+" · "+T("exRun")+" "+exRunSamples.Summary()
                +" · "+T("exFrame")+" "+exFrameSamples.Summary());
            See(T("exGeometry"),T("exRoute"));
        }
    }
}
