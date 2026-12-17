using UnityEngine;
using Invector.vCharacterController;

public partial class ParkGames
{
    // Use round health so Invector's solo death/scene restart cannot close the room.
    const float Reach = 2.35f;
    byte hostHP=100, guestHP=100;
    uint swing, seenSwing;
    float nextPunch, nextRemotePunch, ownContact, peerContact, peerPunchUntil;
    float knockoutAt, hurtUntil, hitUntil, safeUntil, rehostDeadline;
    string pendingRoom;
    bool guarding;

    bool Fighting => link!=null && link.Started && partner;
    bool CanFight => Fighting && page==Page.Playing && mode==Mode.Walk && !InRoom
        && !MissionMapOpen && knockoutAt==0 && Time.unscaledTime>=safeUntil;
    int MyHP => link.Host ? hostHP : guestHP;
    int OtherHP => link.Host ? guestHP : hostHP;

    void ResetFight()
    {
        if(knockoutAt!=0 && input) input.SetLockAllInput(false);
        hostHP=guestHP=100;
        swing=seenSwing=0;
        knockoutAt=hurtUntil=hitUntil=nextPunch=nextRemotePunch=ownContact=peerContact=peerPunchUntil=0;
        safeUntil=Time.unscaledTime+1;
        guarding=false;
        pendingRoom=null;
    }

    // A monotonically increasing attack id survives lost/duplicate pose packets.
    bool Punch()
    {
        if(!CanFight || guarding || Time.unscaledTime<nextPunch) return false;
        if(input is vMeleeCombatInput melee)
        {
            if(melee.cc.isDead || melee.cc.isRolling || melee.cc.customAction || melee.cc.currentStamina<=0) return false;
            melee.TriggerWeakAttack();
        }
        swing++;
        nextPunch=Time.unscaledTime+.7f;
        if(link.Host) ownContact=Time.unscaledTime+.17f;
        return true;
    }

    void FightInput()
    {
        guarding=CanFight && Input.GetMouseButton(1) && Time.unscaledTime>=nextPunch-.26f;
        if(CanFight && Input.GetMouseButtonDown(0)) Punch();
    }

    void ResolveContact(bool byHost)
    {
        // Only the host can resolve a hit. Both sides must be in outdoor free roam.
        if(!CanFight || !link.Remote.canFight || hostHP==0 || guestHP==0) return;
        var delta=link.Remote.position-player.position;
        if(Mathf.Abs(delta.y)>1.25f || delta.sqrMagnitude>Reach*Reach) return;
        var chest=player.position+Vector3.up*1.15f;
        if(Physics.Linecast(chest,chest+delta,out var obstruction,~0,QueryTriggerInteraction.Ignore)
            && !obstruction.transform.IsChildOf(player)) return;

        delta.y=0;
        var forward=Quaternion.Euler(0,link.Remote.yaw,0)*Vector3.forward;
        bool facingHost=Vector3.Dot(forward,-delta.normalized)>.35f;
        bool facingGuest=Vector3.Dot(player.forward,delta.normalized)>.35f;
        if(byHost)
        {
            if(!facingGuest || (link.Remote.guarding && facingHost)) return;
            guestHP-=25;
        }
        else
        {
            if(!facingHost || (guarding && facingGuest)) return;
            hostHP-=25;
        }
    }

    void FightStep()
    {
        if(!Fighting) return;
        float now=Time.unscaledTime;
        if(knockoutAt>0)
        {
            if(input && input.cc && body && !body.isKinematic) input.cc.StopCharacter();
            // Keep broadcasting the final score. The guest echoes it so the
            // original host can release the code before the survivor rebinds it.
            bool echoed=link.Remote.hostHP==hostHP && link.Remote.guestHP==guestHP;
            float hold=link.Host ? (echoed ? 1.4f : 3f) : 1.9f;
            if(now>=knockoutAt+hold) EndFight();
            return;
        }

        int beforeMine=MyHP, beforeOther=OtherHP;
        if(link.Remote.swing!=seenSwing)
        {
            seenSwing=link.Remote.swing;
            if(link.Remote.canFight && now>=nextRemotePunch)
            {
                nextRemotePunch=now+.58f;
                peerPunchUntil=now+.46f;
                if(link.Host) peerContact=now+.17f;
            }
        }
        if(link.Host)
        {
            if(ownContact>0 && now>=ownContact){ownContact=0; ResolveContact(true);}
            if(peerContact>0 && now>=peerContact){peerContact=0; ResolveContact(false);}
        }
        else
        {
            hostHP=link.Remote.hostHP;
            guestHP=link.Remote.guestHP;
        }

        if(MyHP<beforeMine){hurtUntil=now+.32f;Chime(.55f);}
        if(OtherHP<beforeOther){hitUntil=now+.32f;Chime(1.32f);Burst(partner.position+Vector3.up*1.12f);}
        if(hostHP>0 && guestHP>0) return;
        if(mode!=Mode.Walk) Finish("");
        knockoutAt=now;
        if(input) input.SetLockAllInput(true);
    }

    void EndFight()
    {
        bool lost=MyHP==0;
        var code=link.Code;
        link.CloseRound();
        LeaveLobby();
        if(lost)
        {
            OpenHome();
            OpenLobby();
            invite=code;
            lobbyHint="Knocked out. Rejoin when ready.";
            enteringCode=focusCode=true;
            return;
        }
        pendingRoom=code;
        rehostDeadline=Time.unscaledTime+5;
        ReopenRoom();
    }

    void ReopenRoom()
    {
        try
        {
            link=new ParkLink(pendingRoom,true);
            backgroundBefore=Application.runInBackground;
            Application.runInBackground=true;
            pendingRoom=null;
            PauseCompanions();
            notice="You won! Your opponent can rejoin.";
            until=Time.time+4;
        }
        catch(System.Net.Sockets.SocketException)
        {
            if(Time.unscaledTime<rehostDeadline) return;
            pendingRoom=null;
            notice="Room unavailable. Create a new lobby.";
            until=Time.time+6;
        }
    }

    void PartnerCombatPose(ParkLink.Pose state)
    {
        float now=Time.unscaledTime;
        if(knockoutAt!=0 && OtherHP==0)
        {
            float fall=Mathf.SmoothStep(0,1,(now-knockoutAt)/.6f);
            partner.rotation=Quaternion.Euler(-83*fall,state.yaw,0);
            return;
        }
        if(peerPunchUntil>now)
        {
            float reach=Mathf.Sin(Mathf.PI*(peerPunchUntil-now)/.46f);
            var elbow=Bone(partner,"R_LowerArm");
            Aim(Bone(partner,"R_UpperArm"),elbow,partner.TransformPoint(V(.34f,1.05f+.24f*reach,.4f)));
            Aim(elbow,Bone(partner,"R_Palm"),partner.TransformPoint(V(.1f,1.42f,.36f+.62f*reach)));
        }
        else if(state.guarding)
        {
            foreach(var side in sides)
            {
                float s=side=="R_"?1:-1;
                var elbow=Bone(partner,side+"LowerArm");
                Aim(Bone(partner,side+"UpperArm"),elbow,partner.TransformPoint(V(.23f*s,1.05f,.3f)));
                Aim(elbow,Bone(partner,side+"Palm"),partner.TransformPoint(V(.14f*s,1.61f,.4f)));
            }
        }
    }

    void FightGui()
    {
        if(link==null)return;
        if(!partner && link.Host)
        {
            Label(Screen.width*.5f,65,"Room  "+link.Code+"    /    Waiting for rejoin",340);
            return;
        }
        if(!Fighting || mode!=Mode.Walk || MissionMapOpen || InRoom)return;
        float x=Screen.width*.5f,y=Screen.height*.5f;
        if(knockoutAt!=0)
        {
            Panel(new Rect(x-178,y-64,356,128));
            TextAt(new Rect(x-166,y-51,332,52),MyHP==0?"KNOCKED OUT":"VICTORY",31,MyHP==0?sun:mint);
            TextAt(new Rect(x-166,y+6,332,40),MyHP==0?"Leaving the lobby...":"Keeping your room open",17,Color.white);
            return;
        }
        if(Time.unscaledTime<hurtUntil)
            Bar(new Rect(0,0,Screen.width,Screen.height),new Color(1,.05f,.02f,.19f));
        if(Time.unscaledTime<hitUntil) TextAt(new Rect(x-60,y-56,120,40),"-25",23,sun);
        if((partner.position-player.position).sqrMagnitude<42)
            Label(x,Screen.height-114,guarding?"BLOCKING":"Left click   Punch     /     Right click   Block",360);
    }
}
