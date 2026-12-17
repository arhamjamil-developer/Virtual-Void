using UnityEngine;

public partial class ParkGames
{
    sealed class Visitor{
        public Transform root;
        public Vector3 start;
        public Transform[] arm=new Transform[2],elbow=new Transform[2],hand=new Transform[2],
           hip=new Transform[2],knee=new Transform[2],foot=new Transform[2];
        public bool spectator;
    }
    readonly Visitor[] visitors=new Visitor[30];
    void SpawnVisitors(){
        var extra=Resources.LoadAll<GameObject>("VirtualVibes/Visitors");
        int count=people.Length;
        System.Array.Resize(ref people,count+extra.Length);
        extra.CopyTo(people,count);
        for(int i=0;i<visitors.Length;i++){
            var v=visitors[i]=new Visitor{spectator=i<20};
            float t=(i/5)*.25f+(i%5-2)*.008f;
            var outside=(Course(t)-V(53,.04f,-24)).normalized;
            var p=Course(t)+outside*3.65f;
            if(i>=20)p=V(i%2==0?45.8f:48.2f,.09f,6+(i-20)*3.45f);
            v.start=p;
            var r=v.root=Person((i*3+i/5)%people.Length,p,0,false);
            r.name=v.spectator?"Cycle supporter":"Park walker";
            if(v.spectator)r.LookAt(Course(t));
            for(int k=0;k<2;k++){
                string s=sides[k];
                v.arm[k]=Bone(r,s+"UpperArm");v.elbow[k]=Bone(r,s+"LowerArm");v.hand[k]=Bone(r,s+"Palm");
                v.hip[k]=Bone(r,s+"UpperLeg");v.knee[k]=Bone(r,s+"LowerLeg");v.foot[k]=Bone(r,s+"Foot");
            }
        }
    }
    void AnimatePark(){
        float now=Time.time;
        for(int i=0;i<visitors.Length;i++){
            var v=visitors[i];var r=v.root;
            bool cheer=v.spectator&&mode==Mode.Race;
            float f=now*(5+i%3)+i*4;
            if(v.spectator){
                r.position=v.start+Vector3.up*(cheer?.13f*Mathf.Max(0,Mathf.Sin(f)):.007f*Mathf.Sin(f));
            }else{
                float path=now*.31f+i*.45f;
                r.position=v.start+V(.15f*Mathf.Cos(path),.022f*Mathf.Abs(Mathf.Sin(f)),3.3f*Mathf.Sin(path));
                r.rotation=Quaternion.LookRotation(V(-.15f*Mathf.Sin(path),0,3.3f*Mathf.Cos(path)));
            }
            for(int k=0;k<2;k++){
                if(!v.hand[k]||!v.foot[k])continue;
                int sign=2*k-1;
                float swing=v.spectator?0:sign*.18f*Mathf.Sin(f);
                Aim(v.arm[k],v.elbow[k],r.TransformPoint(cheer?V(sign*.39f,1.6f,.07f):V(sign*.26f,.89f,-swing)));
                Aim(v.elbow[k],v.hand[k],r.TransformPoint(cheer?V(sign*(.22f+.26f*Mathf.Cos(f)),1.96f,.18f):V(sign*.27f,.63f,.06f-swing)));
                Aim(v.hip[k],v.knee[k],r.TransformPoint(V(sign*.105f,.49f,swing)));
                Aim(v.knee[k],v.foot[k],r.TransformPoint(V(sign*.105f,.06f,swing*.95f)));
            }
        }
    }
}
