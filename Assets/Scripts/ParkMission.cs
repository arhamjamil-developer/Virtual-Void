using UnityEngine;
using System.Collections.Generic;

public partial class ParkGames
{
    enum HuntPhase { Brief, Rally, Intro, Search, Result }
    HuntPhase huntPhase;
    const string HuntKey="VV.ClueHunt.EasyWin";
    readonly string[] levels={"EASY","MEDIUM","HARD"};
    readonly int[] seconds={90,70,55};
    readonly Vector3 rally=new Vector3(56,.05f,-24.7f);
    readonly Vector3[] field={
        new(54,0,-27),new(49,0,-25),new(45,0,-29),new(50,0,-33),
        new(56,0,-31),new(62,0,-33),new(63,0,-27),new(44,0,-34),
        new(59,0,-28),new(52,0,-35),new(64,0,-30)};
    readonly Transform[] team=new Transform[5];
    readonly Transform[] cases=new Transform[11];
    readonly Vector3[] assembly=new Vector3[5];
    readonly int[] assignments={-1,-1,-1};
    readonly float[] waits=new float[3];
    readonly List<Vector3> trail=new();
    int level,ours,theirs,nearest,objectiveCount;
    float huntTime,cinema,lastClaim,oldLens;
    bool won,newUnlock,locked;
    string claim="",endReason="";
    CursorLockMode priorLock;
    bool priorVisible;
    int Goal=>objectiveCount/2+1;
    bool Unlocked=>PlayerPrefs.GetInt(HuntKey,0)==1;
    public bool Searching=>mode==Mode.Hunt&&huntPhase==HuntPhase.Search;
    public bool Gathering=>mode==Mode.Hunt&&huntPhase==HuntPhase.Rally;
    public bool HideHuntMap=>mode==Mode.Hunt&&!Searching&&!Gathering;
    public Vector3? HuntGoal=>Gathering?rally:Searching&&nearest>=0?field[nearest]:null;
    public int HuntCount=>objectiveCount;
    public Vector3? Parcel(int i)=>Searching&&i<objectiveCount&&cases[i].gameObject.activeSelf?field[i]:null;
    public Vector3 Runner(int i)=>team[i].position;
    public string HuntStats=>levels[level]+"     "+ours+"  -  "+theirs+"     "+Mathf.CeilToInt(seconds[level]-huntTime)+" s";

    // Reuse the promenade's existing plane mesh and project materials.
    Transform Sheet(Transform parent,string source,Vector3 local,float width,float depth,float pitch=0,float yaw=0){
        var template=transform.Find(source);
        var obj=new GameObject(source+" detail",typeof(MeshFilter),typeof(MeshRenderer));
        obj.GetComponent<MeshFilter>().sharedMesh=template.GetComponent<MeshFilter>().sharedMesh;
        obj.GetComponent<MeshRenderer>().sharedMaterial=template.GetComponent<MeshRenderer>().sharedMaterial;
        var t=obj.transform;t.SetParent(parent,false);t.localPosition=local;
        t.localEulerAngles=V(pitch,yaw,0);t.localScale=V(width*.1f,1,depth*.1f);
        return t;
    }
    void Studio(){
        var shell=new GameObject("Cafe | Games studio").transform;
        shell.SetParent(transform);shell.position=V(48,.035f,-19.3f);
        Sheet(shell,"Walk",Vector3.zero,11.8f,6.35f);
        Sheet(shell,"Felt",V(0,3.2f,0),11.9f,6.4f,180);
        foreach(int s in new[]{-1,1}){
            var wall=Sheet(shell,"Club wall",V(3.6f*s,1.6f,3.17f),4.7f,3.2f,90);
            wall.gameObject.AddComponent<BoxCollider>().size=V(10,.08f,10);
            Sheet(shell,"Lane",V(3.6f*s,1.74f,3.23f),3.84f,1.78f,90);
            Sheet(shell,"Felt",V(3.6f*s,1.74f,3.25f),3.67f,1.61f,90);
            Sheet(shell,"Lane",V(3.6f*s,1.74f,3.27f),.09f,1.65f,90);
            var side=Sheet(shell,"Felt",V(5.89f*s,1.6f,2.44f),1.54f,3.2f,90,90*s);
            side.gameObject.AddComponent<BoxCollider>().size=V(10,.08f,10);
            Sheet(shell,"Inlay",V(1.26f*s,1.4f,3.25f),.13f,2.8f,90);
        }
        Sheet(shell,"Felt",V(0,3,3.2f),12,.48f,90);
        Sheet(shell,"Inlay",V(0,2.76f,3.24f),12,.07f,90);
        Sheet(shell,"Lane",V(-5.78f,1.5f,1.65f),1.7f,1.25f,90,90);
        Sheet(shell,"Felt",V(-5.75f,1.5f,1.65f),1.52f,1.08f,90,90);
        Sheet(shell,"Inlay",V(-5.72f,1.68f,1.73f),.58f,.55f,90,90);
        Sheet(shell,"Lane",V(-5.70f,1.28f,1.65f),1.48f,.08f,90,90);
    }
    void PrepareHunt(){
        Studio();
        for(int i=0;i<5;i++){
            var p=spots[6]+V(i<2?-1.5f:1.6f,.05f,(i<2?i-.5f:i-3)*1.28f);
            assembly[i]=p;
            team[i]=Person(i%people.Length,p,i<2?90:-90,false);
            team[i].name=i<2?"Aqua teammate":"Coral rival";
            MoveRunner(i,p,0);
        }
        for(int i=0;i<field.Length;i++){
            var p=field[i];
            // Limit floor probes to the clear lawn between the club and the inner track.
            if(Physics.Raycast(p+Vector3.up*1.5f,Vector3.down,out var hit,2,~0,QueryTriggerInteraction.Ignore))
                p.y=hit.point.y;
            field[i]=p;
            var item=cases[i]=new GameObject("Clue parcel "+(i+1)).transform;
            item.SetParent(transform);item.position=p;
            for(int j=0;j<4;j++){
                var rot=Quaternion.Euler(0,90*j,0);
                Sheet(item,"Felt",rot*V(0,.26f,.32f),.64f,.52f,90,j*90);
                Sheet(item,"Inlay",rot*V(0,.26f,.326f),.125f,.52f,90,j*90);
            }
            Sheet(item,"Inlay",V(0,.525f,0),.69f,.69f);
            Sheet(item,"Lane",V(0,.53f,0),.13f,.69f);
            Sheet(item,"Lane",V(0,.54f,0),.69f,.13f);
            item.gameObject.SetActive(false);
        }
    }
    void MoveRunner(int n,Vector3 target,float distance){
        var r=team[n];target.y=.05f;
        var v=target-r.position;
        bool walk=v.sqrMagnitude>.05f&&distance>0;
        if(walk){
            r.rotation=Quaternion.RotateTowards(r.rotation,Quaternion.LookRotation(v),540*Time.deltaTime);
            r.position=Vector3.MoveTowards(r.position,target,distance);
        }
        RunnerPose(r,walk,n);
    }
    void RunnerPose(Transform r,bool walk,int n){
        for(int k=0;k<2;k++){
            string s=sides[k];float sign=2*k-1;
            float swing=walk?sign*.22f*Mathf.Sin(Time.time*10+n):0;
            void Point(string a,string b,Vector3 p)=>Aim(Bone(r,s+a),Bone(r,s+b),r.TransformPoint(p));
            Point("UpperLeg","LowerLeg",V(sign*.11f,.48f,swing));
            Point("LowerLeg","Foot",V(sign*.11f,.07f,swing*.9f));
            Point("UpperArm","LowerArm",V(sign*.26f,.92f,-swing));
            Point("LowerArm","Palm",V(sign*.28f,.65f,.1f-swing));
        }
    }
    Vector3 heldPosition;
    // Invector's input lock does not clear the last stick direction or sprint velocity.
    void StopHuntMovement(){
        if(input && input.cc && body && !body.isKinematic){
            input.cc.isSprinting=false;
            input.cc.StopCharacter();
        }
    }
    void HoldHuntPosition(){
        if(!locked)return;
        StopHuntMovement();
        if((player.position-heldPosition).sqrMagnitude>.0001f)Warp(heldPosition);
    }
    void KeepOnLawn(){
        // Bound the field only during active play, leaving room past every parcel.
        Vector3 p=player.position;
        Vector3 inside=V(Mathf.Clamp(p.x,41f,67f),p.y,Mathf.Clamp(p.z,-37f,-23f));
        if(inside==p)return;
        Warp(inside);
    }
    void Control(bool hold){
        if(locked==hold)return;
        StopHuntMovement();
        heldPosition=player.position;
        locked=hold;
        if(input){input.SetLockAllInput(hold);input.SetLockCameraInput(hold);}
        Cursor.visible=hold||priorVisible;Cursor.lockState=hold?CursorLockMode.None:priorLock;
    }
    void BriefHunt(){
        PauseCompanions();
        priorLock=Cursor.lockState;priorVisible=Cursor.visible;
        huntPhase=HuntPhase.Brief;level=0;Control(true);
    }
    void SelectHunt(int id){
        if(huntPhase!=HuntPhase.Brief||id<0||id>2||id>0&&!Unlocked)return;
        level=id;objectiveCount=7+2*id;
        ours=theirs=0;huntTime=cinema=0;nearest=-1;lastClaim=-10;newUnlock=false;
        for(int i=0;i<3;i++){assignments[i]=-1;waits[i]=4-id+i*(2.9f-.55f*id);}
        trail.Clear();trail.Add(player.position);
        huntPhase=HuntPhase.Rally;Control(false);Chime(1.2f);
        FaceRoom(180);
    }
    Vector3 Lineup(int i)=>rally+V(i<2?(i==0?-1.3f:1.3f):4.6f+(i-3)*1.28f,0,0);
    public bool MissionMapOpen {get; set;}
    void Follow(float dt){
        if((trail[trail.Count-1]-player.position).sqrMagnitude>.16f){
            trail.Add(player.position);if(trail.Count>25)trail.RemoveAt(0);
        }
        for(int i=0;i<2;i++){
            var dest=trail[Mathf.Max(0,trail.Count-5-2*i)];
            var side=Vector3.ProjectOnPlane(cam.transform.right,Vector3.up).normalized*(i==0?-1:1);
            if(Searching){
                dest+=side*1.3f;
                dest.x=Mathf.Clamp(dest.x,42,65);
                dest.z=Mathf.Clamp(dest.z,-35.5f,-23.3f);
            }else dest+=Vector3.right*(i==0?-.69f:.69f);
            MoveRunner(i,dest,dt*Mathf.Clamp(Vector3.Distance(dest,team[i].position)*3,3,8));
        }
    }
    void HuntStep(float dt){
        if(Input.GetKeyDown(KeyCode.Escape)){Finish("Mission closed");return;}
        if(huntPhase==HuntPhase.Brief){
            for(int i=0;i<3;i++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i)))SelectHunt(i);
            return;
        }
        if(huntPhase==HuntPhase.Result){
            if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.E))Finish("Clue hunt complete");
            return;
        }
        if(huntPhase==HuntPhase.Rally){
            Follow(dt);
            for(int i=2;i<5;i++)MoveRunner(i,Lineup(i),dt*3.5f);
            if(Vector3.Distance(player.position,rally)<1.5f){
                Warp(rally);FaceRoom(180);Control(true);oldLens=cam.fieldOfView;
                huntPhase=HuntPhase.Intro;cinema=0;
            }
            return;
        }
        if(huntPhase==HuntPhase.Intro){
            cinema+=dt;
            bool ready=true;
            for(int i=0;i<5;i++){
                MoveRunner(i,Lineup(i),dt*5.5f);
                if(Vector3.Distance(team[i].position,Lineup(i))>.25f)ready=false;
                else team[i].rotation=Quaternion.Euler(0,180,0);
            }
            if(ready&&(cinema>=5||Input.GetKeyDown(KeyCode.Space))){
                RestoreHuntCamera();Control(false);huntPhase=HuntPhase.Search;
                for(int i=0;i<objectiveCount;i++)cases[i].gameObject.SetActive(true);
                trail.Clear();trail.Add(player.position);NearestClue();Chime(1.8f);
            }
            return;
        }
        KeepOnLawn();
        huntTime=Mathf.Min(seconds[level],huntTime+dt);
        if(huntTime>=seconds[level]){EndHunt("Time up");return;}
        Follow(dt);NearestClue();
        if(Input.GetKeyDown(KeyCode.E))Collect();
        if(!Searching)return;
        for(int i=0;i<3&&Searching;i++){
            if(waits[i]>huntTime){MoveRunner(i+2,team[i+2].position,0);continue;}
            int id=assignments[i];
            if(id<0||!Parcel(id).HasValue){
                id=-1;float best=float.MaxValue;
                for(int j=0;j<objectiveCount;j++){
                    if(!Parcel(j).HasValue||System.Array.IndexOf(assignments,j)>=0)continue;
                    float d=Vector3.Distance(team[i+2].position,field[j]);
                    if(d<best){best=d;id=j;}
                }
                assignments[i]=id;
            }
            if(id<0)continue;
            MoveRunner(i+2,field[id],dt*(1.15f+.55f*level));
            if(Vector3.Distance(team[i+2].position,field[id])<.72f){
                assignments[i]=-1;waits[i]=huntTime+7-2*level;
                Claim(id,false);
            }
        }
    }
    void NearestClue(){
        nearest=-1;float best=float.MaxValue;
        for(int i=0;i<objectiveCount;i++)if(Parcel(i).HasValue){
            float d=(player.position-field[i]).sqrMagnitude;
            if(d<best){best=d;nearest=i;}
        }
    }
    bool CanTake=>nearest>=0&&Vector3.Distance(player.position,field[nearest])<=1.85f;
    void Collect(){if(Searching&&CanTake)Claim(nearest,true);}
    void Claim(int id,bool own){
        if(!Parcel(id).HasValue)return;
        Burst(field[id]+Vector3.up*.53f);
        cases[id].gameObject.SetActive(false);
        if(own)ours++;else theirs++;
        claim=own?"AQUA   +1":"CORAL   +1";lastClaim=huntTime;
        Chime(own?1.7f:.7f);NearestClue();
        if(ours>=Goal||theirs>=Goal)EndHunt("Majority collected");
    }
    void EndHunt(string reason){
        won=ours>theirs;if(won)Burst(player.position+Vector3.up,true);endReason=reason;
        if(won&&level==0&&!Unlocked){PlayerPrefs.SetInt(HuntKey,1);PlayerPrefs.Save();newUnlock=true;}
        huntPhase=HuntPhase.Result;Control(true);
        foreach(var item in cases)item.gameObject.SetActive(false);
    }
    void RestoreHuntCamera(){
        cam.fieldOfView=oldLens;cam.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
    }
    void CloseHunt(){
        if(link==null)ResumeCompanions();
        if(huntPhase==HuntPhase.Intro)RestoreHuntCamera();
        Control(false);MissionMapOpen=false;station=-1;
        foreach(var item in cases)item.gameObject.SetActive(false);
        for(int i=0;i<5;i++){
            team[i].gameObject.SetActive(true);team[i].position=assembly[i];team[i].rotation=Quaternion.Euler(0,i<2?90:-90,0);
            MoveRunner(i,assembly[i],0);
        }
    }
    void HuntCamera(){
        HoldHuntPosition();
        if(locked){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
        if(Searching||Gathering){
            for(int i=0;i<5;i++){
                var view=cam.WorldToViewportPoint(team[i].position+Vector3.up);
                bool crowded=view.z<1.45f||Vector3.Distance(player.position,team[i].position)<1.1f||
                    (view.z<Vector3.Distance(cam.transform.position,player.position)-.35f&&Mathf.Abs(view.x-.5f)<.155f);
                if(team[i].gameObject.activeSelf==crowded)team[i].gameObject.SetActive(!crowded);
            }
        }else for(int i=0;i<5;i++)if(!team[i].gameObject.activeSelf)team[i].gameObject.SetActive(true);
        if(huntPhase!=HuntPhase.Intro)return;
        float t=Mathf.SmoothStep(0,1,(cinema-1)/3.6f);
        cam.fieldOfView=53;
        cam.transform.position=rally+V(-1+6*t,2.12f+.38f*Mathf.Sin(t*Mathf.PI),-6.4f);
        cam.transform.LookAt(rally+V(1.35f+1.9f*t,.94f,0));
    }

    void HuntGui(){
        if((Searching||Gathering)&&(MissionMapOpen||Input.GetKey(KeyCode.Tab)))return;
        var old=GUI.matrix;float scale=Mathf.Min(Screen.width/1100f,Screen.height/800f);
        GUI.matrix=Matrix4x4.Scale(V(scale,scale,1));
        float w=Screen.width/scale,h=Screen.height/scale,x=w*.5f,y=h*.5f;
        void Line(float yy,string text,int size,Color color)=>TextAt(new Rect(x-375,yy-20,750,40),text,size,color);
        void Marker(Vector3 p,string text,Color c,float lift,float size){
            var q=cam.WorldToScreenPoint(p+Vector3.up*lift);
            if(q.z<=0||q.z>32)return;
            var r=new Rect(q.x/scale-size*.5f,h-q.y/scale-14,size,28);
            if(r.y<118||r.y>h-104)return;
            Round(r,ink);TextAt(r,text,16,c);
        }
        if(huntPhase==HuntPhase.Brief){
            Bar(new Rect(0,0,w,h),new Color(.01f,.03f,.09f,.49f));
            Panel(new Rect(x-326,y-278,652,556));
            Line(y-224,"CLUE HUNT    /    3v3",34,sun);
            Line(y-175,"Lead Aqua against Coral on the south lawn.",20,Color.white);
            Line(y-138,"Stand by a gold parcel and press E to claim it.",20,mint);
            for(int i=0;i<3;i++){
                bool active=i==0||Unlocked;
                var caption=(i+1)+"    "+levels[i]+"      "+(active?(7+i*2)+" clues    /    "+seconds[i]+" s":"LOCKED");
                if(ActionButton(x,y-96+i*82,456,68,active?i:2,caption)&&active)SelectHunt(i);
            }
            Line(y+190,Unlocked?"All difficulties unlocked":"Win Easy to unlock Medium and Hard.",18,sun);
            Line(y+232,"ESC   Back to park",16,Color.white);
        }else if(huntPhase==HuntPhase.Result){
            Panel(new Rect(x-302,y-226,604,452));
            Medal(new Rect(x-54,y-208,108,108),2);
            Line(y-77,won?"AQUA WINS":ours==theirs?"DRAW":"CORAL WINS",32,sun);
            Line(y-23,"AQUA   "+ours+"      /      "+theirs+"   CORAL",24,mint);
            Line(y+23,levels[level]+"    "+huntTime.ToString("0.0")+" s    /    "+endReason,19,Color.white);
            Line(y+65,newUnlock?"Medium and Hard unlocked!":(objectiveCount-ours-theirs)+" parcels left",19,sun);
            if(ActionButton(x,y+111,320,70,0,"BACK TO PARK"))Finish("Clue hunt complete");
        }else if(Gathering){
            Skin(new Rect(x-255,22,510,65),2);
            Line(54,"Lead your team to the rally point    "+Mathf.CeilToInt(Vector3.Distance(player.position,rally))+" m",19,Color.white);
            Marker(rally,"RALLY",sun,1.1f,91);
            for(int i=0;i<5;i++)if(team[i].gameObject.activeSelf)Marker(team[i].position,i<2?"AQUA":"CORAL",i<2?mint:palette[2],2.1f,82);
            Skin(new Rect(x-247,h-90,494,62),0);
            var angle=Vector3.SignedAngle(Vector3.ProjectOnPlane(cam.transform.forward,Vector3.up),Vector3.ProjectOnPlane(rally-player.position,Vector3.up),Vector3.up);
            Line(h-59,(Mathf.Abs(angle)<20?"Straight ahead":angle<0?"Turn left":"Turn right")+"    /    TAB  Map    /    ESC  Leave",18,ink);
        }else if(huntPhase==HuntPhase.Intro){
            Bar(new Rect(0,0,w,84),ink);Bar(new Rect(0,h-94,w,94),ink);
            Line(44,"TEAM AQUA     VS     TEAM CORAL",26,sun);
            Line(h-62,"First to "+Goal+" clues wins.  Highest score wins at time up.",22,Color.white);
            Line(h-27,"SPACE  Skip     /     E  Collect",17,mint);
            for(int i=0;i<5;i++)Marker(team[i].position,i<2?"AQUA":"CORAL",i<2?mint:palette[2],2.1f,80);
            Marker(player.position,"YOU",sun,2.12f,62);
        }else{
            for(int i=0;i<objectiveCount;i++)if(Parcel(i).HasValue)
                Marker(field[i],(i+1).ToString(),sun,1.08f,32);
            for(int i=0;i<5;i++)Marker(team[i].position,i<2?"AQUA":"CORAL",i<2?mint:palette[2],2.08f,76);
            Panel(new Rect(x-235,18,470,94));
            Line(49,"AQUA   "+ours+"       "+Mathf.CeilToInt(seconds[level]-huntTime)+" s       "+theirs+"   CORAL",25,Color.white);
            Line(86,levels[level]+"    /    First to "+Goal+"    /    "+(objectiveCount-ours-theirs)+" remaining",17,sun);
            if(huntTime-lastClaim<1.2f)Line(137,claim,24,sun);
            Skin(new Rect(x-245,h-94,490,69),CanTake?0:2);
            Line(h-60,CanTake?"E    Collect clue "+(nearest+1):"E  Collect nearby     TAB  Map     ESC  Leave",19,CanTake?ink:Color.white);
        }
        GUI.matrix=old;
    }
}
