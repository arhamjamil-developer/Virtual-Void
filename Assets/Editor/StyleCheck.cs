using UnityEditor;
using UnityEngine;
using System.IO;
using System.Reflection;
[InitializeOnLoad]
static class StyleCheck {
 static StyleCheck(){EditorApplication.update+=Tick;}
 static int phase;
 static float next=1.35f;
 static bool expand;
 static void Tick(){
 if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
 if(!EditorApplication.isPlaying){
 if(!EditorApplication.isPlayingOrWillChangePlaymode&&File.Exists("Temp/style-go")&&UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="MainPark"){
 File.Delete("Temp/style-go");SessionState.SetBool("style-go",true);EditorApplication.isPlaying=true;}
 return;}
 if(!SessionState.GetBool("style-go",false)||Time.time<next||Time.frameCount<25)return;
 next=Time.time+.85f;
 var g=Object.FindAnyObjectByType<ParkGames>();
 var flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
 object Read(string n)=>typeof(ParkGames).GetField(n,flags).GetValue(g);
 void Call(string n,params object[] args)=>typeof(ParkGames).GetMethod(n,flags).Invoke(g,args);
 void Log(string s)=>File.AppendAllText("Temp/style-log",s+"\n");
 void Click(float y){
 var view=EditorWindow.GetWindow(System.Type.GetType("UnityEditor.GameView,UnityEditor"));
 var rect=(Rect)view.GetType().GetProperty("targetInView",flags).GetValue(view);
 var p=new Vector2(rect.x+.235f*rect.width,rect.y+40+rect.height/2+y*rect.height/800);
 foreach(var type in new[]{EventType.MouseDown,EventType.MouseUp})view.SendEvent(new Event{type=type,mousePosition=p,button=0});
 }
 try{
 Log(phase+" "+Read("page")+" "+Read("mode")+" "+Read("healthMeter")+" "+Read("square"));
 switch(phase){
 case 1:Click(164);break;
 case 2:Click(203);break;
 case 3:Click(-9);next=Time.time+4.1f;break;
 case 5:
 UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=(ctx,c)=>{if(expand&&g){g.MissionMapOpen=true;typeof(ParkMap).GetField("expanded",flags).SetValue(g.GetComponent<ParkMap>(),true);}};
 expand=true;break;
 case 6:expand=false;Call("Warp",new Vector3(56,.2f,-12));Call("FaceRoom",180f);break;
 case 8:Call("Begin",6);break;
 case 9:Call("Finish","");Call("Begin",2);next=Time.time+4;break;
 case 11:Call("Finish","");Call("Begin",5);next=Time.time+3.95f;break;
 case 13:Call("Burst",new Vector3(53,1.4f,-5),true);next=Time.time+.22f;break;
 case 15:Call("Finish","");Call("Begin",10);break;
 case 16:SessionState.SetBool("style-go",false);EditorApplication.isPlaying=false;return;
 }
 ScreenCapture.CaptureScreenshot("Temp/test"+(100+phase++)+".png");
 }catch(System.Exception e){Log(e.ToString());SessionState.SetBool("style-go",false);EditorApplication.isPlaying=false;}
 }
}
