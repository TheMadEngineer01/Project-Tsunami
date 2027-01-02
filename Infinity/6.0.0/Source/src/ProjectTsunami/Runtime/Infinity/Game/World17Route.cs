// SPDX-License-Identifier: MPL-2.0
using System;
using Game.Character;
using InXile;
using UnityEngine;

namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        // A preview holds no movement authority. The order is consumed once after
        // closing the overlay, through the same selection and path gates as map clicks.
        internal sealed class Route17
        {
            internal bool ToMarker;
            internal Vector3[] Start, Path;
            internal Vector3 End, Right, Up;
            internal PartyMemberAI[] Selection;
            internal string Stamp;
            internal int Queued;
        }
        private static Route17 queued17;
        internal static string Marker17()
        {
            return exMarker.HasValue ? "Marker · "+exMarker.Value.ToString("F1") : "No marker in this area";
        }
        internal static string Pace17()
        {
            return "Gait · "+(ex.Gait==1?"Walk":ex.Gait==2?"Run":"Game default")+
                "    Walk "+ex.Walk+"%    Run "+ex.Run+"%    Imperceptible "+ex.Hidden+"%"+
                "\nGait and speeds reset on area change. Camera smoothing and bindings persist.";
        }
        private static string Sample17(string name,int value,int percent)
        {
            return name+" "+value+" → "+ExplorationPolicy.Scale(value,percent,int.MaxValue,false)+" ("+percent+"%)";
        }
        internal static string Economy17()
        {
            return "Sample before → after · subject to available capacity\n"+
                Sample17("Rest points",10,ex.Rest)+"    "+Sample17("Sale",50,ex.Sales)+"    "+
                Sample17("Purchase",50,ex.Buys)+"    "+Sample17("Scripted shins",50,ex.Shins);
        }
        internal static Route17 Plot17(bool marker, int horizontal, int vertical)
        {
            try
            {
                if (!ExClear() || CombatInProgress() || exPending!=null || exHeld ||
                    (marker && !exMarker.HasValue) || Camera.main==null) return null;
                var selected=ExSelection();
                string stamp=DirectoryStamp();
                if (selected==null || String.IsNullOrEmpty(stamp)) return null;
                Vector3 right=Camera.main.transform.right;
                right.y=0;
                if (right.sqrMagnitude<.1f) return null;
                right.Normalize();
                Vector3 up=Vector3.Cross(right,Vector3.up);
                var from=selected[0].transform.position;
                var cursor=marker?exMarker.Value:from+right*horizontal+up*vertical;
                var route=new Route17 {ToMarker=marker,Selection=selected,Stamp=stamp,Right=right,Up=up,
                    Start=new Vector3[selected.Length]};
                for (int i=0;i<selected.Length;i++)
                {
                    if (selected[i].IsMoving) return null;
                    route.Start[i]=selected[i].transform.position;
                    Vector3 goal;
                    if (!ExRoute(selected[i],route.Start[i]+(cursor-from),false,out goal,true,
                        delegate(Vector3[] corners) { if(i==0) route.Path=corners; })) return null;
                    if (i==0) route.End=goal;
                }
                return route.Path==null?null:route;
            }
            catch (Exception) { return null; }
        }

        private static bool Current17(Route17 route, bool clear, int age)
        {
            if (route==null || !ExClear() || CombatInProgress() || exPending!=null || exHeld ||
                !World17Policy.FreshRoute(age, route.Stamp,DirectoryStamp(),ExSameSelection(route.Selection,ExSelection()),
                    !route.ToMarker || exMarker.HasValue && Vector3.Distance(exMarker.Value,route.End)<.61f,clear)) return false;
            for(int i=0;i<route.Selection.Length;i++)
                if(route.Selection[i].IsMoving || Vector3.Distance(route.Selection[i].transform.position,route.Start[i])>.05f) return false;
            return true;
        }
        internal static bool Queue17(Route17 route)
        {
            try
            {
                if (queued17!=null || !Current17(route,exFocused,0)) return false;
                route.Queued=Time.frameCount;
                queued17=route;
                return true;
            }
            catch (Exception) { return false; }
        }
        private static bool Tick17()
        {
            Route17 route=queued17;
            if (route==null) return false;
            int age=Time.frameCount-route.Queued;
            if (!exFocused || Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1) || age<0 || age>=30)
            {
                queued17=null;
                return false;
            }
            if (exOpen || age==0) return false;
            queued17=null;
            if (!Current17(route,ExMovementClear(false,true),age) || !ExOrder(route.Selection,route.End,false,true)) exRejectedMoves++;
            return true;
        }
    }

    internal sealed partial class UnifiedPanel
    {
        private NativeToolkit.Route17 route17;
        private bool targeting17;
        private int east17,north17;

        private void Point17(int dx,int dy)
        {
            east17=Mathf.Clamp(east17+dx,-30,30);
            north17=Mathf.Clamp(north17+dy,-30,30);
            route17=NativeToolkit.Plot17(false,east17,north17);
            targeting17=true;
            ResetCursor();
        }
        private void ClearRoute17()
        {
            route17=null; targeting17=false; east17=north17=0;
        }
        private void RouteMap17(NativeToolkit.Route17 route)
        {
            var rect=GUILayoutUtility.GetRect(120,130,GUILayout.ExpandWidth(true));
            if (Event.current.type!=EventType.Repaint || rect.width<120 || rect.height<100) return;
            Block(rect,new Color(.04f,.08f,.1f));
            var points=new Vector2[route.Path.Length];
            float radius=1;
            for (int i=0;i<points.Length;i++)
            {
                Vector3 offset=route.Path[i]-route.Start[0];
                points[i]=new Vector2(Vector3.Dot(offset,route.Right),-Vector3.Dot(offset,route.Up));
                radius=Math.Max(radius,points[i].magnitude);
            }
            float scale=(Math.Min(rect.width,rect.height)*.5f-8f)/radius;
            for (int i=0;i<points.Length;i++)
            {
                points[i]=rect.center+points[i]*scale;
                if (i==0) continue;
                int dots=Mathf.CeilToInt(Vector2.Distance(points[i-1],points[i])/4);
                for(int j=1;j<dots;j++)
                {
                    Vector2 p=Vector2.Lerp(points[i-1],points[i],j/(float)dots);
                    Block(new Rect(p.x-1,p.y-1,3,3),Ivory);
                }
            }
            Vector2 end=points[points.Length-1];
            Block(new Rect(rect.center.x-4,rect.center.y-4,8,8),Jade);
            Block(new Rect(end.x-5,end.y-5,10,10),Foil);
        }
        private void ShowRoute17(bool marker)
        {
            if (marker) GUILayout.Label(NativeToolkit.Marker17()+" · expires on area change.",wrap);
            if (!targeting17)
            {
                if (marker) Button("Preview walk back to marker",delegate { targeting17=true;route17=NativeToolkit.Plot17(true,0,0);ResetCursor(); });
                else Button("Plan a walk on the local map",delegate { Point17(0,2); });
                return;
            }
            if (!marker)
            {
                GUILayout.Label("Camera-relative target · right "+east17+" m · up "+north17+" m",wrap);
                GUILayout.BeginHorizontal();
                Button("Left 2 m",delegate {Point17(-2,0);});
                Button("Right 2 m",delegate {Point17(2,0);});
                Button("Up 2 m",delegate {Point17(0,2);});
                Button("Down 2 m",delegate {Point17(0,-2);});
                GUILayout.EndHorizontal();
            }
            if (route17==null) GUILayout.Label("No safe path. Check selection, visible terrain, range, transitions and traps.",wrap);
            else
            {
                RouteMap17(route17);
                GUILayout.Label("Lead path from center to gold · "+route17.Selection.Length+" selected · "+route17.End.ToString("F1")+
                    ". Unpause and close game windows first. A blocked formation or changed selection cancels the order.",wrap);
            }
            Button("Cancel route",delegate {ClearRoute17();ResetCursor();});
            if (route17!=null) Button("Close Toolkit and walk",delegate {
                bool ok=NativeToolkit.Queue17(route17);
                ClearRoute17();
                if (ok) Close(); else message="Route changed. Choose a new destination.";
            });
        }
    }
}
