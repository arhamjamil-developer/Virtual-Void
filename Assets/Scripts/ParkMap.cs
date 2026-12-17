using UnityEngine;

// North is world +Z. One survey pixel represents 25 cm.
[DefaultExecutionOrder(12500)]
public sealed class ParkMap : MonoBehaviour
{
    const int W=440,H=720,N=192;
    const float Radius=28;
    readonly Color32[] survey=new Color32[W*H], disc=new Color32[N*N];
    readonly string[] names={"Main Park","Cafe","Apartment","Arm wrestling","Cycle race","Clue hunt","Capture the flag","Art studio","Fountain"};
    readonly Color32 sea=new Color32(67,163,186,255), lawn=new Color32(147,193,109,255);
    Font mapFont;
    Texture2D icons,atlas,mini;
    Vector3[] pins;
    Vector3 center;
    int selected;
    readonly Vector3[] route=new Vector3[7];
    int routeCount;
    static Vector2 Offset(int i)=>i switch {
        2=>new Vector2(23,-10),5=>new Vector2(-9,-6),6=>new Vector2(0,14),
        7=>new Vector2(-9,13),_=>Vector2.zero
    };
    void Add(Vector3 p){
        if(routeCount==0||Delta(route[routeCount-1],p).sqrMagnitude>.04f)route[routeCount++]=p;
    }
    // The timber spine intersects the arcade at (47,-14). Keep the final
    // approach outside the closed building shells, at the interaction point.
    void Path(Vector3 from,Vector3 to,int goal){
        routeCount=0;Add(from);
        
        if(goal>=0 && from.z>=-17 && from.z<55 && Mathf.Abs(from.x-47)<30){
            if(to.z<0){
                float turn=goal==4?-5:-14;
                if(from.z>turn+2){
                    Add(new Vector3(47,0,Mathf.Min(42,from.z)));
                    Add(new Vector3(47,0,turn));
                }
                if((goal==3||goal==7)&&from.z>-16)Add(new Vector3(48,0,-16.8f));
                if(goal==4&&from.z<-9){Add(new Vector3(47,0,-14));Add(new Vector3(47,0,-5));}
            }else if(from.z<0){
                if(from.z<-10)Add(new Vector3(47,0,-14));
                Add(new Vector3(47,0,goal==8?14:42));
            }
        }
        Add(to);
    }
    void Trail(Vector2 start,float scale,float limit){
        var first=route[0];
        for(int i=1;i<routeCount;i++){
            Vector2 a=Delta(route[i-1],first)*scale,b=Delta(route[i],first)*scale;
            int count=Mathf.Min(160,Mathf.CeilToInt((b-a).magnitude/7));
            for(int j=0;j<count;j++){
                var p=Vector2.Lerp(a,b,(float)j/count);
                if(p.magnitude>limit)continue;
                Fill(Square(start+p,5),new Color(.13f,.16f,.21f));
                Fill(Square(start+p,3),new Color(1,.86f,.16f));
            }
        }
    }
    bool expanded;
    GUIStyle label;
    ParkGames game;
    public void Setup(ParkGames owner,Vector3[] locations)
    {
        game=owner;
        mapFont=Resources.Load<Font>("VirtualVibes/Type/Kenney Future Narrow");
        icons=Resources.Load<Texture2D>("ParkMap/Icons");
        pins=new[]{owner.player.position,locations[0],locations[1],locations[3],locations[5],locations[6],locations[7],locations[10],GameObject.Find("Fountain")?.transform.position??new Vector3(71,0,14.63f)};
        selected=-1;
        for(int i=0;i<survey.Length;i++)survey[i]=sea;
        Terrain terrain=null;
        foreach(var tile in Terrain.activeTerrains){
            if(tile.transform.position.z>=0)terrain=tile;
            else Box(tile.transform.position+tile.terrainData.size*.5f,tile.terrainData.size.x,tile.terrainData.size.z,0,lawn);
        }
        if(terrain){
            var d=terrain.terrainData;
            int size=d.alphamapResolution;
            
            // Sample the terrain paint at the map resolution via the terrain basemap layers.
            var layers=d.terrainLayers;
            var colors=new Color[layers.Length];
            for(int i=0;i<layers.Length;i++){
                var layer=layers[i];
                var tex=layer?layer.diffuseTexture:null;
                colors[i]=lawn;
                if(!tex)continue;
                var rt=RenderTexture.GetTemporary(1,1);
                var old=RenderTexture.active;
                Graphics.Blit(tex,rt);
                RenderTexture.active=rt;
                var sample=new Texture2D(1,1);
                sample.ReadPixels(new Rect(0,0,1,1),0,0);
                var c=sample.GetPixel(0,0);
                colors[i]=c.g>c.r?Color.Lerp(lawn,c,.27f):Color.Lerp(new Color(.88f,.77f,.55f),c,.26f);
                Destroy(sample);
                RenderTexture.active=old;
                RenderTexture.ReleaseTemporary(rt);
            }
            for(int y=0;y<400;y+=16){
                int first=y*size/400;
                var a=d.GetAlphamaps(0,first,size,Mathf.Min(size-first,16*size/400+2));
                for(int j=y;j<y+16;j++)for(int x=0;x<400;x++){
                    Color c=Color.black;
                    for(int k=0;k<colors.Length;k++)c+=colors[k]*a[j*size/400-first,x*size/400,k];
                    survey[(j+300)*W+x+20]=colors.Length>0?(Color32)c:lawn;
                }
            }
            foreach(var t in d.treeInstances){
                var p=terrain.transform.position+Vector3.Scale(t.position,d.size);
                Tree(p);
            }
        }
        foreach(Transform t in transform)if(t.name=="Meadow"&&t.gameObject.activeSelf)Tile(t,lawn);
        foreach(Transform t in transform)if(t.gameObject.activeSelf&&(t.name.Contains("Conifer")||t.name.Contains("Bush_B")))Tree(t.position);
        foreach(Transform t in transform)if(t.name=="Circuit")Tile(t,new Color32(62,78,91,255));
        foreach(Transform t in transform){
            switch(t.name){
                case "Lane":Tile(t,Color.white);break;
                case "Pier":case "Walk":case "Arcade":Tile(t,new Color32(249,199,124,255));break;
                case "Inlay":Tile(t,new Color32(169,106,61,255));break;
                case "Awning":case "Canopy":Tile(t,new Color32(25,118,119,255));break;
            }
        }
        foreach(string n in new[]{"Stage","Cafe","Aparments","Fountain"}){
            var root=n=="Stage"||n=="Fountain"?GameObject.Find(n)?.transform:transform.Find(n);
            if(!root)continue;
            var rs=root.GetComponentsInChildren<MeshRenderer>();
            if(rs.Length==0)continue;
            var b=rs[0].bounds;
            foreach(var r in rs)b.Encapsulate(r.bounds);
            Box(b.center,b.size.x,b.size.z,0,new Color32(99,76,65,255));
            Box(b.center,b.size.x-.65f,b.size.z-.65f,0,n=="Fountain"?sea:new Color32(215,125,88,255));
        }
        atlas=new Texture2D(W,H,TextureFormat.RGBA32,false);
        atlas.SetPixels32(survey);atlas.Apply(false,true);
        mini=new Texture2D(N,N,TextureFormat.RGBA32,false);
        center=Vector3.one*999;
    }
    void Tree(Vector3 p){
        Box(p,1.45f,1.45f,45,new Color32(51,124,79,255));
        Box(p+Vector3.forward*.25f,1,1,45,new Color32(83,156,86,255));
    }
    void Tile(Transform t,Color32 c)=>Box(t.position,10*t.lossyScale.x,10*t.lossyScale.z,t.eulerAngles.y,c);
    void Box(Vector3 p,float w,float h,float yaw,Color32 c){
        float a=yaw*Mathf.Deg2Rad,s=Mathf.Sin(a),co=Mathf.Cos(a);
        float cx=(p.x+5)*4,cy=(p.z+75)*4;
        int dx=Mathf.CeilToInt(2*(Mathf.Abs(w*co)+Mathf.Abs(h*s)))+1;
        int dy=Mathf.CeilToInt(2*(Mathf.Abs(w*s)+Mathf.Abs(h*co)))+1;
        for(int y=Mathf.Max(0,(int)cy-dy);y<=Mathf.Min(H-1,(int)cy+dy);y++)
        for(int x=Mathf.Max(0,(int)cx-dx);x<=Mathf.Min(W-1,(int)cx+dx);x++){
            float u=x+.5f-cx,v=y+.5f-cy;
            if(Mathf.Abs(co*u-s*v)<=Mathf.Max(.55f,2*w)&&Mathf.Abs(s*u+co*v)<=Mathf.Max(.55f,2*h))survey[y*W+x]=c;
        }
    }
    void Update(){
        if(!game)return;
        expanded=game.ShowMap&&Input.GetKey(KeyCode.Tab);
        game.MissionMapOpen=expanded;
        if(expanded&&!game.Searching&&!game.Gathering)for(int i=0;i<=9;i++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha0+i)))selected=i-1;
        if(!game.ShowMap||expanded)return;
        Vector3 p=game.MapActor.position;
        if((p-center).sqrMagnitude<.04f)return;
        center=p;
        for(int y=0;y<N;y++)for(int x=0;x<N;x++){
            int u=x-N/2,v=y-N/2;
            
            int i=Mathf.FloorToInt((p.x+5+u*2*Radius/N)*4),j=Mathf.FloorToInt((p.z+75+v*2*Radius/N)*4);
            disc[y*N+x]=(uint)i<W&&(uint)j<H?survey[j*W+i]:sea;
        }
        mini.SetPixels32(disc);mini.Apply(false);
    }
    static Rect Square(Vector2 p,float size)=>new Rect(p.x-size/2,p.y-size/2,size,size);
    static Vector2 Delta(Vector3 a,Vector3 b)=>new Vector2(a.x-b.x,b.z-a.z);
    void Badge(int i,Vector2 p,float size){
        GUI.DrawTextureWithTexCoords(Square(p,size),icons,new Rect((22+403*(i%3))/1254f,1-(419+403*(i/3))/1254f,397/1254f,397/1254f));
    }
    static void Fill(Rect r,Color c){GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=Color.white;}
    void Arrow(Vector2 p,float yaw){
        var old=GUI.matrix;
        // Compose rotation in local map coordinates before applying the display scale.
        GUI.matrix=old*Matrix4x4.TRS(new Vector3(p.x,p.y,0),Quaternion.Euler(0,0,yaw),Vector3.one);
        p=Vector2.zero;
        Fill(new Rect(-2,-17,4,5),new Color(1,.72f,.1f));
        for(int i=0;i<2;i++)for(int j=0;j<16;j++){
            float w=1+j*.47f+(i==0?2:0);
            Fill(new Rect(p.x-w,p.y-10+j-(i==0?2:0),2*w,i==0?5:1.1f),i==0?new Color(.04f,.11f,.2f):Color.white);
        }
        GUI.matrix=old;
    }
    void PartnerDot(Vector2 point){
        Fill(Square(point,15),new Color(.05f,.08f,.17f));
        Fill(Square(point,11),new Color(1,.36f,.89f));
    }
    void PeopleAndClues(Vector2 at,Vector3 origin,float unit,bool big){
        Vector2 Point(Vector3 p)=>at+Delta(p,origin)*unit;
        for(int i=0;i<5;i++){
            var q=Point(game.Runner(i));
            if(big?Mathf.Abs(q.x-at.x)>390||Mathf.Abs(q.y-at.y)>230:(q-at).magnitude>74)continue;
            Fill(Square(q,big?16:8),Color.black);
            Fill(Square(q,big?12:6),i<2?Color.cyan:new Color(1,.27f,.18f));
        }
        for(int i=0;i<game.HuntCount;i++){
            var p=game.Parcel(i);if(!p.HasValue)continue;
            var q=Point(p.Value);
            if(!big&&(q-at).magnitude>76)continue;
            Fill(Square(q,big?26:9),new Color(.1f,.12f,.21f));
            if(big)GUI.Label(Square(q,27),(i+1).ToString(),label);
            else Fill(Square(q,6),new Color(1,.78f,.08f));
        }
    }
    void OnGUI(){
        if(!game||!mini||!game.ShowMap||Event.current.type!=EventType.Repaint)return;
        GUI.depth=-90;
        label??=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,font=mapFont,fontStyle=FontStyle.Normal,normal={textColor=Color.white}};
        float scale=Mathf.Min(Screen.height/800f,Screen.width/1000f);
        var prior=GUI.matrix;
        GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
        float height=Screen.height/scale,width=Screen.width/scale;
        var actor=game.MapActor;
        var origin=actor.position;
        int pick=game.MapGoal.HasValue?-1:selected;
        var target=game.MapGoal??(pick>=0?pins[pick]:origin);
        string title=game.Searching?"Clue":game.Gathering?"Rally":game.MapGoal.HasValue?"Objective":pick>=0?names[pick]:"";
        if(game.InRoom&&!expanded){target=origin;title=game.RoomLabel;pick=-1;}
        var d=Delta(target,origin);
        Path(origin,target,pick);
        float distance=0;
        for(int i=1;i<routeCount;i++)distance+=Delta(route[i-1],route[i]).magnitude;
        label.fontSize=15;
        Color navy=new Color(.055f,.11f,.18f,.96f),gold=new Color(.17f,.96f,.78f);
        if(expanded&&game.Searching){
            var mid=new Vector2(width/2,height/2);
            Fill(new Rect(0,0,width,height),navy);
            var dst=new Rect(mid.x-400,mid.y-240,800,480);
            GUI.DrawTextureWithTexCoords(dst,atlas,new Rect(39f/110,34f/180,40f/110,24f/180));
            var fieldCenter=new Vector3(54,0,-29);
            PeopleAndClues(mid,fieldCenter,20,true);
            var playerPoint=mid+Delta(origin,fieldCenter)*20;
            playerPoint.x=Mathf.Clamp(playerPoint.x,dst.x+16,dst.xMax-16);
            playerPoint.y=Mathf.Clamp(playerPoint.y,dst.y+16,dst.yMax-16);
            Arrow(playerPoint,actor.eulerAngles.y);
            label.fontSize=23;
            GUI.Label(new Rect(mid.x-400,mid.y-312,800,50),"SOUTH LAWN    /    "+game.HuntStats,label);
            label.fontSize=15;
            GUI.Label(new Rect(mid.x-400,mid.y+260,800,45),"White arrow   You       Cyan   Allies       Red   Rivals       Numbers   Clues",label);
        }else if(expanded){
            Fill(new Rect(0,0,width,height),new Color(0,.04f,.1f,.78f));
            var p=new Vector2(width/2-375,height/2-H/2);
            Fill(new Rect(p.x-6,p.y-6,762,H+12),gold);
            Fill(new Rect(p.x-3,p.y-3,756,H+6),navy);
            GUI.DrawTexture(new Rect(p.x,p.y,W,H),atlas);
            Vector2 Plot(Vector3 v)=>p+new Vector2((v.x+5)*4,(105-v.z)*4);
            if(new Rect(p.x,p.y,W,H).Contains(Plot(origin)))Trail(Plot(origin),4,900);
            label.fontSize=23;GUI.Label(new Rect(p.x+440,p.y+14,306,50),"MAIN PARK",label);
            label.fontSize=16;
            for(int i=0;i<9;i++){
                float y=p.y+84+i*53;
                if(i==pick)Fill(new Rect(p.x+450,y-2,290,47),new Color(.12f,.39f,.4f));
                Badge(i,new Vector2(p.x+477,y+21),38);
                label.alignment=TextAnchor.MiddleLeft;
                GUI.Label(new Rect(p.x+510,y,235,42),(i+1)+"   "+names[i],label);
                label.alignment=TextAnchor.MiddleCenter;
                var pos=Plot(pins[i]);
                var shift=Offset(i);
                if(shift!=Vector2.zero){
                    for(int j=0;j<10;j++)Fill(Square(pos+shift*j/10f,2),navy);
                    Fill(Square(pos,4),gold);pos+=shift;
                }
                if(i==pick)Fill(Square(pos,27),gold);
                Badge(i,pos,22);
            }
            GUI.Label(new Rect(p.x+440,p.y+565,310,60),"1 - 9   Track      0   Clear\nRelease TAB to return",label);
            GUI.Label(new Rect(p.x+8,p.y+5,40,30),"N",label);
            if(game.Gathering&&game.HuntGoal.HasValue){var rally=Plot(game.HuntGoal.Value);Fill(Square(rally,14),gold);GUI.Label(new Rect(rally.x-60,rally.y+12,120,30),"RALLY",label);}
            if(game.PartnerPosition is Vector3 partner){
                PartnerDot(Plot(partner));
                GUI.Label(new Rect(p.x+440,p.y+610,310,38),"Pink   /   Other player",label);
            }
            var playerPoint=Plot(origin);
            playerPoint.x=Mathf.Clamp(playerPoint.x,p.x+18,p.x+W-18);
            playerPoint.y=Mathf.Clamp(playerPoint.y,p.y+18,p.y+H-18);
            Arrow(playerPoint,actor.eulerAngles.y);
            GUI.Label(new Rect(p.x+440,p.y+649,310,36),"White arrow   /   You",label);
        }else{
            var c=new Vector2(116,height-148);
            Fill(Square(c,208),navy);
            Fill(new Rect(12,c.y-104,208,3),new Color(.17f,.96f,.78f));
            GUI.DrawTexture(Square(c,194),mini);
            float unit=97/Radius;
            Trail(c,unit,77);
            if(game.Searching||game.Gathering)PeopleAndClues(c,origin,unit,false);
            if(!game.Searching)for(int i=0;i<9;i++){
                var off=Delta(pins[i],origin)*unit;
                if(off.magnitude<74&&i!=pick&&off.magnitude>10)Badge(i,c+off+Offset(i)*.46f,16);
            }
            if(title.Length>0&&d.magnitude>3&&!game.Searching){
                var off=Vector2.ClampMagnitude(d*unit,74);
                if(pick>=0)Badge(pick,c+off,24);else Fill(Square(c+off,11),gold);
            }
            if(game.PartnerPosition is Vector3 partner)
                PartnerDot(c+Vector2.ClampMagnitude(Delta(partner,origin)*unit,78));
            Arrow(c,actor.eulerAngles.y);
            Fill(new Rect(12,height-51,208,34),navy);
            GUI.Label(new Rect(13,height-49,206,34),game.InRoom?title+"   /   B to exit":title.Length>0?title+"   "+Mathf.RoundToInt(distance)+" m":"TAB   Park map",label);
            Fill(new Rect(12,c.y-130,99,26),navy);
            GUI.Label(new Rect(12,c.y-130,99,26),"N    /    TAB",label);
        }
        GUI.matrix=prior;
    }
    void OnDestroy(){if(atlas)Destroy(atlas);if(mini)Destroy(mini);}
}
