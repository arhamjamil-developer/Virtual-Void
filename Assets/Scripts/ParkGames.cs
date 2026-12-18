using UnityEngine;
using System.Collections.Generic;
using System.Linq;

[DefaultExecutionOrder(12000)]
public partial class ParkGames:MonoBehaviour {
 public Transform player,bike;
 public GameObject[] people;
 public static Vector3 Course(float t){
 float a=t*2*Mathf.PI;
 return new Vector3(53+42*Mathf.Sin(a),.04f,-24+19*Mathf.Cos(a));
 }
 enum Mode{Walk,Duel,Paint,Race,Hunt,Flag}
 Mode mode;
 Camera cam;
 Vector3 home;
 Quaternion facing;
 bool visible;
 CursorLockMode cursor;
 int station,round,step,lives;
 float clock,score,speed,lane,needle,until;
 string notice="";
 readonly Dictionary<Transform,Dictionary<string,Transform>> bones=new Dictionary<Transform,Dictionary<string,Transform>>();
 static readonly string[] sides={"L_","R_"};
 readonly List<GameObject> temp=new List<GameObject>();
 readonly List<Behaviour> paused=new List<Behaviour>();
 readonly List<Renderer> hidden=new List<Renderer>();
 Rigidbody body;
 bool kinematic;
 readonly Vector3[] spots={new(36,0,-14),new(65,0,-14),new(44,0,-18.8f),new(48,0,-18.8f),new(52,0,-18.8f),Course(0),new(56,0,-14),new(61,0,-14),new(37.455f,.15f,-22.03f),new(68,.12f,-19.73f),new(42.85f,0,-17.7f)};
 readonly string[] titles={"Cafe","Apartment","Arm wrestling  I","Arm wrestling  II","Arm wrestling  III","Cycle race","Clue hunt","Capture the flag","Exit cafe","Exit apartment","Artwork competition"};
 int room=-1;
 readonly Vector3[] flags={new(59,0,-30),new(46,0,-34),new(35,0,-31)};
 readonly Transform[] guards=new Transform[3];
 readonly Transform[] riders=new Transform[3],cycles=new Transform[3],opponents=new Transform[3];
 readonly float[] progress=new float[3];
 Transform seated;
 float immune,near,fov;

 static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
 Transform Person(int i,Vector3 pos,float yaw,bool temporary=true){
 var g=Instantiate(people[i],pos,Quaternion.Euler(0,yaw,0));
 if(temporary)temp.Add(g);
 foreach(var c in g.GetComponentsInChildren<Collider>())c.enabled=false;
 foreach(var a in g.GetComponentsInChildren<Animator>())a.enabled=false;
var rig=new Dictionary<string,Transform>();
 foreach(var part in g.GetComponentsInChildren<Transform>(true))rig[part.name]=part;
 bones[g.transform]=rig;
 return g.transform;
 }
 public bool InRoom=>room>=0;
 public string RoomLabel=>room==0?"Cafe":"Apartment";
 public bool ShowMap=>!HideHuntMap&&page==Page.Playing&&mode!=Mode.Paint&&mode!=Mode.Duel;
 public Transform MapActor=>mode==Mode.Race&&cycles[0]?cycles[0]:player;
 public Vector3? MapGoal=>mode==Mode.Flag?flags[step]:mode==Mode.Hunt?HuntGoal:mode==Mode.Race?Course(progress[0]+.05f):null;
 // The circuit has a 2.84 m half-width including its verge. Keep branches
 // and colliders clear as well, without editing the shared terrain or tree prefab.
 void ClearCircuit(){
 foreach(Transform item in transform){
 if(!item.name.StartsWith("PF Conifer") || !item.gameObject.activeSelf)continue;
 for(int i=0;i<480;i++){
 Vector3 delta=item.position-Course(i/480f);
 if(delta.x*delta.x+delta.z*delta.z>4.5f*4.5f)continue;
 item.gameObject.SetActive(false);
 break;
 }
 }
 }
 void Start(){
 ClearCircuit();
 gameObject.AddComponent<ParkMap>().Setup(this,spots);
 cam=Camera.main;
 if(!cam)cam=FindObjectsByType<Camera>(FindObjectsSortMode.None).First(c=>c.enabled&&c.targetTexture==null);
 body=player.GetComponent<Rigidbody>();
 InitVibes();
 PrepareHunt();
 for(int i=0;i<3;i++){
 opponents[i]=Person(i,spots[i+2]+V(0,0,-1.69f),0,false);
 Pose(opponents[i],false,0);
 }
 }
 Transform Bone(Transform root,string n)=>bones[root].TryGetValue(n,out var bone)?bone:null;
 static void Aim(Transform a,Transform b,Vector3 target){
 a.rotation=Quaternion.FromToRotation(b.position-a.position,target-a.position)*a.rotation;
 }
 void Pose(Transform t,bool pedalling,float phase){
 var hips=Bone(t,"Hips");
 if(!hips)return;
 hips.position=t.position+Vector3.up*(pedalling?.94f:.55f);
 foreach(int side in new[]{-1,1}){
 string s=side<0?"L_":"R_";
 var thigh=Bone(t,s+"UpperLeg");var knee=Bone(t,s+"LowerLeg");var foot=Bone(t,s+"Foot");
 var arm=Bone(t,s+"UpperArm");var elbow=Bone(t,s+"LowerArm");var hand=Bone(t,s+"Palm");
 if(!thigh||!knee||!foot||!arm||!elbow||!hand)continue;
 float y=pedalling?.18f*side*Mathf.Sin(phase):0;
 Aim(thigh,knee,t.TransformPoint(V(side*.15f,pedalling?.72f+y:.5f,.39f)));
 Aim(knee,foot,t.TransformPoint(V(side*.15f,pedalling?.29f+y:.08f,pedalling?.12f+.14f*side*Mathf.Cos(phase):.41f)));
 Aim(arm,elbow,t.TransformPoint(V(side*.24f,pedalling?1.08f:.82f,.32f)));
 Aim(elbow,hand,t.TransformPoint(V(side*.25f,pedalling?1.04f:.83f,.59f)));
 }
 }
 void Grip(Transform t,Vector3 goal){
 var a=Bone(t,"R_UpperArm");var e=Bone(t,"R_LowerArm");var h=Bone(t,"R_Palm");
 if(!a||!e||!h)return;
 Aim(a,e,t.TransformPoint(V(.14f,.825f,.3f))); for(int i=0;i<7;i++){Aim(e,h,goal);Aim(a,h,goal);}
 }
 void Warp(Vector3 p){
 if(body){body.position=p;if(!body.isKinematic)body.linearVelocity=Vector3.zero;}
 player.position=p;
 Physics.SyncTransforms();
 }
 void Freeze(){
 fov=cam.fieldOfView;near=cam.nearClipPlane;cam.nearClipPlane=.035f;
 home=player.position;facing=player.rotation;cursor=Cursor.lockState;visible=Cursor.visible;
 foreach(var m in player.GetComponents<MonoBehaviour>())if(m&&m.enabled&&m.GetType().Name.StartsWith("v")){paused.Add(m);m.enabled=false;}
 foreach(var r in player.GetComponentsInChildren<Renderer>())if(r.enabled){hidden.Add(r);r.enabled=false;}
 if(body){kinematic=body.isKinematic;body.isKinematic=true;}
 }
 void Finish(string msg){
 if(mode==Mode.Hunt)CloseHunt();
 if(mode==Mode.Race)applause.Stop();
 if(mode==Mode.Paint&&canvas)Destroy(canvas);
 if(mode==Mode.Duel||mode==Mode.Paint||mode==Mode.Race){
 cam.fieldOfView=fov;cam.nearClipPlane=near;cam.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);Warp(home);player.rotation=facing;
 if(body)body.isKinematic=kinematic;
 foreach(var r in hidden)if(r)r.enabled=true;
 foreach(var m in paused)if(m)m.enabled=true;
 hidden.Clear();paused.Clear();
 Cursor.lockState=cursor;Cursor.visible=visible;
 }
 if(mode==Mode.Duel)Pose(opponents[round],false,0);
 foreach(var g in temp){bones.Remove(g.transform);Destroy(g);}
 temp.Clear();bike.gameObject.SetActive(true);
 mode=Mode.Walk;notice=msg;until=Time.time+4;
 }
 void FaceRoom(float yaw){
 player.rotation=Quaternion.Euler(0,yaw,0);
 var rig=Invector.vCamera.vThirdPersonCamera.instance;
 if(rig)rig.ResetAngle();
 }
 void Begin(int id){
 if(id==0||id==1){room=id;Warp(spots[8+id]+Vector3.up*.14f);FaceRoom(id==0?270:120);return;}
 if(id==8||id==9){room=-1;Warp(spots[id-8]+V(0,.25f,2.7f));FaceRoom(0);return;}
 clock=score=lane=speed=step=0;lives=3;immune=0;
 mode=id==10?Mode.Paint:id==5?Mode.Race:id==6?Mode.Hunt:id==7?Mode.Flag:Mode.Duel;
 if(mode==Mode.Flag){
 for(int i=0;i<3;i++){
 guards[i]=Person(i,flags[i]+Vector3.right*3,0);
 var post=Instantiate(transform.Find("Post"),flags[i]+Vector3.up,Quaternion.Euler(90,0,0));
 post.localScale=V(.007f,1,.2f);
 var banner=Instantiate(transform.Find("Valance"),flags[i]+V(.42f,1.76f,0),Quaternion.Euler(90,0,0));
 banner.localScale=V(.085f,1,.05f);
 temp.Add(post.gameObject);temp.Add(banner.gameObject);
 }
 return;
 }
 if(mode==Mode.Hunt){BriefHunt();return;}
 if(mode==Mode.Race||mode==Mode.Duel)Ready();
 Freeze();
 if(mode==Mode.Paint){NewCanvas();return;}
 if(mode==Mode.Duel){
 round=id-2;
 seated=Person(0,spots[id]+V(0,0,-.71f),180);
 new OutfitRig(seated,playerRig).Wear(savedLook);
 Pose(seated,false,0);Bone(seated,"Head").localScale=Vector3.one*.001f;
 return;
 }
 for(int i=0;i<3;i++){
 progress[i]=0;
 cycles[i]=Instantiate(bike);
 temp.Add(cycles[i].gameObject);
 riders[i]=Person(i,Course(0),90);
 if(i==0)new OutfitRig(riders[i],playerRig).Wear(savedLook);
 }
 bike.gameObject.SetActive(false);
 }
 void RaceStep(float dt,bool pedal,float steer){
 if(clock<0)dt=0;
 speed=Mathf.MoveTowards(speed,pedal?12:0,dt*5);
 lane=Mathf.Clamp(lane+steer*dt*2,-1.75f,1.75f);
 for(int i=0;i<3;i++){
 float v=i==0?speed:8.5f+i*.85f+Mathf.Sin(clock+i);
 float t=progress[i];
 if(progress[i]<1)progress[i]+=dt*v*.0001f/Vector3.Distance(Course(t),Course(t+.0001f));
 t=Mathf.Min(1,progress[i]);
 var q=Quaternion.LookRotation(Course(t+.001f)-Course(t));
 var p=Course(t)+q*Vector3.right*(i==0?lane:i==1?-1.4f:1.4f);
 cycles[i].SetPositionAndRotation(p,q);
 riders[i].SetPositionAndRotation(p-q*Vector3.forward*.18f,q);
 Pose(riders[i],true,t*180);
 if(i>0&&progress[i]>=1){cycles[i].gameObject.SetActive(false);riders[i].gameObject.SetActive(false);}
 }
 if(clock>=0){
 float section=progress[0]*4;
 applause.volume=.55f*Mathf.Clamp01(1-Mathf.Abs(section-Mathf.Round(section))*4);
 if(!applause.isPlaying)applause.Play();
 }
 if(progress[0]>=1){progress[0]=1;RaceEnd();}
 else if(clock>=60)Finish("Time up - race again");
 }
 void Update(){
 MultiplayerStep();
 if(knockoutAt!=0)return;
 StyleStep();
 AnimatePark();
 if(page!=Page.Playing){MenuUpdate();return;}
 if(unlockFrame>0&&Time.frameCount>=unlockFrame){if(input)input.SetLockCameraInput(false);unlockFrame=0;}
 if(mode==Mode.Walk&&Input.GetKeyDown(KeyCode.Escape)){OpenHome();return;}
 float dt=Time.deltaTime;
 if(mode==Mode.Hunt){HuntStep(dt);return;}
 if(mode!=Mode.Walk&&Input.GetKeyDown(KeyCode.Escape)){Finish("Activity cancelled");return;}
 clock+=dt;
 if(mode==Mode.Walk){
 station=-1;float best=2.35f;
 for(int i=0;i<spots.Length;i++){
 if(room>=0?i!=room+8:i==8||i==9)continue;
 if((i==10||i>=2&&i<=4)&&player.position.z>-16.3f)continue;
 float d=Vector3.Distance(player.position,spots[i]);
 if(d<best){best=d;station=i;}
 }
 if(room<0&&(station==0||station==1)){
 var offset=player.position-spots[station];
 if(Mathf.Abs(offset.x)<.84f&&offset.z<-.71f&&offset.z>-1.58f){
 Begin(station);return;
 }
 }
 if(room<0&&Input.GetKeyDown(KeyCode.M)){
 bool south=player.position.z>0;
 Warp(south?V(47,.25f,-11):V(47.2f,.25f,42.85f));
 player.rotation=Quaternion.Euler(0,south?180:0,0);
 var rig=Invector.vCamera.vThirdPersonCamera.instance;
 if(rig)rig.ResetAngle();
 return;
 }
 if(room>=0&&Input.GetKeyDown(KeyCode.B)){Begin(room+8);return;}

 if(station>=0&&Input.GetKeyDown(KeyCode.E))Begin(station);
 return;
 }
 if(mode==Mode.Paint){Paint();return;}
 if(mode==Mode.Duel||mode==Mode.Race)MatchClock();
 if(mode==Mode.Duel){DuelStep(dt);return;}
 if(mode==Mode.Race){
 if(resolved){if(clock>=finishAt)Finish(raceResult);return;}
 RaceStep(dt,Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow),Input.GetAxisRaw("Horizontal"));
 return;
 }
 if(clock>55){Finish("Time up");return;}
 for(int i=0;i<3;i++){
 var g=guards[i];
 var target=flags[i]+V(4*Mathf.Cos(clock+i),0,2*Mathf.Sin(clock+i));
 if(Vector3.Distance(g.position,player.position)<5)target=player.position;
 target.y=.04f;
 g.position=Vector3.MoveTowards(g.position,target,dt*2.15f);
 if((target-g.position).sqrMagnitude>.01f)g.LookAt(target);
 float stride=Mathf.Sin(clock*10+i)*.24f;
 foreach(var side in sides){
 stride=-stride;
 Aim(Bone(g,side+"UpperLeg"),Bone(g,side+"LowerLeg"),g.TransformPoint(V(side=="L_"?-.1f:.1f,.48f,stride)));
 Aim(Bone(g,side+"LowerLeg"),Bone(g,side+"Foot"),g.TransformPoint(V(side=="L_"?-.1f:.1f,.08f,stride*.8f)));
 Aim(Bone(g,side+"UpperArm"),Bone(g,side+"LowerArm"),g.TransformPoint(V(side=="L_"?-.25f:.25f,.85f,-stride)));
 }
 if(clock>immune&&Vector3.Distance(g.position,player.position)<1.12f){
 immune=clock+2;
 if(--lives==0){Finish("Defenders win");return;}
 Warp(spots[7]+Vector3.up*.2f);
 }
 }
 if(Vector3.Distance(player.position,flags[step])<1.6f){
 Burst(flags[step]+Vector3.up,step==2);
 temp[step*3+1].SetActive(false);temp[step*3+2].SetActive(false);
 if(++step==flags.Length)Finish("All flags captured!");
 }
 }
 void LateUpdate(){
 if(page!=Page.Playing){Film();return;}
 if(mode==Mode.Hunt)HuntCamera();
 if(mode==Mode.Paint){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
 if(mode==Mode.Duel){
 cam.fieldOfView=76;var p=spots[round+2]+V(0,0,-1.2f);
 var goal=p+V(-score*.21f,1.08f-.16f*score*score,0);
 Grip(seated,goal);Grip(opponents[round],goal);
 cam.transform.position=p+V(.04f,1.31f,.75f);
 cam.transform.LookAt(p+V(0,1.18f,-.1f));
 }
 if(mode==Mode.Race){
 var t=cycles[0];cam.transform.position=t.position-t.forward*3.5f+Vector3.up*2.1f;
 cam.transform.LookAt(t.position+t.forward*2+Vector3.up);
 }
 }
 Texture2D canvas;
 int brush,paintScore;
 Color[] palette={new Color(.08f,.57f,.52f),new Color(1,.67f,.18f),new Color(.94f,.32f,.23f),new Color(.1f,.2f,.3f)};
 int[] cells=new int[96*60];
 Rect Board=>new Rect(Screen.width*.2f,Screen.height*.18f,Screen.width*.6f,Screen.height*.6f);
 int Pattern(int x,int y)=>y<15?0:(x-70)*(x-70)+(y-44)*(y-44)<90?1:y<44-Mathf.Abs(x-33)?3:2;
 void NewCanvas(){
 canvas=new Texture2D(96,60){filterMode=FilterMode.Point};
 paintScore=brush=0;
 for(int i=0;i<cells.Length;i++){cells[i]=-1;canvas.SetPixel(i%96,i/96,Color.Lerp(Color.white,palette[Pattern(i%96,i/96)],.32f));}
 canvas.Apply();
 }
 void Paint(){
 for(int i=0;i<4;i++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i)))brush=i;
 if(Input.GetMouseButton(0)){
 var p=Input.mousePosition;var r=Board;
 int x=Mathf.FloorToInt((p.x-r.x)/r.width*96),y=Mathf.FloorToInt((p.y-Screen.height+r.yMax)/r.height*60);
 for(int a=x-4;a<=x+4;a++)for(int b=y-4;b<=y+4;b++){
 if(a<0||b<0||a>=96||b>=60||(a-x)*(a-x)+(b-y)*(b-y)>16)continue;
 int i=b*96+a;
 if(cells[i]==Pattern(a,b))paintScore--;
 cells[i]=brush;
 if(brush==Pattern(a,b))paintScore++;
 canvas.SetPixel(a,b,palette[brush]);
 }
 canvas.Apply();
 }
 if(clock>=60||Input.GetKeyDown(KeyCode.Return))Finish((paintScore*100/cells.Length>70?"Winner! ":"Try again   ")+paintScore*100/cells.Length+"%   /   Rival 70%");
 }
 static void Bar(Rect r,Color c){GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=Color.white;}
 GUIStyle style;
 void Label(float x,float y,string str,float width=210){
 float s=Mathf.Min(Screen.width/1200f,Mathf.Clamp(Screen.height/820f,.87f,1.47f));
 width=Mathf.Min(Screen.width-10,Mathf.Max(width,str.Length*8.6f+40)*s);
 x=Mathf.Clamp(x,width*.5f,Screen.width-width*.5f);
 var r=new Rect(x-width/2,y,width,36*s);
 Skin(r,2);
 TextAt(r,str,(int)(15*s),Color.white);
 }
 void Mark(Vector3 pos,string title){
 var v=cam.WorldToScreenPoint(pos+Vector3.up*2);
 if(v.z>0&&v.z<22&&v.x>0&&v.x<Screen.width)Label(Mathf.Clamp(v.x,85,Screen.width-85),Mathf.Clamp(Screen.height-v.y,68,Screen.height-158),title,165);
 }
 void OnGUI(){
 if(!cam)return;
 if(page!=Page.Playing){HomeGui();return;}
 VitalGui();
 PartnerGui();
 FightGui();
 if(knockoutAt!=0)return;
 if(mode==Mode.Hunt){HuntGui();return;}
 if(style==null)style=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=15,fontStyle=FontStyle.Bold,normal={textColor=Color.white}};
 float x=Screen.width*.5f,y=Screen.height;
 if(mode==Mode.Walk){
 if(room<0){
 for(int i=0;i<8;i++)if(i!=2&&i!=4&&i!=3)Mark(spots[i],i==6?"3v3 Clue Hunt":titles[i]);
 if(player.position.z>-16.3f)Mark(V(48,0,-16.4f),"Art & Arm Wrestling");else Mark(spots[10],"Art studio");
 if(player.position.z>0)Label(x,18,"M   South promenade    /    Timber path   "+Mathf.RoundToInt(Vector3.Distance(player.position,spots[5]))+" m",450);
 }
 if(room<0&&player.position.z<=0)Label(x,18,"M   Return to Main Park");
 if(room>=0)Label(x,18,room==1?"Apartment      B   Return to park":"Cafe      B   Return to park",400);
 if(Time.time<until&&notice.Length>0)Label(x,y-133,notice,370);
 if(station>=0)Label(x,y-73,(station<2?"Walk through or E   ":"E     ")+titles[station],310);
 return;
 }
 if(mode==Mode.Paint){
 Bar(new Rect(0,0,x*2,y),ink);
 Panel(new Rect(Board.x-9,Board.y-9,Board.width+18,Board.height+18));
 GUI.DrawTexture(Board,canvas);
 Label(x,24,"SUNSET   /   Match the guide   "+(60-(int)clock)+" s    /    "+paintScore*100/cells.Length+"%   Beat 70%",510);
 for(int i=0;i<4;i++){
 var r=new Rect(x-160+i*80,y*.8f,70,36);
 Round(new Rect(r.x-3,r.y-3,76,42),brush==i?sun:Color.white);Round(r,palette[i]);if(GUI.Button(r,(i+1).ToString(),style))brush=i;
 }
 Label(x,y-65,"Drag to paint   /   1 - 4 colors   /   Enter to submit   /   Esc to leave",560);
 return;
 }
 if(mode==Mode.Duel||mode==Mode.Race){MatchGui();return;}
 Mark(flags[step],"FLAG   "+(step+1));
 var dest=flags[step];
 var bearing=Vector3.SignedAngle(Vector3.ProjectOnPlane(cam.transform.forward,Vector3.up),Vector3.ProjectOnPlane(dest-player.position,Vector3.up),Vector3.up);
 Label(x,y-65,Mathf.Abs(bearing)<15?"Straight ahead":bearing<0?"<   Turn left":"Turn right   >");
 Label(x,20,("Avoid defenders   /   Lives "+lives)+"     "+Mathf.RoundToInt(Vector3.Distance(player.position,dest))+" m    "+(55-(int)clock)+" s    Esc  Leave",540);
 }
}
