using UnityEngine;
using Cinemachine;
using Invector.vCharacterController;
using System.Collections.Generic;

public partial class ParkGames
{
    enum Page { Home, Wardrobe, Sound, Lobby, Fly, Playing }
    Page page;
    CinemachineBrain director;
    CinemachineVirtualCamera aerial;
    vThirdPersonInput input;
    readonly List<Canvas> parked=new();
    Texture2D logo,medals;
    Font display;
    GUIStyle face;
    float fly,baseFov,volume;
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
        buttons=Resources.Load<Texture2D>("VirtualVibes/Buttons");
        InitOutfit();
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
        ShowOutfit();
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
        model.gameObject.SetActive(false);
        lensBlur.active=false;
        Invector.vCamera.vThirdPersonCamera.instance.ResetAngle();
        Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
        page=Page.Fly;takeoff=aerial.transform.position;departure=aerial.transform.rotation;fly=0;Chime(1.55f);
    }
    void MenuUpdate(){
        if(hasShot)cam.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        if(page==Page.Fly)return;
        if(page==Page.Wardrobe){
            if(Input.GetKeyDown(KeyCode.Escape))CloseWardrobe(false);
            else if(Input.GetKeyDown(KeyCode.Return))CloseWardrobe(true);
            else if(Input.GetKeyDown(KeyCode.DownArrow))selectedRow=(selectedRow+1)%draft.Length;
            else if(Input.GetKeyDown(KeyCode.UpArrow))selectedRow=(selectedRow+draft.Length-1)%draft.Length;
            else if(Input.GetKeyDown(KeyCode.LeftArrow))ChoosePart(selectedRow,-1);
            else if(Input.GetKeyDown(KeyCode.RightArrow))ChoosePart(selectedRow,1);
            return;
        }
        if(page==Page.Lobby){
            if(Input.GetKeyDown(KeyCode.Escape))LobbyBack();
            else if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)){
                if(link!=null)link.StartGame();
                else if(enteringCode)ConnectLobby(false);
            }
            return;
        }
        if(Input.GetKeyDown(KeyCode.Escape)){dragging=false;PlayerPrefs.Save();page=Page.Home;}
        if(Input.GetKeyDown(KeyCode.Return))Launch();
    }
    void Film(){
        if(page!=Page.Fly){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
        if(input){input.SetLockBasicInput(true);input.lockCameraInput=true;}
        cam.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        followPos=cam.transform.position;followRot=cam.transform.rotation;hasShot=true;
        Vector3 pos;
        Quaternion rotation;
        if(page!=Page.Fly)Portrait(out pos,out rotation);
        else{
            fly+=Time.unscaledDeltaTime/3.4f;
            float t=Mathf.SmoothStep(0,1,fly);
            pos=Vector3.Lerp(takeoff,followPos,t)+Vector3.up*Mathf.Sin(t*Mathf.PI)*12;
            rotation=Quaternion.Slerp(departure,followRot,t);
            aerial.m_Lens.FieldOfView=Mathf.Lerp(34,baseFov,t);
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
        bool heading=size>=28&&text.Length<=18;
        Type(r,text,heading?size:size+1,color,heading?square:display);
    }
    void OnDestroy(){LeaveLobby();ResumeCompanions();if(applause&&applause.clip)Destroy(applause.clip);ReleaseStyle();if(shade)Destroy(shade);if(ding)Destroy(ding);if(aerial)Destroy(aerial.gameObject);}
}
