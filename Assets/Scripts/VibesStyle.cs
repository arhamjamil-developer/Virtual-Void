using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using System.Collections.Generic;

public partial class ParkGames
{
    Font square,narrow;
    Slider healthMeter,energyMeter;
    readonly List<CanvasGroup> muted=new();
    readonly List<MeshRenderer> waterTiles=new();
    Material water,originalWater,sparks,beacon;
    Volume grading;
    ParticleSystem flecks;
    Transform signal;
    UniversalAdditionalCameraData cameraData;
    bool postBefore,hadFog;
    Color fogBefore;
    float densityBefore;
    FogMode fogModeBefore;

    void InitStyle(){
        square=Resources.Load<Font>("VirtualVibes/Type/Kenney Future Square");
        narrow=Resources.Load<Font>("VirtualVibes/Type/Kenney Future Narrow");
        cameraData=cam.GetUniversalAdditionalCameraData();
        postBefore=cameraData.renderPostProcessing;
        cameraData.renderPostProcessing=true;
        grading=new GameObject("Park daylight",typeof(Volume)).GetComponent<Volume>();
        grading.transform.SetParent(transform);
        grading.isGlobal=true;grading.priority=90;
        var grade=grading.profile.Add<ColorAdjustments>();
        grade.contrast.Override(7);grade.saturation.Override(13);grade.postExposure.Override(.13f);
        var bloom=grading.profile.Add<Bloom>();
        bloom.threshold.Override(1.15f);bloom.intensity.Override(.15f);bloom.scatter.Override(.57f);
        var falloff=grading.profile.Add<Vignette>();
        falloff.intensity.Override(.17f);falloff.smoothness.Override(.48f);
        hadFog=RenderSettings.fog;fogBefore=RenderSettings.fogColor;
        densityBefore=RenderSettings.fogDensity;fogModeBefore=RenderSettings.fogMode;
        RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;
        RenderSettings.fogColor=new Color(.73f,.86f,.93f);RenderSettings.fogDensity=.0067f;
        var surface=GameObject.Find("Plane");
        var shore=Resources.Load<Shader>("VirtualVibes/Coast");
        if(surface&&shore&&shore.isSupported){
            originalWater=surface.GetComponent<MeshRenderer>().sharedMaterial;
            water=new Material(shore);
            for(int i=0;i<8;i++){
                var tile=GameObject.Find(i==0?"Plane":"Plane ("+i+")");
                if(tile&&tile.TryGetComponent<MeshRenderer>(out var r)&&r.sharedMaterial==originalWater){
                    waterTiles.Add(r);r.sharedMaterial=water;
                }
            }
        }
        var signalShader=Resources.Load<Shader>("VirtualVibes/Spark");
        if(!signalShader||!signalShader.isSupported)return;
        beacon=new Material(signalShader);beacon.SetFloat("_Ring",1);
        sparks=new Material(signalShader);
        signal=new GameObject("Destination pulse",typeof(MeshFilter),typeof(MeshRenderer)).transform;
        signal.SetParent(transform);
        signal.GetComponent<MeshFilter>().sharedMesh=transform.Find("Walk").GetComponent<MeshFilter>().sharedMesh;
        var sr=signal.GetComponent<MeshRenderer>();sr.sharedMaterial=beacon;
        sr.shadowCastingMode=ShadowCastingMode.Off;
        signal.gameObject.SetActive(false);
        flecks=new GameObject("Victory sparks").AddComponent<ParticleSystem>();
        flecks.transform.SetParent(transform);flecks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=flecks.main;main.playOnAwake=false;main.loop=false;
        main.simulationSpace=ParticleSystemSimulationSpace.World;main.gravityModifier=.69f;main.maxParticles=150;
        var emission=flecks.emission;emission.enabled=false;
        var shape=flecks.shape;shape.enabled=false;
        var size=flecks.sizeOverLifetime;size.enabled=true;
        size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,1,1,0));
        flecks.GetComponent<ParticleSystemRenderer>().sharedMaterial=sparks;
    }
    void Burst(Vector3 p,bool big=false){
        if(!flecks)return;
        for(int i=0;i<(big?84:21);i++){
            float angle=i*2.4f;
            float rad=(big?3:1.4f)*(.3f+.7f*(i%9)/8f);
            var e=new ParticleSystem.EmitParams{position=p,velocity=V(Mathf.Sin(angle)*rad,1.1f+(i%7)*(big?.7f:.32f),Mathf.Cos(angle)*rad),
                startColor=i%3==0?mint:i%3==1?sun:Color.white,startLifetime=big?1.45f:.74f,startSize=big?.15f:.085f};
            flecks.Emit(e,1);
        }
    }
    void StyleStep(){
        if(!healthMeter&&Time.frameCount%20==0){
            foreach(var s in FindObjectsByType<Slider>(FindObjectsSortMode.None)){
                if(s.name=="health")healthMeter=s;
                if(s.name=="stamina")energyMeter=s;
            }
            if(healthMeter&&energyMeter){
                foreach(var t in healthMeter.transform.root.GetComponentsInChildren<Transform>(true)){
                    if(t==healthMeter.transform||t==energyMeter.transform||t.name=="HeartIcon"||t.name=="BoltIcon"||t.name=="PlayerPortrait"||t.name=="LevelBadge"||t.name=="AvatarImage"){
                        if(t.GetComponent<CanvasGroup>())continue;
                        var g=t.gameObject.AddComponent<CanvasGroup>();g.alpha=0;g.blocksRaycasts=false;muted.Add(g);
                    }
                }
            }
        }
        if(!signal)return;
        Vector3? destination=Gathering||Searching||mode==Mode.Flag?MapGoal:
            mode==Mode.Walk&&station>=0&&station<8?spots[station]:null;
        bool show=page==Page.Playing&&destination.HasValue;
        if(signal.gameObject.activeSelf!=show)signal.gameObject.SetActive(show);
        if(!show)return;
        signal.position=destination.Value+Vector3.up*.086f;
        signal.localScale=Vector3.one*(Gathering?.34f:.19f);
        beacon.SetColor("_Tint",Searching?sun:mint);
    }
    void VitalGui(){
        if(!healthMeter||!energyMeter||mode!=Mode.Walk&&mode!=Mode.Flag||MissionMapOpen)return;
        var old=GUI.matrix;
        float s=Mathf.Min(Screen.width/1220f,Screen.height/800f);
        GUI.matrix=Matrix4x4.Scale(V(s,s,1));
        var panel=new Rect(22,21,264,89);
        Panel(panel);
        for(int j=0;j<2;j++){
            float ratio=j==0?(Fighting?MyHP*.01f:healthMeter.normalizedValue):energyMeter.normalizedValue;
            float y=32+35*j;
            Type(new Rect(36,y,201,19),j==0?"HEALTH":"STAMINA",13,Color.white,narrow,TextAnchor.MiddleLeft);
            Type(new Rect(218,y,54,19),Mathf.RoundToInt(ratio*100).ToString(),14,Color.white,narrow,TextAnchor.MiddleRight);
            Bar(new Rect(36,y+22,236,6),new Color(.16f,.22f,.31f));
            Bar(new Rect(36,y+22,236*ratio,6),j==0?new Color(1,.34f,.32f):mint);
            for(int k=1;k<10;k++)Bar(new Rect(36+k*23.6f,y+22,2,6),ink);
        }
        GUI.matrix=old;
    }
    void ReleaseStyle(){
        foreach(var g in muted)if(g)Destroy(g);
        foreach(var tile in waterTiles)if(tile)tile.sharedMaterial=originalWater;
        if(cameraData)cameraData.renderPostProcessing=postBefore;
        if(water)Destroy(water);if(sparks)Destroy(sparks);if(beacon)Destroy(beacon);
        if(grading){
            RenderSettings.fog=hadFog;RenderSettings.fogColor=fogBefore;
            RenderSettings.fogDensity=densityBefore;RenderSettings.fogMode=fogModeBefore;
        }
    }
}
