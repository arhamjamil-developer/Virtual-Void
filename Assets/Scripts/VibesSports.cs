using UnityEngine;

public partial class ParkGames
{
    static readonly float[] dx={78,198,300,402,522};
    float nextPress,feedbackUntil,finishAt;
    int cue,streak;
    string feedback,raceResult;
    bool resolved;
    void Ready(){
        clock=-3;cue=4;nextPress=0;feedbackUntil=0;streak=0;resolved=false;raceResult="";
    }
    void MatchClock(){
        int beat=Mathf.Max(0,Mathf.CeilToInt(-clock));
        if(beat<cue){cue=beat;Chime(beat==0?2:.85f);}
    }
    void DuelStep(float dt){
        if(resolved){if(clock>=finishAt)Finish(feedback);return;}
        if(clock<0)return;
        needle=Mathf.PingPong(clock*(.68f+round*.16f),1);
        score-=dt*(.071f+.024f*round);
        if(clock>=nextPress&&(Input.GetMouseButtonDown(0)||Input.GetKeyDown(KeyCode.Space))){
            float err=Mathf.Abs(needle-.5f);
            bool gold=err<=.1f,good=err<=.24f;
            streak=gold?streak+1:0;
            score+=gold?.31f+Mathf.Min(streak,3)*.035f:good?.13f:-.24f;
            feedback=gold?"PERFECT   x"+streak:good?"GOOD PUSH":"MISS";
            feedbackUntil=clock+.48f;nextPress=clock+.32f;
            if(gold)Burst(spots[round+2]+V(0,1,-1.2f));
            Chime(gold?1.7f:good?1.2f:.48f);
        }
        if(Mathf.Abs(score)>=1){
            score=Mathf.Sign(score);resolved=true;finishAt=clock+1.25f;
            feedback=score>0?"PIN!  YOU WIN":"PINNED  -  TRY AGAIN";
            Chime(score>0?2:.5f);
        }
    }
    int Rank()=>1+(progress[1]>progress[0]?1:0)+(progress[2]>progress[0]?1:0);
    string Timer(float t)=>Mathf.Max(0,t).ToString("00.00")+" s";
    void RaceEnd(){
        resolved=true;finishAt=clock+3;
        Burst(cycles[0].position+Vector3.up,true);
        float best=PlayerPrefs.GetFloat("VV.Best",float.MaxValue);
        raceResult=(Rank()==1?"1ST":Rank()==2?"2ND":"3RD")+"   /   "+Timer(clock);
        if(clock<best){PlayerPrefs.SetFloat("VV.Best",clock);PlayerPrefs.Save();raceResult+="   NEW BEST";}
        Chime(Rank()==1?2:.75f);
    }
    void MatchGui(){
        var old=GUI.matrix;
        float scale=Mathf.Min(Screen.height/800f,Screen.width/1000f);
        GUI.matrix=Matrix4x4.Scale(V(scale,scale,1));
        float x=Screen.width/(2*scale),y=Screen.height/scale;
        bool duel=mode==Mode.Duel;
        if(clock<.65f&&!resolved){
            Skin(new Rect(x-134,y*.217f,268,78),clock<0?2:0);
            TextAt(new Rect(x-134,y*.217f,268,78),clock<0?Mathf.CeilToInt(-clock).ToString():"GO!",43,clock<0?Color.white:ink);
        }
        if(duel){
            Panel(new Rect(x-260,18,520,83));
            Medal(new Rect(x-243,28,58,58),0);
            TextAt(new Rect(x-188,24,410,32),"RIVAL                 PIN POWER                 YOU",17,Color.white);
            Round(new Rect(x-186,61,404,20),palette[2]);
            float split=202*(1+Mathf.Clamp(score,-1,1));
            Round(new Rect(x-186,61,split,20),mint);
            Round(new Rect(x-192+split,55,12,32),Color.white);
            Panel(new Rect(x-339,y-173,678,153));
            TextAt(new Rect(x-330,y-166,660,42),clock<0?"Fill the bar to the right to pin your rival":"Press SPACE or click when the marker hits GOLD",22,sun);
            float left=x-300;
            Round(new Rect(left,y-115,600,39),palette[2]);
            Bar(new Rect(left+156,y-115,288,39),palette[0]);
            Bar(new Rect(left+240,y-115,120,39),sun);
            for(int k=0;k<5;k++){

                TextAt(new Rect(left+dx[k]-50,y-115,100,39),k==2?"GOLD":k%2==0?"MISS":"GOOD",15,k==2?ink:Color.white);
            }
            Round(new Rect(left+needle*600-9,y-125,18,59),ink);
            Round(new Rect(left+needle*600-5,y-122,10,53),Color.white);
            TextAt(new Rect(x-300,y-67,600,37),"TABLE "+(round+1)+"      /      "+Mathf.RoundToInt(50+score*50)+"% POWER      /      ESC TO LEAVE",16,Color.white);
            if(resolved||clock>0&&clock<feedbackUntil){
                Skin(new Rect(x-179,y-256,358,72),resolved?(score>0?0:3):feedback=="MISS"?3:1);
                TextAt(new Rect(x-179,y-256,358,72),feedback,25,ink);
            }
        }else{
            Panel(new Rect(x-258,19,516,93));
            Medal(new Rect(x-248,29,72,67),1);
            TextAt(new Rect(x-169,25,402,37),"PLACE "+Rank()+"/3     "+Timer(resolved?finishAt-3:clock)+"     "+Mathf.RoundToInt(speed*3.6f)+" km/h",21,Color.white);
            Round(new Rect(x-158,72,380,17),new Color(.14f,.24f,.39f));
            Round(new Rect(x-158,72,380*Mathf.Clamp01(progress[0]),17),mint);
            for(int i=1;i<3;i++)Round(new Rect(x-161+380*Mathf.Clamp01(progress[i]),68,7,25),sun);
            float best=PlayerPrefs.GetFloat("VV.Best",0);
            if(clock>45&&!resolved)TextAt(new Rect(x-180,113,360,48),Mathf.CeilToInt(60-clock)+" seconds left",23,sun);
            Skin(new Rect(x-265,y-90,530,63),2);
            TextAt(new Rect(x-265,y-90,530,63),"W  Pedal     A / D  Steer     ESC  Leave"+(best>0?"     Best "+Timer(best):""),18,Color.white);
            if(resolved){
                Panel(new Rect(x-240,y*.36f,480,158));
                Medal(new Rect(x-44,y*.36f+8,88,88),2);
                TextAt(new Rect(x-235,y*.36f+93,470,52),raceResult,25,sun);
            }
        }
        GUI.matrix=old;
    }
}
