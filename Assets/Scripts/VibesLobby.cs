using UnityEngine;

public partial class ParkGames
{
    ParkLink link;
    Transform partner, partnerBike;
    Vector3 parkSpawn, partnerVelocity, standingHips;
    Quaternion parkFacing;
    bool enteringCode, focusCode, backgroundBefore;
    float waveUntil, copiedUntil;
    string invite = "", lobbyHint = "";
    GUIStyle codeStyle;

    public Vector3? PartnerPosition => partner ? partner.position : null;

    // The two Invector followers normally close in on the local player. The
    // partner or the mission team takes their place until solo free roam resumes.
    readonly System.Collections.Generic.List<GameObject> restingCompanions = new();
    void PauseCompanions()
    {
        if (restingCompanions.Count != 0) return;
        foreach (var npc in FindObjectsByType<Invector.vCharacterController.AI.vSimpleMeleeAI_Companion>(FindObjectsSortMode.None))
        {
            if (!npc.isActiveAndEnabled) continue;
            restingCompanions.Add(npc.gameObject);
            npc.gameObject.SetActive(false);
        }
    }

    void ResumeCompanions()
    {
        foreach (var npc in restingCompanions)
            if (npc) npc.SetActive(true);
        restingCompanions.Clear();
    }

    void OpenLobby()
    {
        page = Page.Lobby;
        enteringCode = false;
        invite = lobbyHint = "";
    }

    void LeaveLobby()
    {
        ResetFight();
        if (link != null)
        {
            link.Dispose();
            link = null;
            Application.runInBackground = backgroundBefore;
        }
        if (partner)
        {
            bones.Remove(partner);
            Destroy(partner.gameObject);
            partner = null;
        }
        if (partnerBike) Destroy(partnerBike.gameObject);
        partnerBike = null;
        if (mode != Mode.Hunt) ResumeCompanions();
        partnerVelocity = Vector3.zero;
        waveUntil = copiedUntil = 0;
    }

    void LobbyBack()
    {
        GUIUtility.keyboardControl = 0;
        if (link != null || enteringCode)
        {
            LeaveLobby();
            OpenLobby();
        }
        else page = Page.Home;
    }

    void ConnectLobby(bool create)
    {
        if (link != null) return;
        if (!create && !ParkLink.Valid(ParkLink.Normalize(invite)))
        {
            lobbyHint = "Use six letters or numbers from the host.";
            focusCode = true;
            return;
        }
        try
        {
            link = new ParkLink(create ? null : invite);
            backgroundBefore = Application.runInBackground;
            Application.runInBackground = true;
            GUIUtility.keyboardControl = 0;
            lobbyHint = "";
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Lobby setup failed. " + e.Message);
            lobbyHint = "Cannot open lobby. Check your network.";
        }
    }

    void LobbyGui(float x, float y)
    {
        void Line(float top, string text, int size, Color color) =>
            TextAt(new Rect(x-185,y+top,370,36),text,size,color);
        Line(-43,link == null ? (enteringCode ? "ADD CODE" : "LOBBY") :
            (link.Host ? "YOUR LOBBY" : "JOIN LOBBY"),25,mint);
        if (link == null)
        {
            if (!enteringCode)
            {
                Line(-3,lobbyHint.Length > 0 ? lobbyHint : "2 players    /    Same PC or local network",16,Color.white);
                if (ActionButton(x,y+42,328,55,1,"CREATE LOBBY")) ConnectLobby(true);
                if (ActionButton(x,y+107,328,55,2,"ADD CODE"))
                {
                    enteringCode = focusCode = true;
                    lobbyHint = "";
                }
            }
            else
            {
                Line(-3,lobbyHint.Length > 0 ? lobbyHint : "Enter the host's six-character code",16,Color.white);
                if(codeStyle==null){
                    codeStyle = new GUIStyle(GUI.skin.textField) {
                        alignment=TextAnchor.MiddleCenter, font=display, fontSize=30
                    };
                    foreach(var state in new[]{codeStyle.normal,codeStyle.focused,codeStyle.hover,codeStyle.active}){
                        state.background=null;
                        state.textColor=Color.white;
                    }
                }
                Round(new Rect(x-166,y+38,332,58),pool,13);
                Round(new Rect(x-164,y+40,328,54),ink,11);
                GUI.SetNextControlName("RoomCode");
                invite = GUI.TextField(new Rect(x-163,y+40,326,54),invite,12,codeStyle).ToUpperInvariant();
                if (focusCode && Event.current.type == EventType.Repaint)
                {
                    GUI.FocusControl("RoomCode");
                    focusCode = false;
                }
                if (ActionButton(x,y+106,328,55,1,"JOIN LOBBY")) ConnectLobby(false);
            }
        }
        else
        {
            Type(new Rect(x-185,y-2,370,36),link.Code,33,sun,display);
            Line(42,!link.Connected ? (link.Host ? "1 / 2    Waiting for a player..." : "Looking for the host...") :
                (link.Host ? "2 / 2    Both players connected" : "2 / 2    Waiting for host to start"),17,Color.white);
            if (link.Host && link.Connected)
            {
                if (ActionButton(x,y+96,328,60,1,"START GAME")) link.StartGame();
            }
            else if (link.Host)
            {
                if (ActionButton(x,y+96,328,60,2,Time.unscaledTime < copiedUntil ? "COPIED" : "COPY CODE"))
                {
                    GUIUtility.systemCopyBuffer = link.Code;
                    copiedUntil = Time.unscaledTime + 1.8f;
                }
            }
            else Line(99,"Keep this window open",16,mint);
        }
        if (ActionButton(x,y+182,232,54,0,link != null ? "LEAVE" : "BACK")) LobbyBack();
    }

    // Stagger the pair across the plaza so neither blocks the other's camera.
    Vector3 HostSpawn => parkSpawn + parkFacing * V(5.2f,.12f,5.2f);

    void LaunchTogether()
    {
        room = station = -1;
        PauseCompanions();
        float yaw = link.Host ? parkFacing.eulerAngles.y : link.Remote.yaw;
        Warp(link.Host ? HostSpawn : GuestSpawn(yaw));
        FaceRoom(yaw + (link.Host ? 0 : 180));
        AddPartner();
        page = Page.Home;
        Launch();
    }

    Vector3 GuestSpawn(float yaw)
    {
        // A rematch may start anywhere in the park. Check for walls and ground.
        Vector3 start=link.Remote.position;
        Vector3 offset=Quaternion.Euler(0,yaw,0)*V(2.2f,0,3.2f);
        for(int i=0;i<8;i++)
        {
            Vector3 dest=start+Quaternion.Euler(0,i*45,0)*offset;
            if(Physics.Linecast(start+Vector3.up,dest+Vector3.up,~0,QueryTriggerInteraction.Ignore)) continue;
            if(!Physics.Raycast(dest+Vector3.up*1.5f,Vector3.down,out var floor,3,~0,QueryTriggerInteraction.Ignore)) continue;
            if(Physics.CheckCapsule(floor.point+Vector3.up*.4f,floor.point+Vector3.up*1.6f,.32f,~0,QueryTriggerInteraction.Ignore)) continue;
            return floor.point+Vector3.up*.12f;
        }
        return HostSpawn;
    }

    void AddPartner()
    {
        ResetFight();
        partner = Person(link.Host ? 1 : 0, link.Remote.position,link.Remote.yaw,false);
        partner.name = link.Host ? "Guest" : "Host";
        var hips = Bone(partner,"Hips");
        if (hips) standingHips = hips.localPosition;
    }

    void MultiplayerStep()
    {
        if(pendingRoom!=null) ReopenRoom();
        if (link == null) return;
        FightInput();
        if (mode == Mode.Walk && page == Page.Playing && Input.GetKeyDown(KeyCode.G))
            waveUntil = Time.unscaledTime + 1.6f;

        Transform actor = MapActor;
        link.Tick(new ParkLink.Pose {
            position = page == Page.Lobby ? HostSpawn : actor.position,
            yaw = actor.eulerAngles.y, riding = mode == Mode.Race,
            waving = Time.unscaledTime < waveUntil,
            canFight=CanFight, guarding=guarding, swing=swing,
            hostHP=hostHP, guestHP=guestHP
        });
        if (link.Error != null)
        {
            string reason = link.Error;
            bool retry = !link.Host;
            LeaveLobby();
            if (page == Page.Lobby)
            {
                enteringCode = focusCode = retry;
                lobbyHint = reason;
            }
            else
            {
                notice = reason + " Continuing solo.";
                until = Time.time + 7;
            }
            return;
        }
        if (page == Page.Lobby && link.Started) LaunchTogether();
        if (page == Page.Playing && link.Host && !partner && link.Connected && mode==Mode.Walk && !InRoom)
        {
            link.StartGame();
            AddPartner();
            notice="Your opponent rejoined.";
            until=Time.time+3;
        }
        FightStep();
        if (!partner) return;

        var state = link.Remote;
        Vector3 previous = partner.position;
        float dt = Time.unscaledDeltaTime;
        if ((state.position-previous).sqrMagnitude > 25)
        {
            partner.position = state.position;
            partnerVelocity = Vector3.zero;
        }
        else partner.position = Vector3.SmoothDamp(previous,state.position,ref partnerVelocity,.075f,100,dt);
        partner.rotation = Quaternion.Slerp(partner.rotation,Quaternion.Euler(0,state.yaw,0),1-Mathf.Exp(-18*dt));

        if (state.riding && !partnerBike)
        {
            partnerBike = Instantiate(bike);
            foreach (var c in partnerBike.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        }
        if (partnerBike) partnerBike.gameObject.SetActive(state.riding);
        if (state.riding)
        {
            partnerBike.SetPositionAndRotation(partner.position,partner.rotation);
            Pose(partner,true,Time.time*10);
        }
        else
        {
            var hips = Bone(partner,"Hips");
            if (hips) hips.localPosition = standingHips;
            RunnerPose(partner,partnerVelocity.sqrMagnitude > .06f,0);
            if (state.guarding || peerPunchUntil>Time.unscaledTime || knockoutAt!=0) PartnerCombatPose(state);
            else if (state.waving)
            {
                var elbow = Bone(partner,"R_LowerArm");
                Aim(Bone(partner,"R_UpperArm"),elbow,partner.TransformPoint(V(.44f,1.47f,.12f)));
                Aim(elbow,Bone(partner,"R_Palm"),partner.TransformPoint(V(.44f+.19f*Mathf.Sin(Time.time*14),1.94f,.14f)));
            }
        }
    }

    void PartnerGui()
    {
        if (!partner || MissionMapOpen || mode==Mode.Paint || mode==Mode.Duel || HideHuntMap) return;
        var pos = cam.WorldToScreenPoint(partner.position+Vector3.up*2.38f);
        bool wave = link.Remote.waving;
        if (pos.z > 0 && pos.z < 35 && pos.x>0 && pos.x<Screen.width && pos.y>0 && pos.y<Screen.height)
        {
            var badge = new Rect(Mathf.Clamp(pos.x-56,0,Screen.width-112),Screen.height-pos.y,112,27);
            Skin(badge,1);
            TextAt(badge,wave ? "HELLO!" : partner.name.ToUpperInvariant(),14,ink);
        }
        if (mode != Mode.Walk) return;
        float distance = Vector3.Distance(player.position,partner.position);
        var panel = new Rect(Screen.width-204,16,188,82);
        Panel(panel);
        TextAt(new Rect(panel.x,17,188,27),partner.name.ToUpperInvariant()+"   /   "+Mathf.RoundToInt(distance)+" m",16,mint);
        Bar(new Rect(panel.x+13,69,162,6),ink);
        Bar(new Rect(panel.x+13,69,1.62f*OtherHP,6),OtherHP>25 ? mint : sun);
        TextAt(new Rect(panel.x,76,188,18),OtherHP+" HP",12,Color.white);
        TextAt(new Rect(panel.x,43,188,23),link.Remote.guarding?"Blocking":wave ? "Waved at you!" : Time.unscaledTime < waveUntil ? "Wave sent" : "G   Wave",14,Color.white);
    }
}
