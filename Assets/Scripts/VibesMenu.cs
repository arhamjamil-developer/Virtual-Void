using UnityEngine;
using Cinemachine;
using Invector.vCharacterController;
using System.Collections.Generic;

public partial class ParkGames
{
    enum Page { Home, Sound, Lobby, Fly, Playing }
    Page page;
    CinemachineBrain director;
    CinemachineVirtualCamera aerial;
    vThirdPersonInput input;
    readonly List<Canvas> parked=new();
    Texture2D logo,medals;
    Font display;
    GUIStyle face;
    float orbit,fly,baseFov,volume;
    Vector3 takeoff;
    Quaternion departure;
    bool hasShot;
    int unlockFrame;
    Texture2D shade;
    Vector3 followPos;
    Quaternion followRot;
    AudioSource speaker,applause;
    bool dragging;
    void CreateApplause(){
        applause=gameObject.AddComponent<AudioSource>();applause.loop=true;
        var noise=new System.Random(42);
        var audio=new float[88200];
        for(int i=0;i<120;i++){
            int start=noise.Next(audio.Length);
            float level=.035f+(float)noise.NextDouble()*.15f;
            float last=0;
            for(int j=0;j<2700;j++){
                float value=(float)noise.NextDouble()-.5f;
                audio[(start+j)%audio.Length]+=level*(value-last)*Mathf.Exp(-j/370f);
                last=value;
            }
        }
        applause.clip=AudioClip.Create("Cycle crowd applause",audio.Length,1,22050,false);
        applause.clip.SetData(audio,0);
    }
    AudioClip ding;
    static readonly Color ink=new Color(.024f,.065f,.11f),sun=new Color(1,.76f,.13f),mint=new Color(.17f,.96f,.78f);

    void InitVibes(){
        shade=new Texture2D(256,1,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        for(int j=0;j<256;j++)shade.SetPixel(j,0,new Color(.02f,.05f,.13f,.62f*(1-Mathf.SmoothStep(0,1,j/255f))));
        shade.Apply();
        logo=Resources.Load<Texture2D>("VirtualVibes/Logo");
        InitStyle();
        medals=Resources.Load<Texture2D>("VirtualVibes/Medals");
        display=Resources.Load<Font>("Art/UI/Fonts/SpaceGrotesk/SpaceGrotesk-Bold");
        volume=AudioListener.volume=PlayerPrefs.GetFloat("VV.Volume",AudioListener.volume);
        speaker=gameObject.AddComponent<AudioSource>();
        speaker.spatialBlend=0;
        ding=AudioClip.Create("Timing bell",6600,1,44100,false);
        var samples=new float[6600];
        for(int i=0;i<samples.Length;i++)samples[i]=.16f*Mathf.Sin(i*.087f)*Mathf.Exp(-i/1480f);
        ding.SetData(samples,0);
        input=player.GetComponent<vThirdPersonInput>();
        CreateApplause();
        SpawnVisitors();
        parkSpawn=player.position;
        parkFacing=player.rotation;
        OpenHome();
    }
    void Chime(float pitch){
        speaker.pitch=pitch;speaker.PlayOneShot(ding);
    }
    void OpenHome(){
        LeaveLobby();
        if(input && input.cc && body && !body.isKinematic)input.cc.StopCharacter();
        page=Page.Home;fly=0;hasShot=false;
        baseFov=cam.fieldOfView;
        if(input){input.SetLockAllInput(true);input.SetLockCameraInput(true);}
        director=cam.gameObject.AddComponent<CinemachineBrain>();
        director.m_UpdateMethod=CinemachineBrain.UpdateMethod.ManualUpdate;
        aerial=new GameObject("Virtual Vibes | Park orbit").AddComponent<CinemachineVirtualCamera>();
        aerial.Priority=100;
        aerial.m_Lens.FieldOfView=49;
        foreach(var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if(c.isRootCanvas&&c.enabled&&c.renderMode!=RenderMode.WorldSpace){parked.Add(c);c.enabled=false;}
    }
    void Launch(){
        if(page!=Page.Home)return;
        Invector.vCamera.vThirdPersonCamera.instance.ResetAngle();
        Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
        page=Page.Fly;takeoff=aerial.transform.position;departure=aerial.transform.rotation;fly=0;Chime(1.55f);
    }
    void MenuUpdate(){
        if(hasShot)cam.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        if(page==Page.Fly)return;
        if(page==Page.Lobby){
            if(Input.GetKeyDown(KeyCode.Escape))LobbyBack();
            else if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)){
                if(link!=null)link.StartGame();
                else if(enteringCode)ConnectLobby(false);
            }
            return;
        }
        if(Input.GetKeyDown(KeyCode.Escape)){dragging=false;page=Page.Home;}
        if(Input.GetKeyDown(KeyCode.Return))Launch();
    }
    void Film(){
        if(page!=Page.Fly){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
        if(input){input.SetLockBasicInput(true);input.lockCameraInput=true;}
        cam.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        followPos=cam.transform.position;followRot=cam.transform.rotation;hasShot=true;
        orbit+=Mathf.Min(Time.unscaledDeltaTime,.08f)*.09f;
        var focus=V(50,1,10);
        var pos=focus+V(35*Mathf.Sin(orbit+.45f),15+2*Mathf.Cos(orbit),-35*Mathf.Cos(orbit+.45f));
        var rotation=Quaternion.LookRotation(focus-pos)*Quaternion.Euler(0,-10,0);
        if(page==Page.Fly){
            fly+=Time.unscaledDeltaTime/3.4f;
            float t=Mathf.SmoothStep(0,1,fly);
            pos=Vector3.Lerp(takeoff,followPos,t)+Vector3.up*Mathf.Sin(t*Mathf.PI)*7;
            rotation=Quaternion.Slerp(departure,followRot,t);
            aerial.m_Lens.FieldOfView=Mathf.Lerp(49,baseFov,t);
            if(fly>=1){
                director.enabled=false;aerial.gameObject.SetActive(false);
                Destroy(director);Destroy(aerial.gameObject);
                cam.fieldOfView=baseFov;
                if(input){input.SetLockAllInput(false);unlockFrame=Time.frameCount+8;}
                cam.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                foreach(var c in parked)if(c)c.enabled=true;
                parked.Clear();
                Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
                page=Page.Playing;
                return;
            }
        }
        aerial.transform.SetPositionAndRotation(pos,rotation);
        director.ManualUpdate();
    }
    void Skin(Rect r,int i){
        Bar(new Rect(r.x+2,r.y+4,r.width,r.height),new Color(0,.025f,.07f,.38f));
        Bar(r,i==0?sun:i==1?mint:i==3?new Color(.98f,.33f,.28f):new Color(.024f,.073f,.13f,.965f));
        Bar(new Rect(r.x,r.y,4,r.height),i==2?mint:Color.white);
        Bar(new Rect(r.x+4,r.y,r.width-4,1),new Color(1,1,1,.27f));
    }
    void Medal(Rect r,int i)=>GUI.DrawTextureWithTexCoords(r,medals,new Rect(.5f*(i%2),.5f*(1-i/2),.5f,.5f));
    void Type(Rect r,string text,int size,Color color,Font font,TextAnchor align=TextAnchor.MiddleCenter){
        face??=new GUIStyle(GUI.skin.label){padding=new RectOffset(),wordWrap=false};
        face.alignment=align;face.font=font;face.fontStyle=FontStyle.Normal;face.fontSize=Mathf.Max(10,size);
        face.normal.textColor=color;
        var content=new GUIContent(text);
        float width=face.CalcSize(content).x;
        if(width>r.width-6)face.fontSize=Mathf.Max(9,Mathf.FloorToInt(size*(r.width-6)/width));
        GUI.Label(r,content,face);
    }
    void TextAt(Rect r,string text,int size,Color color){
        bool heading=size>=23&&text.Length<=27;
        Type(r,text,heading?size:size+1,color,heading?square:display);
    }
    bool ActionButton(float x,float y,float w,float h,int kind,string text){
        Rect r=new Rect(x-w/2,y,w,h);
        bool over=r.Contains(Event.current.mousePosition);
        if(over)r.x+=5;
        bool home=page==Page.Home;
        int tone=home?(kind==0?1:2):kind;
        Skin(r,over&&tone==2?0:tone);
        Color col=over||tone!=2?ink:Color.white;
        if(home){
            Color accent=kind==3&&!over?new Color(1,.44f,.37f):col;
            float cy=r.center.y,ax=r.x+36;
            if(kind==0){
                for(int j=0;j<15;j++)Bar(new Rect(ax-7+j,cy-11+j*.7f,1.2f,22-1.4f*j),col);
            }else if(kind==1){
                for(int j=0;j<4;j++)Bar(new Rect(ax-10+(j%2)*12,cy-10+(j/2)*12,9,9),col);
            }else if(kind==2){
                for(int j=0;j<3;j++){
                    Bar(new Rect(ax-11,cy-9+8*j,22,2),col);
                    Bar(new Rect(ax-7+9*(j%2),cy-11+8*j,5,6),col);
                }
            }else{
                Bar(new Rect(ax-10,cy-11,3,22),accent);Bar(new Rect(ax-7,cy-11,9,3),accent);
                Bar(new Rect(ax-7,cy+8,9,3),accent);
                Type(new Rect(ax-6,cy-16,28,32),">",21,accent,display);
            }
            Type(new Rect(r.x+70,y,w-113,h),text,kind==0?32:23,accent,square,TextAnchor.MiddleLeft);
            Type(new Rect(r.xMax-42,y,32,h),">",26,accent,display);
        }else Type(new Rect(r.x+12,y,w-24,h),text,(int)(h*.34f),col,text.Length>14?narrow:square);
        if(!GUI.Button(r,GUIContent.none,GUIStyle.none))return false;
        Chime(1.1f);return true;
    }
    void Round(Rect r,Color c,float radius=0){if(r.width>0&&r.height>0)Bar(r,c);}
    void Panel(Rect r){
        Bar(new Rect(r.x+3,r.y+6,r.width,r.height),new Color(.01f,.025f,.055f,.38f));
        Bar(r,new Color(.025f,.064f,.116f,.965f));
        Bar(new Rect(r.x,r.y,r.width,3),mint);
        Bar(new Rect(r.xMax-44,r.y,44,3),sun);
        Bar(new Rect(r.x,r.yMax-1,r.width,1),new Color(1,1,1,.27f));
    }
    void HomeGui(){
        GUI.depth=-150;
        var old=GUI.matrix;
        float scale=Mathf.Min(Screen.height/800f,Screen.width/1000f);
        GUI.matrix=Matrix4x4.Scale(V(scale,scale,1));
        float w=Screen.width/scale,h=Screen.height/scale,x=Mathf.Min(w*.235f,356);
        float y=h/2;
        if(page==Page.Fly){
            float border=40*Mathf.Sin(Mathf.Clamp01(fly)*Mathf.PI);
            Bar(new Rect(0,0,w,border),Color.black);Bar(new Rect(0,h-border,w,border),Color.black);
        }else{
            Bar(new Rect(0,0,w,h),new Color(.04f,.08f,.18f,.14f));
            GUI.DrawTexture(new Rect(0,0,x*2.45f,h),shade);
            GUI.DrawTexture(new Rect(x-214,y-348+4*Mathf.Sin(Time.unscaledTime*1.7f),428,256),logo,ScaleMode.ScaleToFit);
            if(page==Page.Home){
                Type(new Rect(x-176,y-89,350,24),"MAIN PARK    /    SOLO",14,Color.white,narrow,TextAnchor.MiddleLeft);
                if(ActionButton(x,y-50,352,82,0,"PLAY"))Launch();
                if(ActionButton(x,y+48,352,68,1,"LOBBY"))OpenLobby();
                if(ActionButton(x,y+130,352,68,2,"SETTINGS"))page=Page.Sound;
                if(ActionButton(x,y+212,352,68,3,"EXIT")){
                    #if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying=false;
                    #else
                    Application.Quit();
                    #endif
                }
            }else{
                Panel(new Rect(x-201,y-54,402,322));
                if(page==Page.Sound){
                    Medal(new Rect(x-37,y-27,74,74),3);
                    TextAt(new Rect(x-180,y+48,360,46),"SOUND    "+Mathf.RoundToInt(volume*100)+"%",24,Color.white);
                    var slider=new Rect(x-144,y+105,288,32);
                    Round(slider,Color.black);
                    Round(new Rect(slider.x,slider.y,slider.width*volume,32),mint);
                    Round(new Rect(slider.x+volume*278-6,slider.y-3,22,38),sun);
                    var evt=Event.current;
                    if(evt.type==EventType.MouseDown&&slider.Contains(evt.mousePosition))dragging=true;
                    float value=volume;
                    if(dragging&&(evt.type==EventType.MouseDown||evt.type==EventType.MouseDrag))
                        value=Mathf.Clamp01((evt.mousePosition.x-slider.x)/slider.width);
                    if(evt.rawType==EventType.MouseUp&&dragging){dragging=false;PlayerPrefs.Save();Chime(1.4f);}
                    if(value!=volume){AudioListener.volume=volume=value;PlayerPrefs.SetFloat("VV.Volume",volume);}
                }else{
                    LobbyGui(x,y);
                }
                if(page==Page.Sound && ActionButton(x,y+174,232,58,0,"BACK")){PlayerPrefs.Save();page=Page.Home;}
            }
        }
        GUI.matrix=old;
    }
    void OnDestroy(){LeaveLobby();ResumeCompanions();if(applause&&applause.clip)Destroy(applause.clip);ReleaseStyle();if(shade)Destroy(shade);if(ding)Destroy(ding);if(aerial)Destroy(aerial.gameObject);}
}
