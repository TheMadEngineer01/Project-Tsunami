// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
using System;
using System.Collections.Generic;
using UnityEngine;
namespace ProjectTsunami.Runtime
{
    internal sealed partial class UnifiedPanel
    {
        private static readonly Color[] pigments={
            new Color(.22f,.71f,.99f),new Color(1,.42f,.36f),new Color(.68f,.48f,.99f),
            new Color(1,.77f,.25f),new Color(.84f,.86f,.89f)};
        private static readonly string[] pigmentKey={"blue","red","indigo","gold","silver"};
        private static readonly float[] angles={-90,-162,-18,126,54};
        private int tideIndex=-1,tideValue;
        private static float Band(float x,float w){return Mathf.Clamp01((w-Mathf.Abs(x))*230f);}
        private Texture2D Orbit(int length,bool dial)
        {
            // Generated once from circles, radial ticks and spiral arms. No game art.
            var t=new Texture2D(length,length,TextureFormat.RGBA32,false);
            var px=new Color32[length*length];
            for(int y=0;y<length;y++)for(int x=0;x<length;x++){
                float u=(2*x+1f)/length-1f,v=(2*y+1f)/length-1f;
                float r=Mathf.Sqrt(u*u+v*v),a=Mathf.Atan2(v,u);
                if(r>1)continue;
                Color c=Jade;float alpha=0;
                if(dial){
                    c=Foil;
                    alpha=Mathf.Max(Band(r-.911f,.011f),Band(r-.864f,.007f));
                    alpha=Mathf.Max(alpha,Mathf.Max(Band(r-.706f,.006f),Band(r-.565f,.006f)));
                    alpha=Mathf.Max(alpha,Mathf.Max(Band(r-.362f,.007f),Band(r-.313f,.009f)));
                    if(r>.86f&&r<.91f)alpha=Mathf.Max(alpha,Mathf.Abs(Mathf.Cos(90*a))>.94f?.68f:0);
                    if(r>.30f&&r<.86f) {
                        alpha=Mathf.Max(alpha,Band(Mathf.Sin(5*a)*r,.015f)*.58f);
                        float spoke=Mathf.Cos(Mathf.Repeat(a+Mathf.PI*.1f,Mathf.PI*.4f)-Mathf.PI*.2f);
                        alpha=Mathf.Max(alpha,Band(r*spoke-.214f,.009f)*.78f);
                        for(int k=0;k<5;k++){
                            float beta=k*Mathf.PI*.4f+Mathf.PI*.1f;
                            float rr=Mathf.Abs(r*r+.09f-.6f*r*Mathf.Cos(a-beta)-.16f);
                            alpha=Mathf.Max(alpha,Band(rr,.005f)*.72f);
                        }
                    }
                    if(r>.87f&&Mathf.Abs(Mathf.Sin(2*a))<.09f*(1-r)*9f)alpha=1;
                    if(r<.3f){
                        c=Jade; float z=r/.3f;
                        alpha=.22f+Mathf.Clamp01(1-z)*.36f+Mathf.Pow(Mathf.Max(0,Mathf.Cos(a*3+z*10)),5)*.46f;
                    }
                }else{
                    alpha=Mathf.Max(Band(r-.84f,.022f),Band(r-.444f,.02f));
                    if(r<.84f)alpha=Mathf.Max(alpha,Band(Mathf.Cos(a*1.5f+r*5f)*r,.05f));
                }
                c.a=Mathf.Clamp01(alpha);px[y*length+x]=c;
            }
            t.SetPixels32(px);t.Apply(false,true);art.Add(t);return t;
        }
        private GUIStyle accent;
        private readonly Texture2D[] gems=new Texture2D[7];
        private Texture2D Jewel(Color color)
        {
            var tex=new Texture2D(96,96,TextureFormat.RGBA32,false);
            var pixels=new Color32[96*96];
            for(int y=0;y<96;y++)for(int x=0;x<96;x++){
                float u=(x-47.5f)/47,v=(y-47.5f)/47,r=Mathf.Sqrt(u*u+v*v);
                if(r>1)continue;
                float h=Mathf.Sqrt(1-r*r);
                float lit=Mathf.Max(0,-.40f*u+.58f*v+.71f*h);
                var c=color*(.34f+.56f*lit+.24f*h);
                float rim=Mathf.Pow(r,8);
                c=Color.Lerp(c,color,rim*.54f);
                c=Color.Lerp(c,Color.white,Mathf.Pow(lit,23)*.96f);
                if(r>.90f)c=Color.Lerp(Foil,Ivory,lit);
                else if(r>.84f)c*=.57f;
                c.a=Mathf.Clamp01((1-r)*56);
                pixels[y*96+x]=c;
            }
            tex.SetPixels32(pixels);tex.Apply(false,true);art.Add(tex);return tex;
        }
        private void Gem(Rect r,Color color,bool active)
        {
            int i=Array.IndexOf(pigments,color);
            GUI.DrawTexture(r,gems[i>=0?i:active?6:5]);
        }
        private void StageTide(int n,int value,NativeRow row)
        {
            if(!row.CanEdit)return;
            tideValue=Mathf.Clamp(value,row.Minimum,row.Maximum);
            tideIndex=tideValue==row.Current?-1:n;
        }
        private void PrepareTide(NativeRow chosen)
        {
            if(tideIndex<0||chosen==null||!chosen.CanEdit)return;
            target=chosen;input=tideValue.ToString(System.Globalization.CultureInfo.InvariantCulture);
            tideIndex=-1;Prepare();
        }
        private bool DrawTidalInfluence()
        {
            var found=new NativeRow[5];
            var leads=new List<string>();
            for(int i=0;i<5;i++){
                foreach(var row in rows)if(row.Label==Text("native."+pigmentKey[i]))found[i]=row;
                if(found[i]==null||!found[i].CanEdit)return false;
                if(found[i].Detail.EndsWith(Text("native.dominant"),StringComparison.Ordinal))leads.Add(found[i].Label);
            }
            int active=tideIndex>=0?tideIndex:0;
            bool wide=ContentWidth>Mathf.Max(710,typeSize*44);
            float diagram=Mathf.Min(336,ContentWidth*.338f);
            GUILayout.Label(Text("desk.influence"),heading);
            GUILayout.Space(12);
            if(wide)GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(wide?ContentWidth-diagram-54:ContentWidth-26));
            for(int k=0;k<5;k++){
                int ix=k;
                NativeRow r=found[k];
                int now=tideIndex==ix?tideValue:r.Current;
                GUILayout.BeginHorizontal();
                var mark=GUILayoutUtility.GetRect(18,24,GUILayout.Width(18));
                Gem(new Rect(mark.x,mark.y+5,14,14),pigments[k],false);
                GUILayout.Label(r.Label,wrap,GUILayout.Width(Mathf.Max(69,typeSize*5)));
                Button("−",delegate{StageTide(ix,now-1,r);});
                Color old=GUI.color;GUI.color*=pigments[k];
                GUILayout.BeginVertical();GUILayout.Space(9);
                Rect range=GUILayoutUtility.GetRect(80,20,GUILayout.ExpandWidth(true));
                GUI.color=old;
                float fraction=(now-r.Minimum)/(float)Math.Max(1,r.Maximum-r.Minimum);
                float available=range.width-18;
                Block(new Rect(range.x+9,range.y+7,available,6),new Color(.26f,.34f,.37f));
                Block(new Rect(range.x+9,range.y+7,fraction*available,6),pigments[ix]);
                Gem(new Rect(range.x+fraction*available,range.y+1,18,18),pigments[ix],false);
                Color invisible=old;invisible.a=0;GUI.color=invisible;
                float raw=GUI.HorizontalSlider(range,now-r.Minimum,0,r.Maximum-r.Minimum);
                int chosen=r.Minimum+Mathf.Clamp(Mathf.RoundToInt(raw),0,r.Maximum-r.Minimum);
                GUILayout.EndVertical();
                GUI.color=old;
                if(chosen!=now)StageTide(ix,chosen,r);
                Button("+",delegate{StageTide(ix,now==int.MaxValue?now:now+1,r);});
                GUILayout.Label(now.ToString(),helpStyle,GUILayout.Width(Math.Max(61,now.ToString().Length*typeSize*.67f+24)));
                GUILayout.EndHorizontal();
                GUILayout.Space(wide?Mathf.Clamp(diagram/5-typeSize-12,12,31):9);
            }
            GUILayout.EndVertical();
            GUILayout.BeginVertical(GUILayout.Width(wide?diagram:ContentWidth-40));
            var area=GUILayoutUtility.GetRect(diagram,diagram,GUILayout.ExpandWidth(true));
            var center=area.center;
            GUI.DrawTexture(new Rect(center.x-diagram/2,center.y-diagram/2,diagram,diagram),wheel);
            for(int i=0;i<5;i++){
                float angle=angles[i]*Mathf.Deg2Rad;bool leader=leads.Contains(found[i].Label);
                float radius=diagram*.35f;
                float x=center.x+radius*Mathf.Cos(angle),y=center.y+radius*Mathf.Sin(angle);
                float d=diagram*(leader?.14f:.097f);
                Gem(new Rect(x-d/2-2,y-d/2-2,d+4,d+4),leader?Ivory:Foil,leader);
                Gem(new Rect(x-d/2,y-d/2,d,d),pigments[i],leader);
            }
            var centerStyle=new GUIStyle(wrap);centerStyle.alignment=TextAnchor.MiddleCenter;
            GUILayout.Label(Text("desk.currentTide"),centerStyle);
            centerStyle.fontSize=typeSize+9;centerStyle.fontStyle=FontStyle.Bold;
            GUILayout.Label(leads.Count==0?"—":string.Join(" / ",leads.ToArray()),centerStyle);
            GUILayout.EndVertical();if(wide)GUILayout.EndHorizontal();
            GUILayout.Space(8);
            if(tideIndex>=0)GUILayout.Label(found[active].Label+"    "+found[active].Current+"  →  "+tideValue,wrap);
            GUILayout.BeginHorizontal();
            Button(Text("ui.refresh"),delegate {tideIndex=-1;Query();});
            Button(Text("desk.reset"),delegate {tideIndex=-1;});
            if(tideIndex>=0)Button(Text("desk.apply"),delegate{
                if(tideIndex<0)return;
                PrepareTide(found[tideIndex]);
            });
            GUILayout.EndHorizontal();return true;
        }
    }
}
