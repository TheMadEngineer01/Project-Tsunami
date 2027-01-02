// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using InXile.Input;
using InfinityToolkit;
using InXile;
using Game.Character;
using inXile.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace ProjectTsunami.Runtime
{
    internal sealed class RuntimeLog : IRuntimeHost
    {
        private readonly IRuntimeHost underlying;
        private readonly List<string[]> events = new List<string[]>();
        internal RuntimeLog(IRuntimeHost underlying) { this.underlying = underlying; }
        public string LoaderName { get { return underlying.LoaderName; } }
        public string ConfigurationDirectory { get { return underlying.ConfigurationDirectory; } }
        internal string[][] Snapshot() { lock (events) return events.ToArray(); }
        internal void Clear() { lock (events) events.Clear(); }
        public void Log(string module, string level, string message)
        {
            lock (events)
            {
                if (events.Count == 48) events.RemoveAt(0);
                string detail = message ?? string.Empty;
                int end = detail.IndexOfAny(new[] { '\r', '\n' });
                if (end >= 0) detail = detail.Substring(0, end);
                if (detail.Length > 320) detail = detail.Substring(0, 320);
                events.Add(new[] { level == "Error" ? "error" : level == "Warning" ? "warning" : "info", detail });
            }
            underlying.Log(module, level, message);
        }
    }

    internal sealed partial class UnifiedPanel
    {
        private const float MinimumOpacity = 0.35f;
        private const int NativeDpadSlots = 5;
        private static readonly string[] Tabs = { "overview", "settings", "party", "convergence", "echoes", "diagnostics", "toolkit", "profiles" };
        private readonly UnifiedPreferences preferences;
        private readonly LanguageCatalog language;
        private readonly RuntimeLog log;
        private readonly List<PanelSetting> options = new List<PanelSetting>();
        private readonly Dictionary<string, string> pending = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly List<Action> actions = new List<Action>();
        private readonly List<Rect> actionOffsets = new List<Rect>();
        private readonly GUI.WindowFunction draw;
        private Rect frame = new Rect(44, 66, 610, 505);
        private Vector2 scroll;
        private int tab, selected = -1, drawActionIndex;
        private bool visible, useCursor, localeFaulted, preferenceFaulted, layoutDirty;
        private bool padOpenHeld;
        private bool withinScroll;
        private int padSlot;
        private int framesDrawn;
        private string notice;
        private string languageChoice;
        private string lastScene;
        private float zoom;
        private float opacity;
        private DateTime nextLocaleRead;
        private DateTime nextLayoutSave;
        private InputBlocker inputOwner;
        private InputPipeToken block;
        private EventSystem navigationOwner;
        private bool previousNavigationEvents;
        private int closedFrame = -1;
        private GUISkin skin;
        private Font font;
        private GUIStyle wrap;

        internal UnifiedPanel(UnifiedPreferences preferences, RuntimeLog log, RuntimeModule[] modules, string preferenceError)
        {
            this.preferences = preferences;
            this.log = log;
            string resourceRoot = Path.Combine(Path.GetDirectoryName(typeof(TsunamiRuntime).Assembly.Location), "Localization");
            language = new LanguageCatalog(resourceRoot, delegate(string level, string message) { log.Log("Wellspring", level, message); });
            languageChoice = language.NormalizePreference(preferences.Read("ui.language", LanguageCatalog.Auto));
            zoom = ReadFloat("ui.scale", 1, 0.8f, 1.3f);
            opacity = ReadFloat("ui.opacity", 1, MinimumOpacity, 1);
            frame.x = ReadFloat("ui.x", 44, 0, 10000);
            frame.y = ReadFloat("ui.y", 66, 0, 10000);
            foreach (RuntimeModule module in modules) options.AddRange(module.PanelSettings);
            preferenceFaulted = preferenceError != null;
            draw = DrawWindow;
            InitializeExtensions();
            if(preferences.Read("ui.x","").Length==0 && preferences.Read("ui.y","").Length==0){
                frame.x=Mathf.Max(5,(Screen.width-frame.width)/2);
                frame.y=Mathf.Max(5,(Screen.height-frame.height)/2);
            }
        }

        internal void Tick()
        {
            TickDesks();
            if(visible && tab==6 && section==6 && native.InvalidTurn17(target)) {
                Query(); message="Turn or ability changed. Review cancelled.";
            }
            if (visible && (GameState.IsLoading || InXile.SaveLoad.SaveLoadExecutor.IsSaving() || InXile.SaveLoad.SaveLoadExecutor.IsLoadingData())) Close();
            if (!visible && closedFrame != Time.frameCount) ReleaseNativeNavigation();
            string scene = SceneManager.GetActiveScene().name;
            // Native controls can arrive after panel startup. Refresh optional
            // manager settings only at a scene boundary or relevant keypress.
            bool menuKey=hot[0]!=KeyCode.None && Input.GetKeyDown(hot[0]);
            if(lastScene!=scene || checkedControls!=GameState.Controls || menuKey || (listening>=0 && Input.anyKeyDown))
            {
                if(managerHost)RefreshManagerKey();
                checkedControls=GameState.Controls;
                EnsureMenuBinding();
            }
            if (lastScene != scene)
            {
                if (visible) Close();
                if (scene == "TormentMenu") AwardScaling.Scale = 100;
                lastScene = scene;
            }
            TTONInputModule nativeInput = UIManager.StandaloneInput;
            int slot = nativeInput == null ? 0 : SelectedJoystick(nativeInput.verticalAxis);
            KeyCode previousTab = ControlMapping.ConvertKeyCodeJoystickIndex(KeyCode.Joystick1Button4, slot);
            KeyCode nextTab = ControlMapping.ConvertKeyCodeJoystickIndex(KeyCode.Joystick1Button5, slot);
            bool padChord = slot != 0 && Input.GetKey(previousTab) && Input.GetKey(nextTab);
            bool padOpen = padChord && !padOpenHeld;
            if (slot != padSlot)
            {
                padSlot = slot;
                heldDirection = -1;
            }
            padOpenHeld = padChord;
            bool capturing=!window17 && Capture17(slot);
            if (!window17 && !capturing && (padOpen || ShortcutPressed()))
            {
                if (visible) Close();
                else Open();
            }
            if (visible)
            {
                MaintainNativeNavigation();
                bool confirm = false, cancel = false;
                if (slot != 0)
                {
                    bool playStation = nativeInput.submitButton != null
                        && nativeInput.submitButton.EndsWith(" PS4 Controller", StringComparison.Ordinal);
                    confirm = Input.GetKeyDown(ControllerButton(slot, playStation, false))
                        || Input.GetButtonDown(nativeInput.submitButton);
                    cancel = Input.GetKeyDown(ControllerButton(slot, playStation, true))
                        || Input.GetButtonDown(nativeInput.cancelButton);
                }
                if (CanOpen(scene) && !capturing && !Hub.FeatureActive && listening<0)
                {
                    if ((window17 || !textFocused) && (Input.GetKeyDown(KeyCode.JoystickButton8) ||
                       (Input.GetKey(KeyCode.LeftControl) && Input.GetKeyDown(KeyCode.W))))
                    {Window17();return;}
                    if(window17)
                    {
                        MaintainInputToken(scene);
                        WindowInput17(slot==0 || slot>NativeDpadSlots || string.IsNullOrEmpty(nativeInput.secondaryVerticalAxis)?
                            0:Input.GetAxisRaw(nativeInput.secondaryVerticalAxis),confirm,cancel);
                        return;
                    }
                    if (tab!=9 && !Editing && !textFocused && (cancel || Input.GetKeyDown(KeyCode.Escape)) && GoBack17())return;
                }
                if (!CanOpen(scene) || (!capturing && Input.GetKeyDown(KeyCode.Escape)))
                {
                    Close();
                    return;
                }
                MaintainInputToken(scene);
                if (!capturing && !padChord && !textFocused && listening < 0) Navigate(slot == 0 ? null : nativeInput, previousTab, nextTab, confirm, cancel);
                else heldDirection=-1;
                RefreshGameLocale();
            }
            if (layoutDirty && DateTime.UtcNow >= nextLayoutSave) SaveLayout();
        }

        private static bool CanOpen(string scene)
        {
            return scene == "TormentMenu" || GameState.s_playerCharacter != null && !GameState.IsLoading
                && !InXile.SaveLoad.SaveLoadExecutor.IsSaving() && !InXile.SaveLoad.SaveLoadExecutor.IsLoadingData();
        }

        private void RefreshGameLocale()
        {
            if (DateTime.UtcNow < nextLocaleRead) return;
            nextLocaleRead = DateTime.UtcNow.AddMilliseconds(600);
            string locale = languageChoice;
            if (locale == LanguageCatalog.Auto)
            {
                locale = "en";
                if (!localeFaulted)
                {
                    try { locale = LanguageCatalog.GameLocale(StringTableManager.CurrentLanguage == null ? null : StringTableManager.CurrentLanguage.Name); }
                    catch (Exception failure)
                    {
                        localeFaulted = true;
                        log.Log("Wellspring", "Warning", "TSUNAMI_LANGUAGE_DETECTION_FAILED " + failure.Message);
                    }
                }
            }
            string priorLocale=language.Locale;
            language.Select(language.FindLocale(locale) ?? "en");
            if(priorLocale!=language.Locale) ClearDirectory();
        }

        private void MaintainInputToken(string scene)
        {
            InputBlocker current = scene == "TormentMenu" ? null : InputBlocker.Instance;
            if (current == inputOwner) return;
            ReleaseInput();
            if (current != null)
            {
                inputOwner = current;
                block = current.GetBlockingToken("Project Tsunami interface");
            }
        }

        private void ReleaseInput()
        {
            if (inputOwner != null && block != null) inputOwner.ReleaseToken(block);
            inputOwner = null;
            block = null;
        }

        private void MaintainNativeNavigation()
        {
            EventSystem current = EventSystem.current;
            if (current == navigationOwner) return;
            ReleaseNativeNavigation();
            if (current == null) return;
            navigationOwner = current;
            previousNavigationEvents = current.sendNavigationEvents;
            current.sendNavigationEvents = false;
        }

        private void ReleaseNativeNavigation()
        {
            if (navigationOwner != null) navigationOwner.sendNavigationEvents = previousNavigationEvents;
            navigationOwner = null;
        }

        // TTONInputModule exposes the selected device through its native vertical binding.
        private static int SelectedJoystick(string axis)
        {
            if (axis == null || axis.Length != "Joystick 1 Vertical".Length
                || !axis.StartsWith("Joystick ", StringComparison.Ordinal)
                || !axis.EndsWith(" Vertical", StringComparison.Ordinal))
                return 0;
            int slot = axis["Joystick ".Length] - '0';
            return slot >= 1 && slot <= 8 ? slot : 0;
        }

        private static KeyCode ControllerButton(int slot, bool playStation, bool cancel)
        {
            int button = (playStation ? 1 : 0) + (cancel ? 1 : 0);
            return ControlMapping.ConvertKeyCodeJoystickIndex(KeyCode.Joystick1Button0 + button, slot);
        }

        private void Navigate(TTONInputModule controller, KeyCode previousTab, KeyCode nextTab, bool confirm, bool cancel)
        {
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                int direction = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? -1 : 1;
                CycleDesk(direction);
                return;
            }
            bool useDpad = controller != null && padSlot <= NativeDpadSlots;
            float dpadX = useDpad && !string.IsNullOrEmpty(controller.secondaryHorizontalAxis)
                ? Input.GetAxisRaw(controller.secondaryHorizontalAxis) : 0;
            float dpadY = useDpad && !string.IsNullOrEmpty(controller.secondaryVerticalAxis)
                ? Input.GetAxisRaw(controller.secondaryVerticalAxis) : 0;
            float stickY = controller == null ? 0 : Input.GetAxis(controller.verticalAxis);
            int tabStep = 0;
            if (controller != null)
            {
                if (Input.GetKeyDown(previousTab)) tabStep = -1;
                else if (Input.GetKeyDown(nextTab)) tabStep = 1;
            }
            ApplyNavigationInput(stickY,dpadX,dpadY,tabStep,confirm,cancel);
        }

        private void NavigateActions(bool up, bool down, bool confirm)
        {
            if (actions.Count == 0) return;
            if (confirm)
            {
                if (selected < 0 || selected >= actions.Count) { selected = 0; useCursor = true; FollowSelection(); return; }
                useCursor = true;
                FollowSelection();
                actions[selected]();
            }
            else if (down)
            {
                selected = Math.Min(selected + 1, actions.Count - 1);
                useCursor = true;
                FollowSelection();
            }
            else if (up)
            {
                selected = Math.Max(0, selected - 1);
                useCursor = true;
                FollowSelection();
            }
        }

        internal void Draw()
        {
            if (!visible) return;
            if (mini17){if(GUI.Button(new Rect(12,12,208,42),"Restore Toolkit · L3")) Window17();return;}
            if (skin == null) CreateSkin();
            GUISkin priorSkin = GUI.skin;
            Matrix4x4 priorMatrix = GUI.matrix;
            Color priorColor = GUI.color;
            try
            {
                GUI.skin = skin;
                GUI.color = new Color(priorColor.r, priorColor.g, priorColor.b, priorColor.a * opacity);
                float fit = Mathf.Min(1, Mathf.Min(Screen.width / (frame.width+16), Screen.height / (frame.height+16)));
                float scale = Mathf.Max(0.1f, Mathf.Min(fit * zoom, Mathf.Min(Screen.width / (frame.width+6), Screen.height / (frame.height+6))));
                ApplyType();
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
                frame.x = Mathf.Clamp(frame.x, 0, Mathf.Max(0, Screen.width / scale - frame.width));
                frame.y = Mathf.Clamp(frame.y, 0, Mathf.Max(0, Screen.height / scale - frame.height));
                Rect returned = GUI.Window(7396021, frame, draw, "", GUIStyle.none);
                if (Event.current.type == EventType.Repaint) framesDrawn++;
                if (Mathf.Abs(returned.x - frame.x) > 0.1f || Mathf.Abs(returned.y - frame.y) > 0.1f)
                {
                    layoutDirty = true;
                    nextLayoutSave = DateTime.UtcNow.AddMilliseconds(600);
                }
                if (resizeWidth > 0)
                {
                    returned.width = resizeWidth;
                    returned.height = resizeHeight;
                    resizeWidth = 0;
                }
                frame = returned;
            }
            finally
            {
                GUI.skin = priorSkin;
                GUI.matrix = priorMatrix;
                GUI.color = priorColor;
            }
        }

        private void CreateSkin()
        {
            skin = UnityEngine.Object.Instantiate(GUI.skin) as GUISkin;
            if (skin == null) skin = ScriptableObject.CreateInstance<GUISkin>();
            try
            {
                font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial" }, 14);
                if (font != null) skin.font = font;
            }
            catch (Exception failure) { log.Log("Wellspring", "Warning", "TSUNAMI_PANEL_FONT_FALLBACK " + failure.Message); }
            skin.button.wordWrap = true;
            skin.button.richText = false;
            skin.button.fixedHeight = 0;
            skin.label.richText = false;
            skin.textField.richText = false;
            wrap = new GUIStyle(skin.label);
            wrap.wordWrap = true;
            wrap.richText = false;
            InitializeTheme();
        }

        private string Text(string key) { return language.Text(key); }

        private void DrawWindow(int id)
        {
            drawActionIndex = 0;
            if (Event.current.type == EventType.Repaint) { actions.Clear(); actionOffsets.Clear(); }
            bool oldEnabled=GUI.enabled;
            try{ GUI.enabled=oldEnabled && !window17 && (!Editing || Hub.FeatureActive); DrawShell(); }
            finally{GUI.enabled=oldEnabled;}
            if (DrawEmbeddedBody()) return;
            GUILayout.BeginArea(new Rect(Rail+18,Top+8,ContentWidth,frame.height-Top-16));
            GUILayout.Label(window17?Text("desk.window"):CurrentTitle(),heading);
            GUILayout.Space(11);
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
            withinScroll = true;
            if(window17)WindowControls17();else switch (tab)
            {
                case 0: DrawOverview(); break;
                case 1: DrawPreferences(); break;
                case 2: DrawModule("org.jecs.tidesmod.expandedparty"); break;
                case 3: PairPage17(); break;
                case 4: EchoPage17(); break;
                case 6: DrawToolkit(); break;
                case 8: DrawBindings(); break;
                case 9: DrawDirectory(); break;
                case 7: DrawProfiles(); break;
                default: DrawDiagnostics(); break;
            }
            if(!window17 && Hub.fromCatalog17 && !Editing)Button("Back to Infinity Catalog",Hub.ResumeCatalog17);
            if(!window17 && back17>=0 && tab!=9 && !Editing)Button("Back to Search all",delegate{GoBack17();});
            if(status17.Length>0)GUILayout.Label(status17,wrap);
            withinScroll = false;
            GUILayout.EndScrollView();
            if (Event.current.type==EventType.Repaint) bodyHeight=GUILayoutUtility.GetLastRect().height;
            if (tab==6 && GameState.s_playerCharacter!=null && !Conditionals.IsInConversation())
            {
                string loot=native.InventoryNotice();
                if(!string.IsNullOrEmpty(loot)) GUILayout.Label(loot,wrap);
            }
            if (language.UsesFallback) GUILayout.Label(Text("panel.locale-fallback"), wrap);
            if (notice != null) GUILayout.Label(Text(notice), wrap);
            if (preferenceFaulted) GUILayout.Label(Text("panel.preferences-error"), wrap);
            GUILayout.BeginHorizontal();
            if (pending.Count != 0)
            {
                Button(Text("panel.save"), SavePending);
                Button(Text("panel.discard"), delegate { pending.Clear(); notice = null; });
            }
            Button(contextHelp ? Text("ui.hideHelp") : Text("ui.showHelp"), delegate { if(Save(new Dictionary<string,string>{{"desk.help",contextHelp?"false":"true"}}))contextHelp = !contextHelp; });
            if (tab == 6) Button(Text(pins.Contains(section)?"desk.unpin":"desk.pin"),TogglePin);
            GUILayout.FlexibleSpace();
            Button(Text("panel.close"), Close);
            GUILayout.EndHorizontal();
            if(contextHelp) DrawFootnote();
            textFocused=(GUI.GetNameOfFocusedControl()??"").StartsWith("tsu.",StringComparison.Ordinal);
            GUILayout.EndArea();
            GUI.DragWindow(new Rect(0,0,frame.width-250,Top));
        }

        private void DrawOverview()
        {
            GUILayout.Label(Text("panel.intro"), wrap);
            DrawInfinityLink();Overview17();
            Button(Text("desk.find"), delegate {SetTab(9);});
            foreach(int page in pins.ToArray()) {
                int go=page; Button("★  "+RailLabel(go,native.Sections), delegate {OpenPage(go);});
            }
            GUILayout.Label(language.Format("panel.version", TsunamiRuntime.Version), wrap);
            GUILayout.Label(language.Format("panel.loader", log.LoaderName == "UnityModManager" ? "Unity Mod Manager" : log.LoaderName), wrap);
            GUILayout.Label(Text("panel.ready"), wrap);
            GUILayout.Space(8);
            if(bindingMoved)GUILayout.Label(language.Format("desk.keyMoved",Chord()),wrap);
            GUILayout.Label(language.Format("panel.help",language.Locale=="de"?Chord().Replace("Ctrl","Strg"):Chord()), wrap);
            Button(Text("nav.toolkit"), delegate { OpenPage(0); });
        }

        private void DrawPreferences()
        {
            GUILayout.Label(language.Format("panel.opacity", Mathf.RoundToInt(opacity * 100)), wrap);
            GUILayout.BeginHorizontal();
            Button("−", delegate { SetOpacity(opacity - 0.05f); });
            float proposed = GUILayout.HorizontalSlider(opacity, MinimumOpacity, 1, GUILayout.ExpandWidth(true));
            if (proposed != opacity) SetOpacity(proposed);
            Button("+", delegate { SetOpacity(opacity + 0.05f); });
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            Button(Text("desk.required")+"   "+Text(requireCheckpoint?"panel.on":"panel.off"),delegate {
                if(Save(new Dictionary<string,string>{{"guard.manual",requireCheckpoint?"false":"true"}}))requireCheckpoint=!requireCheckpoint;
            });
            Preferences17();DrawAccessibility();
            GUILayout.Label(Text("panel.language"), wrap);
            Button((languageChoice == LanguageCatalog.Auto ? "• " : "") + Text("panel.auto"),
                delegate { SetLanguage(LanguageCatalog.Auto); });
            foreach (string locale in language.AvailableLocales)
            {
                Button((languageChoice == locale ? "• " : "") + language.DisplayName(locale),
                    delegate { SetLanguage(locale); });
            }
            GUILayout.Space(8);
            GUILayout.Label(language.Format("panel.scale", (int)Math.Round(100 * zoom)), wrap);
            GUILayout.BeginHorizontal();
            Button(Text("panel.decrease"), delegate { CaptureLayout17();SetZoom(-0.1f); });
            Button(Text("panel.increase"), delegate { CaptureLayout17();SetZoom(0.1f); });
            GUILayout.EndHorizontal();
        }

        private void DrawModule(string module)
        {
            GUILayout.Label(Text("panel.restart"), wrap);
            if (tab == 2) GUILayout.Label(Text("panel.save-warning"), wrap);
            if(tab==2) Companions17();
            foreach (PanelSetting setting in options)
                if (setting.Module == module) DrawSetting(setting);
        }

        private void DrawSetting(PanelSetting setting)
        {
            string saved = setting.ReadSaved(preferences);
            string desired;
            if (!pending.TryGetValue(setting.Key, out desired)) desired = saved;
            GUILayout.Label(SettingLabel(setting),wrap);
            GUILayout.BeginHorizontal();
            if (setting.Protected) GUILayout.Label(ValueLabel(setting, setting.Current), wrap);
            else if (setting.IsBoolean)
            {
                Button(ValueLabel(setting, desired), delegate { SetPending(setting, desired == "true" ? "false" : "true"); });
                if (desired != setting.Current) GUILayout.Label(language.Format("panel.running", ValueLabel(setting, setting.Current)), wrap);
            }
            else
            {
                double number = double.Parse(desired, CultureInfo.InvariantCulture);
                Button("−", delegate { SetNumber(setting, number - setting.Step); });
                GUILayout.Label(ValueLabel(setting, desired), GUILayout.MinWidth(45));
                Button("+", delegate { SetNumber(setting, number + setting.Step); });
                if (desired != setting.Current) GUILayout.Label(language.Format("panel.running", ValueLabel(setting, setting.Current)), wrap);
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(4);
        }

        private string SettingLabel(PanelSetting setting)
        {
            string masked17=Label17(setting);
            if(masked17!=null) return masked17;
            if(setting.Section=="salvage")return Text("native."+setting.Name);
            string prefix = setting.Section == "General" && setting.Name == "Enabled"
                ? (setting.Protected ? "core." : setting.Module.EndsWith(".expandedparty", StringComparison.Ordinal)
                   ? "party." : "convergence.") : "";
            return Text("setting." + prefix + setting.Section + "." + setting.Name);
        }

        private string ValueLabel(PanelSetting setting, string value)
        {
            if (setting.IsBoolean) return Text(value == "true" ? "panel.on" : "panel.off");
            return double.Parse(value, CultureInfo.InvariantCulture).ToString("0.##", language.Culture());
        }

        private void DrawDiagnostics()
        {
            Diagnose17();GUILayout.Label(Text("panel.core-note"), wrap);
            GUILayout.Label(NativeToolkit.ExplorationStatus(),wrap);
            GUILayout.Label(NativeToolkit.NarrativeReport(),wrap);
            foreach (PanelSetting setting in options)
                if (setting.Protected) DrawSetting(setting);
            GUILayout.Space(6);
            Button(Text("panel.clear-logs"), log.Clear);
            string[][] records = log.Snapshot();
            if (records.Length == 0) GUILayout.Label(Text("panel.no-events"), wrap);
            for (int i = records.Length - 1; i >= 0; i--)
                GUILayout.Label(Text("panel." + records[i][0]) + " • " + records[i][1], wrap);
        }

        private void Button(string label, Action action)
        {
            int index = drawActionIndex++;
            bool plusMinus=label=="+"||label=="−";
            string caption=useCursor && selected==index?"› "+label:label;
            bool primary=label==Text("desk.apply")||label==Text("ui.commit");
            bool activate;
            if(primary){accent.fontSize=typeSize;activate=GUILayout.Button(caption,accent);}
            else activate=plusMinus?GUILayout.Button(caption,GUILayout.Width(43)):GUILayout.Button(caption);
            if (Event.current.type == EventType.Repaint)
            {
                actions.Add(action);
                actionOffsets.Add(withinScroll ? GUILayoutUtility.GetLastRect() : new Rect());
            }
            if (activate)
            {
                listRow=-1;
                action();
                GUIUtility.ExitGUI();
            }
        }

        private void SetTab(int value)
        {
            if(Editing && value!=tab)return;
            diag17=false;confirm17=null;
            LeaveEmbedded();
            lastFeature=null; listRow=-1;
            if (value == tab || value < 0 || value >= Tabs.Length+2) return;
            if (tab == 6) DropRows();
            listening=-1; textFocused=false;
            editingProfile = null;
            if (value == 7) RefreshProfiles();
            tab = value;railReveal=true;
            scroll = Vector2.zero;
            actions.Clear();
            actionOffsets.Clear();
            selected = -1;
            useCursor = false;
        }

        private void SetLanguage(string value)
        {
            if (value != LanguageCatalog.Auto) value = language.FindLocale(value);
            if (value == null) return;
            if (value == languageChoice) return;
            if (!Save(new Dictionary<string, string> { { "ui.language", value } })) return;
            languageChoice = value;
            nextLocaleRead = DateTime.MinValue;
            RefreshGameLocale();
        }

        private void SetZoom(float delta)
        {
            float proposed = Mathf.Clamp(zoom + delta, 0.8f, 1.3f);
            string value = proposed.ToString("0.0", CultureInfo.InvariantCulture);
            if (Save(new Dictionary<string, string> { { "ui.scale", value } })) zoom = proposed;
        }

        private void SetOpacity(float value)
        {
            float proposed = Mathf.Round(Mathf.Clamp(value, MinimumOpacity, 1) * 100) / 100;
            if (proposed == opacity) return;
            opacity = proposed;
            layoutDirty = true;
            nextLayoutSave = DateTime.UtcNow.AddMilliseconds(600);
        }

        private void SetPending(PanelSetting setting, string value)
        {
            string normalized;
            if (setting.Protected || !setting.TryNormalize(value, out normalized)) return;
            if (normalized == setting.ReadSaved(preferences)) pending.Remove(setting.Key);
            else pending[setting.Key] = normalized;
            notice = null;
        }

        private void SetNumber(PanelSetting setting, double number)
        {
            double clamped = Math.Min(setting.Maximum, Math.Max(setting.Minimum, number));
            SetPending(setting, clamped.ToString("0.##", CultureInfo.InvariantCulture));
        }

        // No silent roster reduction from a preference change or an imported profile.
        private bool SupportsRoster(IDictionary<string,string> changes)
        {
            const string mod="org.jecs.tidesmod.expandedparty.";
            if(!changes.ContainsKey(mod+"Party.MaximumActivePartySize") && !changes.ContainsKey(mod+"General.Enabled"))return true;
            if(GameState.s_playerCharacter==null)return true;
            try {
                var party=Party.GetInstance();
                if(party==null||party.PartyMembers==null||GameState.IsLoading)return false;
                int count=0,slots=4,highest=-1;
                bool enabled=false;
                for(int i=0;i<party.PartyMembers.Length;i++) {
                    var member=party.PartyMembers[i];
                    if(member!=null&&!member.Secondary) { count++; highest=i; }
                }
                foreach(var opt in options)
                {
                    string value;
                    if(!changes.TryGetValue(opt.Key,out value))value=opt.ReadSaved(preferences);
                    if(opt.Key==mod+"Party.MaximumActivePartySize")slots=int.Parse(value,CultureInfo.InvariantCulture);
                    if(opt.Key==mod+"General.Enabled")enabled=value=="true";
                }
                return count>0 && PartyPolicy17.CapFits(count,highest,enabled?slots:4);
            }catch(Exception){return false;}
        }

        private void SavePending()
        {
            if (!SupportsRoster(pending)) {notice="desk.reduce";return;}
            if (pending.Count != 0 && !preferenceFaulted && Save(pending))
            {
                pending.Clear();
                notice = "panel.saved";
            }
        }

        private void SaveLayout()
        {
            layoutDirty = false;
            Save(new Dictionary<string, string> {
                { "ui.opacity", opacity.ToString("0.00", CultureInfo.InvariantCulture) },
                { "ui.width", frame.width.ToString("0", CultureInfo.InvariantCulture) },
                { "ui.height", frame.height.ToString("0", CultureInfo.InvariantCulture) },
                { "ui.x", frame.x.ToString("0", CultureInfo.InvariantCulture) },
                { "ui.y", frame.y.ToString("0", CultureInfo.InvariantCulture) }
            });
        }

        private bool Save(IDictionary<string, string> values)
        {
            if (preferenceFaulted) { notice = "panel.preferences-error"; return false; }
            try
            {
                preferences.Save(values);
                preferenceFaulted = false;
                return true;
            }
            catch (IOException failure) { log.Log("Wellspring", "Error", "TSUNAMI_PREFERENCES_SAVE_FAILED " + failure.Message); }
            catch (InvalidDataException failure) { log.Log("Wellspring", "Error", "TSUNAMI_PREFERENCES_SAVE_FAILED " + failure.Message); }
            catch (UnauthorizedAccessException failure) { log.Log("Wellspring", "Error", "TSUNAMI_PREFERENCES_SAVE_FAILED " + failure.Message); }
            notice = "panel.settings-error";
            return false;
        }

        private float ReadFloat(string key, float fallback, float min, float max)
        {
            float value;
            return float.TryParse(preferences.Read(key, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                && value >= min && value <= max ? value : fallback;
        }

        private void Close()
        {
            Hub.route17=null;Hub.fromCatalog17=false;mini17=window17=diag17=false;back17=-1;confirm17=null;NativeToolkit.EndZoom17();
            revealEcho17=revealPair17=false;
            if(native!=null)native.GlobalReveal17=false;
            LeaveEmbedded();
            ClearDirectory();
            DropRows();
            listening=-1; textFocused=false;
            editingProfile = null;
            actions.Clear();
            actionOffsets.Clear();
            visible = false;
            closedFrame = Time.frameCount;
            ReleaseInput();
            if (layoutDirty) SaveLayout();
        }

        internal void Stop()
        {
            Close();
            ReleaseNativeNavigation();
            AwardScaling.Stop();
            reading.Stop();
            StopDesks();
            if (skin != null) UnityEngine.Object.Destroy(skin);
            if (font != null) UnityEngine.Object.Destroy(font);
        }

        private void Open()
        {
            if (!CanOpen(SceneManager.GetActiveScene().name)) return;
            if (tab == 7) RefreshProfiles();
            if (tab == 6) Query();
            visible = true;
            actions.Clear();
            actionOffsets.Clear();
            MaintainNativeNavigation();
            selected = -1;
            useCursor = false;
            StartNavigation();
            RefreshGameLocale();
        }
    }
}
