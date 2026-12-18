using UnityEngine;

public partial class ParkGames
{
    Texture2D buttons;
    static readonly Color ocean = new Color(.036f,.126f,.221f,.97f);
    static readonly Color foam = new Color(.72f,.9f,1f);
    static readonly Color pool = new Color(.12f,.87f,.9f);
    static readonly Color edge = new Color(.24f,.46f,.59f);
    static readonly Color shadow = new Color(.005f,.025f,.08f,.42f);
    enum Glyph { Play, Shirt, Friends, Audio, Exit, Left, Right, Hat, Glasses, Hair, Beard, Face, Pants, Check, Zoom, Reset, Dice }
    static readonly Glyph[] WardrobeIcons={Glyph.Hat,Glyph.Glasses,Glyph.Hair,Glyph.Beard,Glyph.Face,Glyph.Shirt,Glyph.Pants};

    internal static void Round(Rect r,Color c,float radius=7)
    {
        if(r.width<=0||r.height<=0)return;
        GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,c,0,Mathf.Min(radius,Mathf.Min(r.width,r.height)*.5f));
    }

    static Rect Pad(Rect r,float d)=>new Rect(r.x-d,r.y-d,r.width+2*d,r.height+2*d);

    internal static void Panel(Rect r)
    {
        Round(new Rect(r.x,r.y+6,r.width,r.height),shadow,23);
        Round(Pad(r,2),ink,23);
        Round(r,edge,22);
        Round(Pad(r,-2),ocean,20);
        Round(new Rect(r.center.x-38,r.y-1,76,4),pool);
    }

    static void Skin(Rect r,int tone)
    {
        var fill=tone==0?sun:tone==1?mint:tone==3?new Color(1,.4f,.3f):ocean;
        Round(new Rect(r.x,r.y+4,r.width,r.height),shadow,15);
        Round(Pad(r,1.5f),ink,16);
        Round(r,tone==2?edge:Color.white,15);
        Round(Pad(r,-1.5f),fill,14);
    }

    // Draw the navigation symbols at the same logical size as the type.
    void Icon(Glyph glyph,float x,float y,float size,Color c)
    {
        var old=GUI.matrix;
        GUI.matrix=old*Matrix4x4.TRS(V(x,y,0),Quaternion.identity,V(size/32,size/32,1));
        void Pill(float a,float b,float w,float h,float radius=4)=>Round(new Rect(a-w/2,b-h/2,w,h),c,radius);
        void Line(float ax,float ay,float bx,float by,float width=3.4f){
            var m=GUI.matrix;
            GUI.matrix=m*Matrix4x4.TRS(V(ax,ay,0),Quaternion.Euler(0,0,Mathf.Atan2(by-ay,bx-ax)*Mathf.Rad2Deg),Vector3.one);
            float len=Vector2.Distance(new Vector2(ax,ay),new Vector2(bx,by));
            Round(new Rect(-width/2,-width/2,len+width,width),c,width/2);
            GUI.matrix=m;
        }
        switch(glyph){
            case Glyph.Play:
                for(int i=0;i<12;i++)Pill(-10+i*2,0,3,27-2.2f*i);
                break;
            case Glyph.Shirt:
                Line(-6,-10,-12,-6,8);Line(6,-10,12,-6,8);
                Pill(0,3,18,20,2);Pill(-7,-8,5,9);Pill(7,-8,5,9);
                break;
            case Glyph.Friends:
                Pill(-5,-6,13,13,7);Pill(-5,8,20,11,6);Pill(8,-5,10,10,6);Pill(11,7,9,9);
                break;
            case Glyph.Audio:
                Pill(-10,0,8,12,2);Line(-7,0,0,-7,6);Line(-7,0,0,7,6);Pill(0,0,5,22);
                Pill(7,0,3,10);Line(12,-9,14,0,3);Line(14,0,12,9,3);
                break;
            case Glyph.Exit:
                Line(-11,-12,-11,12);Line(-11,-12,-3,-12);Line(-11,12,-3,12);
                Line(-3,0,13,0);Line(7,-6,13,0);Line(7,6,13,0);break;
            case Glyph.Left: case Glyph.Right:
                int k=glyph==Glyph.Left?-1:1;
                Line(-4*k,-9,5*k,0,4.5f);Line(5*k,0,-4*k,9,4.5f);break;
            case Glyph.Hat: Pill(-2,-3,22,14,7);Pill(1,5,30,4);break;
            case Glyph.Glasses: Pill(-8,1,13,11);Pill(8,1,13,11);Pill(0,-2,30,3);break;
            case Glyph.Hair: Pill(0,-4,23,13,7);Line(-10,6,-9,-4,5);Line(10,5,9,-4,5);Line(-5,2,7,-10,6);break;
            case Glyph.Beard: Line(-10,-4,-9,5,5);Line(10,-4,9,5,5);Line(-9,5,0,10,6);Line(9,5,0,10,6);Pill(0,0,11,3);break;
            case Glyph.Face: Pill(0,-1,21,24,10);Pill(0,0,27,7);break;
            case Glyph.Pants: Pill(0,-8,20,9,2);Line(-5,-4,-7,10,8);Line(5,-4,7,10,8);break;
            case Glyph.Check: Line(-11,0,-4,7,5);Line(-4,7,12,-9,5);break;
            case Glyph.Zoom: Round(new Rect(-13,-13,21,21),c,11);Round(new Rect(-9,-9,13,13),ocean,7);
                Line(5,5,13,13,4);Pill(-2.5f,-2.5f,8,2);if(!closeUp)Pill(-2.5f,-2.5f,2,8);break;
            case Glyph.Reset: Line(-13,-4,-5,-11);Line(-13,-4,-5,3);Line(-12,-4,5,-4);
                Line(5,-4,11,2);Line(11,2,5,9);Line(5,9,-4,9);break;
            case Glyph.Dice: Pill(0,0,26,26,6);
                for(int i=-1;i<=1;i++)Round(new Rect(i*7-2,i*7-2,4,4),ocean);break;
        }
        GUI.matrix=old;
    }

    bool Tap(Rect r)
    {
        if(!GUI.Button(r,GUIContent.none,GUIStyle.none))return false;
        Chime(1.15f);
        return true;
    }

    bool ActionButton(float x,float y,float w,float h,int tone,string text)
        => Gloss(new Rect(x-w/2,y,w,h),tone,text);

    static readonly float[] StripTop={25,340,650,953};
    static readonly float[] StripBottom={337,647,950,1253};
    bool Gloss(Rect area,int tone,string title,Glyph? icon=null)
    {
        var r=area;
        bool over=r.Contains(Event.current.mousePosition);
        if(over){r=Pad(r,2);r.y+=Input.GetMouseButton(0)?3:-2;}
        // The source atlas has transparent margins between its four horizontal strips.
        GUI.DrawTextureWithTexCoords(Pad(r,3),buttons,new Rect(0,1-StripBottom[tone]/1254f,1,(StripBottom[tone]-StripTop[tone])/1254f));
        Color tint=tone<2?ink:Color.white;
        if(icon.HasValue)Icon(icon.Value,r.x+r.height*.87f,r.center.y,r.height*.43f,tint);
        float margin=icon.HasValue?r.height*1.12f:14;
        var label=new Rect(r.x+margin,r.y,r.width-margin-(icon.HasValue?r.height*.56f:14),r.height);
        Type(label,title,(int)(area.height*.405f),tint,display);
        return Tap(area);
    }

    void FrontPage(float x,float y)
    {
        if(Gloss(new Rect(x-195,y-70,390,86),0,"PLAY",Glyph.Play))Launch();
        if(Gloss(new Rect(x-190,y+35,380,75),1,"CUSTOMIZE",Glyph.Shirt)){
            page=Page.Wardrobe;
            selectedRow=0;
            turning=false;
        }
        if(Gloss(new Rect(x-186,y+129,372,71),2,"LOBBY",Glyph.Friends))OpenLobby();
        if(Gloss(new Rect(x-186,y+219,372,71),2,"SETTINGS",Glyph.Audio))page=Page.Sound;
        var exit=new Rect(x-74,y+314,148,44);
        Skin(exit,2);
        var tint=exit.Contains(Event.current.mousePosition)?sun:foam;
        Icon(Glyph.Exit,x-37,exit.center.y,21,tint);
        Type(new Rect(x-20,exit.y,72,44),"EXIT",18,tint,display);
        if(Tap(exit)){
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
            #else
            Application.Quit();
            #endif
        }
    }

    void SoundGui(float x,float y)
    {
        Medal(new Rect(x-39,y-29,78,78),3);
        Type(new Rect(x-154,y+51,242,36),"Master volume",23,Color.white,display,TextAnchor.MiddleLeft);
        Type(new Rect(x+64,y+51,90,36),Mathf.RoundToInt(volume*100)+"%",23,sun,display,TextAnchor.MiddleRight);
        var slider=new Rect(x-150,y+96,300,42);
        var e=Event.current;
        if(e.type==EventType.MouseDown && slider.Contains(e.mousePosition))dragging=true;
        if(dragging && (e.type==EventType.MouseDown||e.type==EventType.MouseDrag)){
            volume=AudioListener.volume=Mathf.Clamp01((e.mousePosition.x-slider.x)/slider.width);
            PlayerPrefs.SetFloat("VV.Volume",volume);
        }
        if(e.rawType==EventType.MouseUp && dragging){dragging=false;PlayerPrefs.Save();Chime(1.4f);}
        Round(new Rect(slider.x,slider.y+13,300,16),ink);
        Round(new Rect(slider.x,slider.y+13,300*volume,16),pool);
        Round(new Rect(slider.x+300*volume-15,slider.y+6,30,30),Color.white,15);
        Round(new Rect(slider.x+300*volume-10,slider.y+11,20,20),sun,10);
        if(ActionButton(x,y+169,254,60,0,"BACK")){PlayerPrefs.Save();page=Page.Home;}
    }

    void HomeGui()
    {
        GUI.depth=-150;
        var old=GUI.matrix;
        float scale=MenuScale;
        GUI.matrix=Matrix4x4.Scale(V(scale,scale,1));
        float w=Screen.width/scale,h=Screen.height/scale;
        float x=Mathf.Max(277,w*.255f),y=h/2;
        if(page==Page.Fly){
            float border=40*Mathf.Sin(Mathf.Clamp01(fly)*Mathf.PI);
            Bar(new Rect(0,0,w,border),Color.black);Bar(new Rect(0,h-border,w,border),Color.black);
        }else{
            GUI.DrawTexture(new Rect(0,0,x*2.3f,h),shade);
            if(page==Page.Wardrobe)WardrobeGui(x,y,w);
            else{
                GUI.DrawTexture(new Rect(x-223,y-359+4*Mathf.Sin(Time.unscaledTime*1.7f),446,260),logo,ScaleMode.ScaleToFit);
                if(page==Page.Home){
                    FrontPage(x,y);
                    if(savedUntil>Time.unscaledTime){
                        var badge=new Rect(w*PreviewX-105,y+302,210,46);
                        Skin(badge,2);
                        Icon(Glyph.Check,badge.x+28,badge.center.y,22,mint);
                        Type(new Rect(badge.x+43,badge.y,151,46),"Outfit saved",20,Color.white,display);
                    }
                }else{
                    Panel(new Rect(x-211,y-73,422,343));
                    if(page==Page.Sound)SoundGui(x,y);
                    else LobbyGui(x,y);
                }
            }
        }
        GUI.matrix=old;
    }

    bool SmallButton(Rect r,Glyph glyph,string label=null)
    {
        bool over=r.Contains(Event.current.mousePosition);
        Round(r,over?pool:new Color(.11f,.25f,.36f),12);
        Color tint=over?ink:Color.white;
        Icon(glyph,label==null?r.center.x:r.x+25,r.center.y,23,tint);
        if(label!=null)Type(new Rect(r.x+42,r.y,r.width-50,r.height),label,17,tint,display);
        return Tap(r);
    }

    void WardrobeGui(float x,float y,float w)
    {
        float left=x-237, hero=w*PreviewX;
        Panel(new Rect(left,y-365,474,730));
        Icon(Glyph.Shirt,left+44,y-314,39,pool);
        Type(new Rect(left+76,y-345,177,60),"WARDROBE",28,Color.white,display,TextAnchor.MiddleLeft);
        if(SmallButton(new Rect(left+261,y-337,98,46),Glyph.Dice,"Mix")){
            for(int i=0;i<draft.Length;i++)draft[i]=Random.Range(i<Face?0:1,Counts[i]+1);
            previewRig.Wear(draft);
        }
        if(SmallButton(new Rect(left+366,y-337,94,46),Glyph.Reset,"Reset")){
            Original.CopyTo(draft,0);
            previewRig.Wear(draft);
        }
        for(int i=0;i<draft.Length;i++){
            var row=new Rect(left+19,y-266+i*74,436,65);
            bool active=selectedRow==i;
            if(active)Round(Pad(row,2),pool,16);
            Round(row,active?new Color(.06f,.26f,.35f):new Color(.047f,.17f,.275f),14);
            float cy=row.center.y;
            Icon(WardrobeIcons[i],left+51,cy,27,active?sun:pool);
            Type(new Rect(left+77,row.y,147,row.height),Categories[i],22,Color.white,display,TextAnchor.MiddleLeft);
            if(SmallButton(new Rect(left+229,cy-23,46,46),Glyph.Left))ChoosePart(i,-1);
            if(SmallButton(new Rect(left+398,cy-23,46,46),Glyph.Right))ChoosePart(i,1);
            string item=draft[i]==0?"None":i==Hair && draft[Hat]!=0?"Under hat":
                        i==3 && draft[i]==5?"Beard":draft[i].ToString("00")+" / "+Counts[i].ToString("00");
            Type(new Rect(left+277,row.y,119,row.height),item,20,active?sun:Color.white,display);
        }
        if(Gloss(new Rect(left+22,y+265,163,65),2,"BACK"))CloseWardrobe(false);
        if(Gloss(new Rect(left+198,y+265,253,65),0,"SAVE",Glyph.Check))CloseWardrobe(true);

        var controls=new Rect(hero-180,y+299,360,64);
        Skin(controls,2);
        if(SmallButton(new Rect(controls.x+9,controls.y+9,46,46),Glyph.Left))spin-=35;
        if(SmallButton(new Rect(controls.x+230,controls.y+9,46,46),Glyph.Right))spin+=35;
        if(SmallButton(new Rect(controls.x+302,controls.y+9,48,46),Glyph.Zoom))closeUp=!closeUp;
        Type(new Rect(controls.x+57,controls.y,171,64),"Drag to rotate",19,Color.white,display);
        var e=Event.current;
        if(e.type==EventType.MouseDown && e.button==0 && e.mousePosition.x>x+244 && !controls.Contains(e.mousePosition))turning=true;
        if(e.rawType==EventType.MouseUp)turning=false;
        if(turning && e.type==EventType.MouseDrag)spin-=e.delta.x*.52f;
    }
}
