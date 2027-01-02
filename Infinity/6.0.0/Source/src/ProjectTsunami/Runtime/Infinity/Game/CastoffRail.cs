// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2027 The Mad Engineer
using InfinityToolkit;
using InXile.Input;
using inXile.UI;
using UnityEngine;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class UnifiedPanel
    {
        private GUIStyle railSearch;
        private Texture2D magnifier;
        private bool featureDrawn;

        private void CreateSearchStyle()
        {
            railSearch=new GUIStyle(railFace);
            railSearch.normal.background=Tile(new Color(.026f,.055f,.07f),new Color(.19f,.31f,.31f));
            railSearch.normal.textColor=new Color(.72f,.83f,.81f);
            railSearch.padding=new RectOffset(34,4,1,1);
            railSearch.wordWrap=false;
            activeRail.normal.textColor=Jade;
            magnifier=new Texture2D(32,32,TextureFormat.RGBA32,false);
            for (int y=0;y<32;y++) for (int x=0;x<32;x++)
            {
                float dx=x-12,dy=19-y;
                float ring=Mathf.Abs(Mathf.Sqrt(dx*dx+dy*dy)-9);
                float handle=Mathf.Max(Mathf.Abs(dx-dy)*.71f,Mathf.Abs(dx+dy-22)*.71f-6);
                Color c=railSearch.normal.textColor;
                c.a=Mathf.Clamp01(2-Mathf.Min(ring,handle));
                magnifier.SetPixel(x,y,c);
            }
            magnifier.Apply(false,true);
            art.Add(magnifier);
        }

        private void DrawCastoffRail()
        {
            if (railSearch==null) CreateSearchStyle();
            float width=Rail-5, height=frame.height-Top-9;
            var layout=new CastoffRailLayout(width,height,typeSize,Hub.FeatureRailHeight(height));
            float left=4+layout.Margin;
            var find=new Rect(left,Top+layout.Margin,width-2*layout.Margin,layout.SearchHeight);
            var title=new GUIContent(Text("desk.find"));
            railSearch.fontSize=typeSize;
            while (railSearch.fontSize>11 && railSearch.CalcSize(title).x>find.width-2) railSearch.fontSize--;
            if (GUI.Button(find,title,railSearch)) { MoveTo(-10); GUIUtility.ExitGUI(); }
            GUI.DrawTexture(new Rect(find.x+9,find.center.y-10,20,20),magnifier);
            if (!Hub.FeatureActive && FocusedPage==-10) Block(new Rect(find.x,find.y,4,find.height),Jade);

            string[] pages=native.Sections;
            float rw=width-layout.Margin-19,y=0;
            int current=FocusedPage;
            foreach (int n in CastoffRailLayout.Pages)
            {
                float step=Mathf.Max(layout.RowHeight,railFace.CalcHeight(new GUIContent(RailLabel(n,pages)),rw)+3);
                if (railReveal && n==current)
                    railScroll.y=CastoffRailLayout.Reveal(railScroll.y,y,step,layout.GameHeight);
                y+=step;
            }
            railReveal=false;
            railScroll=GUI.BeginScrollView(new Rect(left,Top+layout.GameTop,width-layout.Margin,layout.GameHeight),
                railScroll,new Rect(0,0,rw,y));
            int clicked=int.MinValue;
            try
            {
                y=0;
                foreach (int n in CastoffRailLayout.Pages)
                {
                    string label=RailLabel(n,pages);
                    bool active=!Hub.FeatureActive && n==current;
                    float step=Mathf.Max(layout.RowHeight,railFace.CalcHeight(new GUIContent(label),rw)+3);
                    if (GUI.Button(new Rect(0,y,rw,step),label,active?activeRail:railFace)) clicked=n;
                    if (active) Block(new Rect(0,y,4,step),Jade);
                    y+=step;
                }
            }
            finally { GUI.EndScrollView(); }
            if (clicked!=int.MinValue) { MoveTo(clicked); GUIUtility.ExitGUI(); }
            bool enabled=GUI.enabled;
            try
            {
                GUI.enabled=enabled && (Hub.FeatureActive || CanLeaveTools());
                Hub.DrawFeatureRail(new Rect(4,Top+layout.FeatureTop,width,layout.FeatureHeight),FeatureRow);
            }
            finally { GUI.enabled=enabled; }
        }

        private bool DrawEmbeddedBody()
        {
            if(Event.current.type==EventType.Layout && Hub.route17!=null)
            {
                string id=Hub.route17;Hub.route17=null;
                if(Hub.FeatureActive && Hub.FeatureName=="Catalog" && CanLeaveTools()){
                    LeaveEmbedded();Hub.fromCatalog17=true;Items17Open(4,id);
                }
            }
            if (Event.current.type==EventType.Layout && Hub.CastoffPadNeeded) ReadNativeFeaturePad();
            if (featureDrawn!=Hub.FeatureActive)
            {
                // Rail clicks and Escape can arrive between Layout and Repaint.
                // Never consume the other view's GUILayout groups.
                if (Event.current.type!=EventType.Layout) return true;
                featureDrawn=Hub.FeatureActive;
                textFocused=false;
                ResetCursor();
                if (!featureDrawn) { CastoffAwards.Clear(); ReturnFromFeature();
                    if(tab==9 && back17>=0)GoBack17(); }
            }
            if (!Hub.FeatureActive) return false;
            lastFeature=Hub.FeatureName;
            Hub.DrawFeaturePage(new Rect(Rail+18,Top+8,ContentWidth,frame.height-Top-16));
            GUI.DragWindow(new Rect(0,0,frame.width-250,Top));
            return true;
        }

        private static void ReadNativeFeaturePad()
        {
            var source=UIManager.StandaloneInput;
            int slot=source==null?0:SelectedJoystick(source.verticalAxis);
            if (slot==0) { Hub.CastoffPad(0,0,0,false,false,false,false); return; }
            bool ps=source.submitButton!=null &&
                source.submitButton.EndsWith(" PS4 Controller",System.StringComparison.Ordinal);
            bool dpad=slot<=NativeDpadSlots;
            float x=dpad && !string.IsNullOrEmpty(source.secondaryHorizontalAxis)
                ? Input.GetAxisRaw(source.secondaryHorizontalAxis) : 0;
            float y=dpad && !string.IsNullOrEmpty(source.secondaryVerticalAxis)
                ? Input.GetAxisRaw(source.secondaryVerticalAxis) : 0;
            if (Mathf.Abs(y)<=.6f) y=Input.GetAxis(source.verticalAxis);
            // Device-specific buttons avoid treating a keyboard submit as a pad action.
            Hub.CastoffPad(slot,x,y,
                Input.GetKey(ControlMapping.ConvertKeyCodeJoystickIndex(KeyCode.Joystick1Button4,slot)),
                Input.GetKey(ControlMapping.ConvertKeyCodeJoystickIndex(KeyCode.Joystick1Button5,slot)),
                Input.GetKey(ControllerButton(slot,ps,false)),Input.GetKey(ControllerButton(slot,ps,true)));
        }
    }
}
