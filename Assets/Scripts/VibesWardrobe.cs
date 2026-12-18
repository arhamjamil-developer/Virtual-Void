using UnityEngine;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;

public partial class ParkGames
{
    // IDs match the City Pack suffixes. Zero removes an optional accessory.
    const string OutfitKey = "VV.Outfit.v1";
    const int Hat = 0, Hair = 2, Face = 4;
    static readonly string[] Categories = { "Hats", "Glasses", "Hair", "Facial hair", "Face", "Tops", "Bottoms" };
    static readonly string[] Parts = { "Hat", "Glasses", "Hairs", "Mustache", "Head", "Torso", "Legs" };
    static readonly int[] Counts = { 2, 2, 8, 5, 5, 10, 10 };
    static readonly int[] Original = { 0, 0, 5, 1, 3, 2, 2 };
    readonly int[] savedLook = (int[])Original.Clone();
    readonly int[] draft = new int[Original.Length];

    sealed class OutfitRig
    {
        readonly Renderer[][] pieces = new Renderer[Parts.Length][];
        public OutfitRig(Transform root, OutfitRig source = null)
        {
            var renderers = new Dictionary<string,Renderer>();
            foreach(var r in root.GetComponentsInChildren<Renderer>(true))
                if(r.name.StartsWith("Male_")) renderers[r.name] = r;
            for(int i=0;i<Parts.Length;i++){
                pieces[i] = new Renderer[Counts[i]+1];
                for(int j=1;j<=Counts[i];j++){
                    string id = i==3 && j==5 ? "Male_Beard_01" : $"Male_{Parts[i]}_{j:00}";
                    if(!renderers.TryGetValue(id,out var r)) continue;
                    pieces[i][j] = r;
                    // The gameplay doubles use the matching rig with a different material preset.
                    if(source!=null && source.pieces[i][j] is Renderer original){
                        r.sharedMaterials = original.sharedMaterials;
                        if(i==Face && r is SkinnedMeshRenderer head)
                            head.sharedMesh = ((SkinnedMeshRenderer)original).sharedMesh;
                    }
                }
            }
        }

        public void Wear(int[] look)
        {
            var face = pieces[Face][look[Face]];
            var skin = face ? face.sharedMaterial : null;
            for(int i=0;i<pieces.Length;i++){
                // Both hats already include fitted hair. Retain the chosen cut underneath.
                int selected = i==Hair && look[Hat]!=0 ? 0 : look[i];
                for(int j=1;j<pieces[i].Length;j++){
                    var r = pieces[i][j];
                    if(!r) continue;
                    if(selected==j && i>Face && skin){
                        var mats = r.sharedMaterials;
                        for(int k=0;k<mats.Length;k++)
                            if(mats[k] && mats[k].name.StartsWith("skin_")) mats[k]=skin;
                        r.sharedMaterials = mats;
                    }
                    if(r.gameObject.activeSelf!=(selected==j)) r.gameObject.SetActive(selected==j);
                }
            }
        }
    }

    OutfitRig playerRig, previewRig;
    Transform model, chest, head;
    Quaternion chestRest, headRest;
    DepthOfField lensBlur;
    float spin, zoom, savedUntil;
    bool closeUp, turning;
    int selectedRow;

    void InitOutfit()
    {
        string[] ids = PlayerPrefs.GetString(OutfitKey,"").Split(',');
        if(ids.Length==savedLook.Length)
            for(int i=0;i<ids.Length;i++)
                if(int.TryParse(ids[i],out int id) && id>=(i<Face?0:1) && id<=Counts[i])
                    savedLook[i]=id;
        playerRig = new OutfitRig(player);
        playerRig.Wear(savedLook);
        model = Person(0,V(59,.055f,-5.24f),0,false);
        model.name = "Wardrobe preview";
        model.SetParent(transform,true);
        previewRig = new OutfitRig(model,playerRig);
        RunnerPose(model,false,0);
        chest = Bone(model,"Chest");
        head = Bone(model,"Head");
        chestRest = chest.localRotation;
        headRest = head.localRotation;
        lensBlur = grading.profile.Add<DepthOfField>();
        lensBlur.mode.Override(DepthOfFieldMode.Gaussian);
        lensBlur.gaussianMaxRadius.Override(1.45f);
        lensBlur.highQualitySampling.Override(true);
    }

    void ShowOutfit()
    {
        savedLook.CopyTo(draft,0);
        previewRig.Wear(savedLook);
        model.gameObject.SetActive(true);
        lensBlur.active=true;
        spin=zoom=0;
        turning=closeUp=false;
    }

    void CloseWardrobe(bool save)
    {
        if(save){
            draft.CopyTo(savedLook,0);
            playerRig.Wear(savedLook);
            PlayerPrefs.SetString(OutfitKey,string.Join(",",savedLook));
            PlayerPrefs.Save();
            savedUntil=Time.unscaledTime+2;
        }
        ShowOutfit();
        page=Page.Home;
    }

    void ChoosePart(int row,int direction)
    {
        selectedRow=row;
        int min=row<Face?0:1, count=Counts[row]-min+1;
        draft[row]=min+(draft[row]-min+direction+count)%count;
        if(row==Hair) draft[Hat]=0;
        previewRig.Wear(draft);
    }

    // Keep the player and physics at their gameplay position. Only the visual double turns.
    void Portrait(out Vector3 pos,out Quaternion rotation)
    {
        float now=Time.unscaledTime;
        float target=page==Page.Wardrobe && closeUp?1:0;
        zoom=Mathf.MoveTowards(zoom,target,Time.unscaledDeltaTime*3.6f);
        float t=Mathf.SmoothStep(0,1,zoom);
        float distance=Mathf.Lerp(4.37f,2.36f,t);
        float pitch=Mathf.Lerp(6,1,t);
        float yaw=-22+Mathf.Sin(now*.19f)*2;
        rotation=Quaternion.Euler(pitch,yaw,0);
        aerial.m_Lens.FieldOfView=34;
        float height=2*distance*Mathf.Tan(17*Mathf.Deg2Rad);
        var focus=model.position+Vector3.up*Mathf.Lerp(.93f,1.39f,t);
        pos=focus-rotation*V(height*cam.aspect*(PreviewX-.5f),0,distance);
        model.rotation=Quaternion.Euler(0,yaw+180+spin+Mathf.Lerp(31,25,t),0);
        chest.localRotation=chestRest*Quaternion.Euler(1.5f*Mathf.Sin(now*2.5f),0,0);
        head.localRotation=headRest*Quaternion.Euler(0,4*Mathf.Sin(now*1.6f),1.5f*Mathf.Sin(now*1.2f));
        lensBlur.gaussianStart.Override(distance+.5f);
        lensBlur.gaussianEnd.Override(distance+4);
    }

    float PreviewX => Mathf.Clamp(.5f+265f*MenuScale/Screen.width,.655f,.75f);
    float MenuScale => Mathf.Min(Screen.height/800f,Screen.width/1060f);
}
