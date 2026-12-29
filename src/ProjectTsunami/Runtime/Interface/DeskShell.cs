// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
using System;
using System.Collections.Generic;
using UnityEngine;
namespace ProjectTsunami.Runtime
{
    internal sealed partial class UnifiedPanel
    {
        private const float Top=66;
        private float Rail {get {return Mathf.Clamp(frame.width*.185f,154,254);}}
        private float ContentWidth {get {return frame.width-Rail-36;}}
        private static readonly Color Ink=new Color(.035f,.075f,.087f,1f), Foil=new Color(.87f,.59f,.35f), Ivory=new Color(.99f,.93f,.81f), Jade=new Color(.05f,.89f,.80f);
        private GUIStyle heading, titleFace, railFace, helpStyle, activeRail, topButton;
        private Font book;
        private readonly List<Texture2D> art=new List<Texture2D>();
        private Texture2D insignia,wheel;
        private Vector2 railScroll;
        private static readonly int[] navigation={-1,0,-3,3,25,26,2,1,5,6,15,23,-8,-9,-2,-10,-4,-5,-6,4,7,8,9,10,11,12,13,14,16,17,18,19,20,21,22,24};
        private Texture2D Tile(Color inside,Color edge)
        {
            var t=new Texture2D(12,12,TextureFormat.RGBA32,false);
            for(int x=0;x<12;x++)for(int y=0;y<12;y++)
                t.SetPixel(x,y,x*y==0||x==11||y==11?edge:inside);
            t.filterMode=FilterMode.Point;t.wrapMode=TextureWrapMode.Clamp;t.Apply(false,true);art.Add(t);return t;
        }
        private static GUIStyle Face(GUIStyle basis,int size,Color color,TextAnchor align)
        {
            var s=new GUIStyle(basis);s.fontSize=size;s.alignment=align;s.normal.textColor=color;s.wordWrap=true;
            s.richText=false;s.fixedHeight=0;s.stretchWidth=true;
            return s;
        }
        private void InitializeTheme()
        {
            var dark=Tile(new Color(.05f,.115f,.13f),new Color(.32f,.40f,.39f));
            var bright=Tile(new Color(.04f,.24f,.25f),Jade);
            var field=Tile(new Color(.026f,.055f,.07f),Foil);
            skin.button.normal.background=dark;skin.button.hover.background=bright;skin.button.active.background=field;
            skin.button.focused.background=bright;
            skin.button.border=new RectOffset(1,1,1,1);
            skin.button.normal.textColor=skin.button.hover.textColor=skin.button.active.textColor=skin.button.focused.textColor=Ivory;
            skin.button.padding=new RectOffset(9,9,6,6);
            skin.textField.normal.background=field;skin.textField.border=new RectOffset(1,1,1,1);
            skin.textField.padding=new RectOffset(6,6,5,5);
            skin.textField.normal.textColor=skin.textField.focused.textColor=Ivory;
            skin.label.normal.textColor=wrap.normal.textColor=Ivory;
            heading=Face(wrap,26,Ivory,TextAnchor.MiddleLeft);heading.fontStyle=FontStyle.Bold;
            titleFace=Face(wrap,32,Ivory,TextAnchor.MiddleLeft);titleFace.wordWrap=false;
            try{book=Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Cambria","Times New Roman"},32);if(book!=null)titleFace.font=book;}catch(Exception){}
            topButton=new GUIStyle(skin.button);topButton.wordWrap=false;
            railFace=Face(skin.button,16,Ivory,TextAnchor.MiddleLeft);
            railFace.padding=new RectOffset(14,5,4,4);railFace.margin=new RectOffset(0,0,0,0);
            railFace.normal.background=Tile(new Color(.06f,.105f,.12f),new Color(.13f,.18f,.185f));
            activeRail=new GUIStyle(railFace);activeRail.normal.background=bright;
            helpStyle=Face(wrap,15,Ivory,TextAnchor.MiddleLeft);
            helpStyle.normal.background=Tile(new Color(.072f,.14f,.15f),new Color(.22f,.34f,.34f));
            helpStyle.border=new RectOffset(1,1,1,1);helpStyle.padding=new RectOffset(12,9,7,7);
            insignia=Orbit(124,false);wheel=Orbit(502,true);
            for(int i=0;i<pigments.Length;i++)gems[i]=Jewel(pigments[i]);
            gems[5]=Jewel(Foil);gems[6]=Jewel(Ivory);
            accent=new GUIStyle(skin.button);
            accent.normal.background=Tile(Jade,Color.white);
            accent.normal.textColor=new Color(.02f,.075f,.07f);accent.fontStyle=FontStyle.Bold;
        }
        private static void Block(Rect r, Color color)
        {
            if(Event.current.type!=EventType.Repaint)return;
            Color before=GUI.color;GUI.color=before*color;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=before;
        }
        private string RailLabel(int n,string[] pages)
        {
            if(n<0)return n==-9?Text("desk.keys"):n==-10?Text("desk.find"):n==-3?Text("desk.party"):Text("nav."+Tabs[-1-n]);
            switch(n){case 0:return Text("desk.hero");case 1:return Text("desk.pools");case 25:return Text("desk.cyphers");case 26:return Text("desk.artifacts");case 23:return Text("desk.story");default:return pages[n];}
        }
        private string CurrentTitle()
        {
            return tab==6?native.Sections[section]:RailLabel(-1-tab,null);
        }
        private void OpenPage(int i)
        {
            if(i<0||i>=native.Sections.Length)return;
            SetTab(6);DropRows();section=i;railReveal=true;Query();
        }
        private void MoveTo(int n)
        {
            if(n<0)SetTab(-1-n);else OpenPage(n);
        }
        private static readonly int[] controllerOrder={-1,0,-2,-3,3,25,26,2,1,5,6,15,23,-8,-9,-10,-4,-5,-6,4,7,8,9,10,11,12,13,14,16,17,18,19,20,21,22,24};
        private void CycleDesk(int step)
        {
            // Legacy settings and party indexes are stable for saved bindings.
            int[] order=controllerOrder;
            int ix=Array.IndexOf(order,tab==6?section:-tab-1);
            MoveTo(order[(Math.Max(0,ix)+step+order.Length)%order.Length]);
            railReveal=true;
        }
        private bool railReveal=true;
        private bool maximized;
        private Rect priorFrame;
        private bool dragging;
        private Vector2 dragStart,startSize;
        private void DrawShell()
        {
            float w=frame.width,h=frame.height;
            Color hair=new Color(.66f,.47f,.31f,.74f);
            Block(new Rect(0,0,w,h),Ink);
            Block(new Rect(1,1,w-2,2),Foil);Block(new Rect(1,h-3,w-2,2),Foil);
            Block(new Rect(1,2,2,h-4),Foil);Block(new Rect(w-3,2,2,h-4),Foil);
            Block(new Rect(3,Top-1,w-6,1),Foil);Block(new Rect(Rail,Top,1,h-Top-3),hair);
            for(int i=0;i<3;i++){
                float off=6+i*4;
                Block(new Rect(off,off,24-i*6,1),Foil);Block(new Rect(off,off,1,24-i*6),Foil);
                Block(new Rect(w-off-24+i*6,h-off,24-i*6,1),Foil);Block(new Rect(w-off,h-off-24+i*6,1,24-i*6),Foil);
            }
            GUI.DrawTexture(new Rect(31,8,50,50),insignia);
            titleFace.fontSize=(int)Mathf.Clamp((w-(languageChoice=="en"||w<=790?328:409))/14.8f,19,36);
            GUI.Label(new Rect(91,4,w-(languageChoice=="en"||w<=790?335:415),Top-8),"The Last Castoff’s Toolkit",titleFace);
            if(languageChoice!="en"&&w>790&&GUI.Button(new Rect(w-314,14,75,38),"EN")){SetLanguage("en");GUIUtility.ExitGUI();}
            var windowTitle=new GUIContent(Text("desk.window"));
            topButton.fontSize=Mathf.Min(18,typeSize);
            while(topButton.fontSize>11&&topButton.CalcSize(windowTitle).x>169)topButton.fontSize--;
            if(GUI.Button(new Rect(w-233,14,171,38),windowTitle,topButton)){SetTab(1);GUIUtility.ExitGUI();}
            if(GUI.Button(new Rect(w-52,14,36,38),"×")){Close();GUIUtility.ExitGUI();}
            var e=Event.current;
            if(e.type==EventType.MouseDown&&e.button==0&&e.clickCount==2&&e.mousePosition.y<Top&&e.mousePosition.x<w-239){
                if(!maximized){priorFrame=frame;Dimensions(Screen.width-18,Screen.height-18);frame.x=frame.y=5;}
                else {Dimensions(priorFrame.width,priorFrame.height);frame.x=priorFrame.x;frame.y=priorFrame.y;}
                maximized=!maximized;e.Use();
            }
            if(e.type==EventType.MouseDown&&e.button==0&&new Rect(w-24,h-24,24,24).Contains(e.mousePosition))
            {dragging=true;dragStart=e.mousePosition;startSize=new Vector2(w,h);e.Use();}
            if(dragging&&e.type==EventType.MouseDrag){var size=startSize+e.mousePosition-dragStart;Dimensions(size.x,size.y);e.Use();}
            if(e.rawType==EventType.MouseUp)dragging=false;
            heading.fontSize=Mathf.Max(typeSize+10,27);
            railFace.fontSize=activeRail.fontSize=typeSize;
            helpStyle.fontSize=Mathf.Max(13,typeSize-1);
            string[] pages=native.Sections;
            float rw=Rail-23, y=0;
            foreach(int n in navigation){
                float step=Mathf.Max(typeSize+21,railFace.CalcHeight(new GUIContent(RailLabel(n,pages)),rw)+6);
                if(railReveal && n==(tab==6?section:-tab-1)){
                    if(y<railScroll.y || y+step>railScroll.y+h-Top-9)railScroll.y=Mathf.Max(0,y-2*step);
                    if(y<h-Top-step-9)railScroll.y=0;
                }
                y+=step;
            }
            railReveal=false;
            railScroll=GUI.BeginScrollView(new Rect(4,Top,Rail-5,h-Top-9),railScroll,new Rect(0,0,rw,y));
            y=0;
            foreach(int n in navigation)
            {
                string label=RailLabel(n,pages);
                bool active=n<0?tab==(-n-1):tab==6&&section==n;
                float height=Mathf.Max(typeSize+21,railFace.CalcHeight(new GUIContent(label),rw)+6);
                if(GUI.Button(new Rect(0,y,rw,height),label,active?activeRail:railFace)){MoveTo(n);GUIUtility.ExitGUI();}
                if(active)Block(new Rect(0,y,4,height),Jade);
                y+=height;
            }
            GUI.EndScrollView();
            Block(new Rect(Rail+18,Top+heading.fontSize+22,ContentWidth,1),Foil);
        }
        private void DrawFootnote()
        {
            string text=tab==6?(section==5?Text("native.tideEffect"):section==1||section==0?Text("desk.persistence"):Text("tip.toolkit")):
                tab==8?Text("desk.bindHelp"):tab==9?Text("desk.searchTip"):Text("tip."+Tabs[tab]);
            var content=new GUIContent(Text("desk.help")+"   "+text);
            float height=helpStyle.CalcHeight(content,ContentWidth-18);
            GUILayout.Label(content,helpStyle,GUILayout.Height(Mathf.Max(height+6,typeSize*2+12)));
        }
        private sealed class DeskHit
        {
            internal int Page;
            internal string Label,Detail,Id,Route,Owner,Filter;
            internal bool Exact;
        }
        private readonly List<DeskHit> hits=new List<DeskHit>();
        private readonly List<int> folded=new List<int>();
        private readonly HashSet<int> limited=new HashSet<int>();
        private string term="",directoryStamp;
        private int directoryOffset;
        private const int DirectorySize=12;
        private void ClearDirectory()
        {
            hits.Clear();folded.Clear();limited.Clear();directoryOffset=0;directoryStamp=null;
        }
        private void FindEverywhere()
        {
            ClearDirectory();
            string filter=term.Trim();
            if(filter.Length<2)return;
            string[] pages=native.Sections;
            directoryStamp=NativeToolkit.DirectoryStamp();
            // Never open a profile, change a recipient, poll account APIs, expire loot,
            // or resolve a distant map to enumerate results. Every section is navigable.
            for(int k=0;k<pages.Length;k++)
                if(pages[k].IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0 ||
                    String.Equals(NativeToolkit.PageId(k),filter,StringComparison.OrdinalIgnoreCase))
                    hits.Add(new DeskHit{Page=k,Label=pages[k],Id=NativeToolkit.PageId(k)});
            if(directoryStamp==null)return;
            foreach(int k in new[]{0,1,2,3,4,5,6,7,8,9,10,11,13,15,16,18,19,20,22,23,24})
            {
                var candidate=new NativeToolkit(Text){IsDirectory=true};
                foreach(var row in candidate.Search(k,filter)){
                    if(!row.Listed)continue;
                    hits.Add(new DeskHit{Page=k,Label=row.Label,Detail=row.Detail,Id=row.SearchId,
                        Route=row.Route,Owner=row.OwnerKey,Filter=filter,
                        Exact=String.Equals(filter,k==9 && row.SearchId!=null ? row.SearchId.Trim() : row.SearchId,StringComparison.OrdinalIgnoreCase) ||
                              String.Equals(filter,row.Route,StringComparison.OrdinalIgnoreCase)});
                }
                if(candidate.Truncated)limited.Add(k);
                candidate.Invalidate();
            }
            // Equal labels need not represent equal objects. Keep the actor or template context.
            hits.Sort(delegate(DeskHit a,DeskHit b){
                int d=a.Page.CompareTo(b.Page);
                if(d==0)d=b.Exact.CompareTo(a.Exact);
                if(d==0)d=String.CompareOrdinal(a.Label,b.Label);
                if(d==0)d=String.CompareOrdinal(a.Owner,b.Owner);
                if(d==0)d=String.CompareOrdinal(a.Id,b.Id);
                if(d==0)d=String.CompareOrdinal(a.Route,b.Route);
                return d;
            });
        }
        private void OpenHit(DeskHit found)
        {
            if(found==null||!hits.Contains(found)||found.Page<0||found.Page>=native.Sections.Length)return;
            if(found.Detail==null){OpenPage(found.Page);return;}
            SetTab(6);DropRows();section=found.Page;railReveal=true;
            if(directoryStamp==null||directoryStamp!=NativeToolkit.DirectoryStamp()||found.Filter!=term.Trim()){
                ClearDirectory();message=Text("native.cancelled");ResetCursor();return;
            }
            // Inventory previews deliberately omit mutable stock, recipient and source details.
            // Re-query one unique template ID and show its current state before any review.
            bool catalog=(section==3 || section==4 || section==11 || section==25 || section==26)
                && !String.IsNullOrEmpty(found.Id);
            search=found.Route ?? (catalog?found.Id:found.Filter);
            Query();
            NativeRow matched=null;
            for(int i=0;i<rows.Length;++i){
                NativeRow r=rows[i];
                if(!r.Listed||found.Owner!=r.OwnerKey)continue;
                if(found.Route!=null && found.Route!=(r.Route??r.SearchId))continue;
                if(found.Route==null && found.Id!=r.SearchId)continue;
                if(!catalog && (r.Label!=found.Label||r.Detail!=found.Detail))continue;
                // The catalog preview has no owner or action. Open only one exact identifier
                // under the current recipient, leaving its independent review unarmed.
                if(matched!=null){matched=null;break;}
                matched=r;
                offset=i/PageSize*PageSize;
            }
            if(matched!=null)SelectRow(matched);
            else { offset=0;message=Text("native.cancelled"); }
        }
        private void DrawDirectory()
        {
            GUILayout.BeginHorizontal();GUI.SetNextControlName("tsu.find");
            string next=GUILayout.TextField(term,80,GUILayout.MinWidth(ContentWidth*.43f));
            if(next!=term){ClearDirectory();term=next;}
            Button(Text("ui.search"),delegate {FindEverywhere();ResetCursor();});
            Button(Text("ui.clear"),delegate {ClearDirectory();term="";ResetCursor();});
            GUILayout.EndHorizontal();
            string[] names=native.Sections;
            int lastPage=-1;
            int end=Math.Min(hits.Count,directoryOffset+DirectorySize);
            if(hits.Count>DirectorySize)
            {
                GUILayout.BeginHorizontal();
                if(directoryOffset>0)Button("‹",delegate {directoryOffset-=DirectorySize;ResetCursor();});
                GUILayout.Label((directoryOffset+1)+"–"+end+" / "+hits.Count,wrap);
                if(end<hits.Count)Button("›",delegate {directoryOffset+=DirectorySize;ResetCursor();});
                GUILayout.EndHorizontal();
            }
            if(limited.Count>0)GUILayout.Label(Text("native.narrow"),wrap);
            for(int i=directoryOffset;i<end;i++){
                DeskHit h=hits[i];
                if(lastPage!=h.Page){
                    int page=h.Page; lastPage=page;
                    Button((folded.Contains(page)?"＋ ":"− ")+names[page],delegate{
                         if(!folded.Remove(page))folded.Add(page);ResetCursor();
                    });
                }
                if(folded.Contains(h.Page))continue;
                DeskHit found=h;
                string text=h.Label+(string.IsNullOrEmpty(h.Detail)?"":"    "+h.Detail);
                string id=h.Route??h.Id;
                if(!String.IsNullOrEmpty(id) && text.IndexOf(id,StringComparison.OrdinalIgnoreCase)<0)
                    text+=" · "+id;
                if(!String.IsNullOrEmpty(h.Owner)){
                    string owner=h.Owner.Substring(0,Math.Min(16,h.Owner.Length));
                    if(text.IndexOf(owner,StringComparison.OrdinalIgnoreCase)<0)text+=" · "+owner;
                }
                Button(text,delegate {OpenHit(found);});
            }
            if(term.Length==0)for(int i=0;i<names.Length;i++){
                int index=i;Button(names[index],delegate {OpenPage(index);});
            }
        }
    }
}
