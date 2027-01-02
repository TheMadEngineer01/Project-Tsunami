// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2027 The Mad Engineer
using System;
using System.Reflection;
using HarmonyLib;
using InfinityToolkit;
using inXile.UI;
using inXile.UI.TTON;
using inXile.UI.ObjectWheel;
using OEIFormats.FlowCharts;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace InfinityToolkit
{
    public static partial class Hub
    {
        internal static bool CastoffCapture { get { return automatic || remember; } }
        internal static void CastoffRead(string id,string name,string text)
        {
            Say(new Entry { Id=id,Name=name,Text=text });
        }
        internal static bool CastoffAdding { get { return (Visible || FeatureActive) && optedIn && addEnabled && addBusy && page=="Digital Rewards"; } }
        internal static void ForgetCastoffLines()
        {
            lines.Clear();repeat17=null;confirmHistory=false;historyNotice="";snapshot17=null;
            route17=null;fromCatalog17=false;
            Interrupt();
        }
    }
}

namespace ProjectTsunami.Runtime
{
    // Keep the native token while shared page controls have the keyboard and pad.
    internal sealed partial class UnifiedPanel
    {
        internal static bool ToolkitMenu()
        {
            if (!UIManager.CreatedInstance || GameState.IsLoading || GameState.ApplicationQuitting) return false;
            var menu=UIManager.Instance.GetTopWindow();
            return (menu is MainMenuWindow || menu is PauseWindow) && menu.isActiveAndEnabled;
        }
        private bool BlockedByGame()
        {
            if (!NativeToolkit.HasGameFocus() || NativeTyping() || GameState.ApplicationQuitting ||
                GameState.IsLoading || !CanOpen(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name)) return true;
            if (Input.GetKeyDown(KeyCode.F7) && (NativeBinding(KeyCode.F7,1) ||
                (managerHost && ManagerBinding(KeyCode.F7,1)))) return true;
            return !ToolkitMenu() && (Cutscene.CutsceneActive || Conditionals.IsInConversation() ||
                inXile.UI.TTON.Windows.IsAnyWindowOpen());
        }
        internal void HoldForHub()
        {
            if (visible) Close();
            TickDesks();
            MaintainNativeNavigation();
            if (!GameState.IsLoading) MaintainInputToken(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            else ReleaseInput();
        }
        internal void TickFeature()
        {
            string scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (!visible || scene!=lastScene || GameState.ApplicationQuitting || GameState.IsLoading ||
                InXile.SaveLoad.SaveLoadExecutor.IsLoadingData() ||
                (!CanOpen(scene) && !(Hub.CastoffAdding && InXile.SaveLoad.SaveLoadExecutor.IsSaving())))
            {
                Close();
                CancelPendingAddition();
                return;
            }
            TickDesks();
            MaintainNativeNavigation();
            MaintainInputToken(scene);
            TickAdditions();
            if (layoutDirty && DateTime.UtcNow>=nextLayoutSave) SaveLayout();
        }
        internal void LeaveHub()
        {
            ReleaseInput();
            ReleaseNativeNavigation();
        }
    }

    internal static class CastoffBridge
    {
        private static bool holding, failed;
        private static Player lastPlayer;
        private static bool manualReply;
        private static Guid playerSession17;
        private static string scene17=null;
        private static bool combat17, padRead17;
        private static readonly CastSamples17 sample17=new CastSamples17();
        private static GameObject lastFocus;
        private static Harmony owner;
        private const BindingFlags Instance = BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
        private static readonly FieldInfo Current = typeof(ConversationNodePrinter).GetField("currentNode",Instance);
        private static readonly FieldInfo Wheel = typeof(ConversationNodePrinter).GetField("mainText",Instance);
        private static readonly FieldInfo Previous = typeof(ConversationNodePrinter).GetField("_previousNode",Instance);
        private static readonly FieldInfo Responses = typeof(ConversationNodePrinter).GetField("responseLinks",Instance);
        private static readonly FieldInfo Printer = typeof(ConversationWindow).GetField("_nodePrinter",Instance);
        private static readonly FieldInfo Partial = typeof(ConversationWindow).GetField("_partialScrollMode",Instance);
        private static readonly FieldInfo Moving = typeof(ConversationWindow).GetField("_transitioningNode",Instance);
        private static ConversationNodePrinter pending;
        private static FlowChartPlayer source;
        private static int lookup, node, waiting;
        private static bool sent;
        private static readonly Vector3[] corners = new Vector3[4];

        internal static void Begin(IRuntimeHost host, UnifiedPanel panel)
        {
            holding=false;
            CastoffAwards.Bind();
            Hub.GameFocused=NativeToolkit.HasGameFocus;
            Hub.GameOptions=Hub.CrisisOptions;
            panel.BindMenus();
            Hub.InspectReward = panel.InspectReward;
            Hub.RewardAction = panel.QueueReward;
            Hub.CheckAddition = panel.CheckAddition;
            Hub.AddRewards = panel.AddRewards;
            Hub.UndoLabel = panel.UndoLabel;
            Hub.UndoAddition = panel.UndoAddition;
            Hub.RestoreLabel = panel.RestoreLabel;
            Hub.RestoreAddition = panel.RestoreAddition;
            try
            {
                var method = typeof(ConversationNodePrinter).GetMethod("AddDialogueText",Instance,null,Type.EmptyTypes,null);
                if (Current == null || Wheel == null || Previous == null || Responses == null ||
                    Printer == null || Partial == null || Moving == null ||
                    method == null || method.ReturnType != typeof(void)) throw new MissingMemberException();
                owner = new Harmony("org.jecs.projecttsunami.infinity.visible");
                RuntimePatches.Add(owner,method,new HarmonyMethod(typeof(CastoffBridge),"BeforeText"),
                    new HarmonyMethod(typeof(CastoffBridge),"AfterText"));
            }
            catch (Exception) { Fault(host); }
        }

        private static void BeforeText(ConversationNodePrinter __instance, out int __state)
        {
            __state = Int32.MinValue;
            try { if (!failed && Hub.CastoffCapture && __instance != null) __state = (int)Previous.GetValue(__instance); }
            catch (Exception) { failed = true; }
        }

        private static void AfterText(ConversationNodePrinter __instance, int __state)
        {
            try
            {
                if (failed || !Hub.CastoffCapture || __state == Int32.MinValue ||
                    __instance == null || (int)Previous.GetValue(__instance) == __state) return;
                var win = ConversationWindow.CurrentWindow;
                if (win == null || !ReferenceEquals(Printer.GetValue(win),__instance)) return;
                FlowChartNode current = Current.GetValue(__instance) as FlowChartNode;
                if (current == null || win.CurrentFlowChartPlayer == null) return;
                if (pending != null) Reset();
                pending = __instance;
                source = win.CurrentFlowChartPlayer;
                node = current.NodeID;
                lookup = (int)Previous.GetValue(pending);
                sample17.Reset();waiting = 0;
                sent = false;
            }
            catch (Exception) { failed = true; }
        }

        private static void Reset()
        {
            bool previous = pending != null || manualReply;
            sample17.Reset();pending = null; source = null; sent = manualReply = false;
            if (previous) Hub.Interrupt();
        }

        private static void Fault(IRuntimeHost host)
        {
            failed = true;
            try { Reset(); } catch (Exception) { }
            try { if (owner != null) RuntimePatches.Remove(owner); owner = null; } catch (Exception) { }
            host.Log("Wellspring","Warning","Infinity conversation narration unavailable. Native dialogue unchanged.");
        }

        private static string OnScreen(StringWheel wheel, int key)
        {
            int index = wheel.GetIndex(key);
            if (index < 0 || index >= wheel.EntryCount) return null;
            var item = wheel.GetItem(index);
            if (item == null || item.Alpha <= 0 || item.CurrentPanel == null || item.CurrentPanel.Item != item ||
                item.CurrentPanel.Rect == null || !item.CurrentPanel.Rect.gameObject.activeInHierarchy ||
                item.CurrentPanel.Group != null && item.CurrentPanel.Group.alpha <= 0f) return null;
            var viewport = wheel.transform as RectTransform;
            if (viewport == null) return null;
            item.CurrentPanel.Rect.GetWorldCorners(corners);
            var bounds = viewport.rect;
            if (bounds.width <= 0 || bounds.height <= 0) return null;
            for (int i=0;i<4;i++)
            {
                var p = viewport.InverseTransformPoint(corners[i]);
                if (p.y < bounds.yMin-1 || p.y > bounds.yMax+1) return null;
            }
            return CastoffText.Plain(item.BaseContent);
        }

        private static bool ReadKey(KeyCode key)
        {
            if(padRead17 && key==(Conditionals.IsInConversation()?KeyCode.R:KeyCode.L))return true;
            return Input.GetKeyDown(key) && !Input.GetKey(KeyCode.LeftAlt) && !Input.GetKey(KeyCode.RightAlt)
                && !Input.GetKey(KeyCode.LeftWindows) && !Input.GetKey(KeyCode.RightWindows)
                && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
                && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        }

        private static void SpeakVisible()
        {
            ConversationWindow win = ConversationWindow.CurrentWindow;
            if (win == null || !win.isActiveAndEnabled || !win.Active || !win.IsTopMenu() || GameState.IsLoading)
            { if (pending != null || manualReply) Reset(); return; }
            bool replies = ReadKey(KeyCode.R) && !Hub.Visible && !Hub.FeatureActive;
            if (pending != null && (source != win.CurrentFlowChartPlayer || source.CurrentNodeID != node ||
                !ReferenceEquals(Printer.GetValue(win),pending))) Reset();
            if (!replies && (pending == null || sent)) return;
            if ((bool)Partial.GetValue(win) || (bool)Moving.GetValue(win)){sample17.Reset();return;}
            var p = Printer.GetValue(win) as ConversationNodePrinter;
            if (p == null) return;
            var wheel = Wheel.GetValue(p) as StringWheel;
            if (wheel == null || !wheel.isActiveAndEnabled || wheel.IsAnimating || wheel.IsScrolling || wheel.EntryCount>256){sample17.Reset();return;}
            if (replies)
            {
                var links = Responses.GetValue(p) as System.Collections.Generic.List<int>;
                if (links == null || links.Count > 64) return;
                var list = new System.Text.StringBuilder();
                int position=0;
                foreach (int key in links)
                {
                    position++;string text = OnScreen(wheel,key);
                    if (!String.IsNullOrEmpty(text) && list.Length + text.Length < 4096) list.Append(position).Append(" of ").Append(links.Count).Append(". ").Append(text).Append(" ");
                }
                if (list.Length > 0)
                {
                    manualReply = true;
                    Hub.CastoffRead("tsu.replies","Replies",list.ToString());
                }
                return;
            }
            if (waiting++ < 1 || (int)Previous.GetValue(p) != lookup || !win.AbleToContinue && !p.HasResponses) return;
            FlowChartNode current = Current.GetValue(p) as FlowChartNode;
            if (current == null || current.NodeID != node || source.CurrentFlowChart == null) return;
            string line = OnScreen(wheel,lookup);
            if (!sample17.Ready(line)){ Hub.SpeechState17="Skipped incomplete or moving text. Waiting for two matching views.";return;}
            string speaker = CastoffText.Speaker(ref line);
            Guid speakerId = current.GetSpeakerGuid();
            string id = speakerId == Guid.Empty ? (speaker.Length == 0 ? "tsu.narrator" : "tsu.unknown") : "tsu."+speakerId.ToString("N");
            string keyName = CastoffText.VoiceKey(source.CurrentFlowChart.Filename,node);
            // Suppress both native voice variants conservatively. Never call
            // Conversation.PostVOEvent, which would replay native audio.
            bool voiced = keyName==null || WwiseUtility.IsValidEvent(keyName) || WwiseUtility.IsValidEvent(keyName+"a");
            Hub.SpeechState17=voiced?"Native voice or uncertain voice key. Speech skipped.":"Stable text reported";
            sent = true;
            Hub.Line(id,speaker,line,voiced);
        }

        private static void FocusedLabel()
        {
            if (!ReferenceEquals(lastFocus,null) && (lastFocus==null || !lastFocus.activeInHierarchy ||
                EventSystem.current==null || lastFocus!=EventSystem.current.currentSelectedGameObject))
            {
                lastFocus = null;
                Hub.Interrupt();
            }
            if (!ReadKey(KeyCode.L) || EventSystem.current==null || Hub.Visible || Hub.FeatureActive || GameState.IsLoading) return;
            var selected = EventSystem.current.currentSelectedGameObject;
            if (selected == null || !selected.activeInHierarchy || selected.GetComponentInParent<InputField>() != null ||
                selected.GetComponentInChildren<InputField>() != null) return;
            var panel = selected.GetComponentInParent<Window>();
            if (panel == null || !panel.IsTopMenu()) return;
            var labels = selected.GetComponentsInChildren<Text>();
            if (labels.Length > 12) return;
            var result = new System.Text.StringBuilder();
            foreach (var label in labels)
            {
                if (label==null || !label.isActiveAndEnabled || label.canvasRenderer.cull || label.color.a <= 0 ||
                    label.canvas==null || !label.canvas.isActiveAndEnabled) continue;
                string text = CastoffText.Plain(label.text);
                if (text.Length > 0 && result.Length+text.Length <= 1024) result.Append(text).Append(' ');
            }
            if (result.Length>0)
            {
                lastFocus = selected;
                Hub.CastoffRead("tsu.focus","",result.ToString());
            }
        }

        internal static bool Tick(UnifiedPanel panel, IRuntimeHost host)
        {
            EnemyTurns.Tick(panel.IsVisible || Hub.Visible || holding);
            if (failed && owner != null) Fault(host);
            if(failed)Hub.SpeechState17="Conversation reader unavailable";
            if (!failed)
            {
                try
                {
                    Player current = GameState.IsLoading || InXile.SaveLoad.SaveLoadExecutor.IsLoadingData()
                        ? null : GameState.s_playerCharacter;
                    string nowScene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                    bool fight=current!=null && NativeToolkit.Combat17();
                    if(scene17!=nowScene || combat17!=fight)
                    {
                        scene17=nowScene;combat17=fight;Reset();Hub.Interrupt();lastFocus=null;
                    }
                    padRead17=false;
                    if (!ReferenceEquals(lastPlayer,current) || (current!=null && playerSession17!=current.SessionID))
                    {
                        lastPlayer = current;playerSession17=current==null?Guid.Empty:current.SessionID;
                        lastFocus = null;
                        Reset();
                        Hub.ForgetCastoffLines();
                    }
                    if (UIManager.CreatedInstance)
                    {
                        if(!panel.IsVisible && !Hub.Visible && !Hub.FeatureActive && NativeToolkit.HasGameFocus() && !GameState.IsLoading)
                        {
                            bool l=Input.GetKeyDown(KeyCode.JoystickButton8),r=Input.GetKeyDown(KeyCode.JoystickButton9);
                            if((l || r) && Input.GetKey(KeyCode.JoystickButton8) && Input.GetKey(KeyCode.JoystickButton9))
                            {Hub.Interrupt();sent=true;return false;}
                            if(r || ReadKey(KeyCode.P))Hub.Repeat17();
                            padRead17=l;
                        }
                        if (lastFocus!=null || ReadKey(KeyCode.L)) FocusedLabel();
                        if (Hub.CastoffCapture || manualReply || ReadKey(KeyCode.R)) SpeakVisible();
                        else if (pending!=null) Reset();
                    }
                    else if (pending != null || manualReply) Reset();
                }
                catch (Exception) { Fault(host); }
            }
            else if (pending != null || manualReply) Reset();
            if (Hub.Visible)
            {
                holding = true;
                panel.HoldForHub();
                panel.TickAdditions();
                return true;
            }
            if (Hub.FeatureActive)
            {
                panel.TickFeature();
                return true;
            }
            panel.CancelPendingAddition();
            if (holding || panel.RewardPending)
            {
                holding = false;
                CastoffAwards.Clear();
                // An IMGUI handoff may already have reopened the original desk.
                // Let its own Tick maintain the input token and navigation.
                if (!panel.RewardPending && panel.IsVisible) return false;
                if (!panel.OpenReward() && !panel.IsVisible) panel.LeaveHub();
                return true;
            }
            return false;
        }

        internal static void End()
        {
            EnemyTurns.End();
            UnifiedPanel.StopAdditions();
            try { if (owner != null) RuntimePatches.Remove(owner); } catch (Exception) { }
            owner = null;
            pending = null;
            source = null;
            lastPlayer = null;
            lastFocus = null;
            CastoffAwards.Clear();
            Hub.ForgetCastoffLines();Hub.Stop();
        }
    }
}
