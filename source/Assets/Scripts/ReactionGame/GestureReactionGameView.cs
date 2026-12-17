using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class GestureReactionGameView : MonoBehaviour
{
    QuestGalleryRecenter recenter;
    void OnEnable()
    {
        if(!Application.isPlaying)return;
        recenter=GetComponent<QuestGalleryRecenter>();
        if(recenter==null)recenter=gameObject.AddComponent<QuestGalleryRecenter>();
        recenter.WearRecentered+=Recenter;
        recenter.PoseRecentered+=SystemRecenter;
    }
    void OnDisable()
    {
        if(recenter==null)return;
        recenter.WearRecentered-=Recenter;
        recenter.PoseRecentered-=SystemRecenter;
    }
    public bool LocalClassifierTiming {get;set;}
    public float DistanceMeters { get; set; } = 3f;

    const float UiScale=.00165f;
    const float MainContentY=80f;
    const float GameplayIconDrop=45f;
    const float ResultsContentLift=35f;
    // QuestGallerySpatial: anchor eye-height - .04 m; artwork centre canvas Y=12.
    const float GalleryAnchorDropMeters=.04f;
    const float GalleryFocusY=12f;
    Transform anchor,content;
    TMP_Text title,body,footer,verdict,unit,best;
    readonly TMP_Text[] roundLabels=new TMP_Text[5],roundValues=new TMP_Text[5];
    ReactionGameIcon icon;
    TMP_FontAsset regularFont,boldFont;
    bool placed,resultsRecorded;
    double trackingStableSince=-1;
    readonly System.Collections.Generic.List<UnityEngine.XR.XRNodeState> nodes=new System.Collections.Generic.List<UnityEngine.XR.XRNodeState>();
    readonly Color muted=new Color(.49f,.49f,.54f),mint=new Color(.34f,.9f,.72f);
    public static string NameOf(string g)
    {switch(g){case "number_1":return "NUMBER 1";case "number_2":return "NUMBER 2";case "number_3":return "NUMBER 3";case "thumbs_up":return "THUMBS UP";case "thumbs_down":return "THUMBS DOWN";default:return "";}}
    void Awake()
    {
        regularFont=LoadFont("Inter-Regular");boldFont=LoadFont("Inter-ExtraBold");
        anchor=new GameObject("Reaction game panel").transform;
        var panel=new GameObject("Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));panel.transform.SetParent(anchor,false);content=panel.transform;
        var rect=panel.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(1440,1000);rect.localScale=Vector3.one*UiScale;
        panel.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
        title=Text(panel.transform,"Title",0,340,1300,110,48);
        body=Text(panel.transform,"Body",0,80,1300,330,200);body.font=boldFont;
        verdict=Text(panel.transform,"Verdict",0,-125,1300,75,48);verdict.font=boldFont;verdict.color=mint;
        footer=Text(panel.transform,"Footer",0,-205,1300,65,25);footer.color=muted;
        unit=Text(panel.transform,"Unit",0,-15,1300,65,34);unit.color=muted;
        best=Text(panel.transform,"Best",0,-300,1360,60,24);best.color=muted;
        var iconObject=new GameObject("State icon",typeof(RectTransform),typeof(CanvasRenderer));iconObject.transform.SetParent(panel.transform,false);
        var ir=iconObject.GetComponent<RectTransform>();ir.anchoredPosition=new Vector2(0,MainContentY);ir.sizeDelta=new Vector2(350,350);
        icon=iconObject.AddComponent<ReactionGameIcon>();icon.raycastTarget=false;
        for(int i=0;i<5;i++)
        {
            float x=(i-2)*230;
            roundLabels[i]=Text(panel.transform,"Round label "+i,x,-135,220,45,25);roundLabels[i].color=muted;
            roundValues[i]=Text(panel.transform,"Round value "+i,x,-185,220,60,38);
        }
    }
    TMP_FontAsset LoadFont(string name)
    {var source=Resources.Load<Font>("ReactionFonts/"+name);return source!=null?TMP_FontAsset.CreateFontAsset(source):TMP_Settings.defaultFontAsset;}
    TMP_Text Text(Transform parent,string name,float x,float y,float w,float h,float size)
    {
        var obj=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));obj.transform.SetParent(parent,false);
        var r=obj.GetComponent<RectTransform>();r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);
        var t=obj.GetComponent<TextMeshProUGUI>();t.font=regularFont;t.fontSize=size;t.color=Color.white;t.alignment=TextAlignmentOptions.Center;t.raycastTarget=false;return t;
    }
    void LateUpdate()
    {
        if(placed)return;
        bool tracked=Camera.main!=null;
#if !UNITY_EDITOR
        UnityEngine.XR.InputTracking.GetNodeStates(nodes);tracked=false;
        foreach(var n in nodes)if(n.nodeType==UnityEngine.XR.XRNode.Head&&n.tracked){tracked=true;break;}
#endif
        if(!tracked){trackingStableSince=-1;return;}
        double now=Time.realtimeSinceStartupAsDouble;
        if(trackingStableSince<0)trackingStableSince=now;
        if(now-trackingStableSince>=.7)Recenter();
    }
    public void Recenter()
    {
        PlacePanel(false);
    }
    void SystemRecenter(){if(placed)PlacePanel(true);}
    void PlacePanel(bool system)
    {
        var cam=QuestGalleryRecenter.CenterCamera(Camera.main);if(cam==null||anchor==null)return;
        Vector3 forward=Vector3.ProjectOnPlane(system?QuestGalleryRecenter.SystemForward(cam):cam.transform.forward,Vector3.up).normalized;if(forward.sqrMagnitude<.1f)return;
        anchor.position=cam.transform.position+forward*Mathf.Max(1f,DistanceMeters)-Vector3.up*GalleryAnchorDropMeters;anchor.rotation=Quaternion.LookRotation(forward,Vector3.up);placed=true;
    }
    public void Render(GestureReactionSession g,bool simulation,bool fresh,bool ready)
    {
        var phase=g.State;
        // Match the gallery artwork's visible centre on every page, not just its canvas origin.
        content.localPosition=Vector3.up*((GalleryFocusY-MainContentY)*UiScale);
        bool success=phase==GestureReactionSession.Phase.Success,results=phase==GestureReactionSession.Phase.Results;
        bool preparing=phase==GestureReactionSession.Phase.Preparing,waiting=phase==GestureReactionSession.Phase.Waiting,recognizing=phase==GestureReactionSession.Phase.Recognizing;
        Color backdrop=recognizing?new Color(0,.55f,.19f):preparing||waiting?new Color(.47f,.035f,.055f):results?Color.black:new Color(.15f,.15f,.16f);
        // Fill both eyes with the state colour; remove the visible rectangular screen edge.
        foreach(var cam in Camera.allCameras){cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=backdrop;}
        title.font=success||results?regularFont:boldFont;title.fontSize=success||results?30:46;
        title.color=success||results?muted:Color.white;title.characterSpacing=success||results?3:0;
        bool alignedPage=preparing||waiting||recognizing||results;
        float titleY=alignedPage?300:success?280:340;
        float footerY=alignedPage?-330:success?-200:-260;
        title.rectTransform.anchoredPosition=new Vector2(0,titleY);
        body.font=boldFont;body.fontSize=results?245:success?220:180;body.enableAutoSizing=true;body.fontSizeMax=body.fontSize;body.fontSizeMin=140;
        float resultLift=results?ResultsContentLift:0;
        body.rectTransform.anchoredPosition=new Vector2(0,MainContentY+resultLift);
        icon.rectTransform.anchoredPosition=new Vector2(0,MainContentY-GameplayIconDrop);
        // Tighten the result block below Average; preserve the aligned title/footer guides.
        if(results)
        {
            unit.rectTransform.anchoredPosition=new Vector2(0,-90+resultLift);
        }
        else unit.rectTransform.anchoredPosition=new Vector2(0,-15);
        footer.rectTransform.anchoredPosition=new Vector2(0,footerY);
        best.rectTransform.anchoredPosition=new Vector2(0,-260+resultLift);
        for(int i=0;i<5;i++)
        {
            roundLabels[i].rectTransform.anchoredPosition=new Vector2((i-2)*230,-135+resultLift);
            roundValues[i].rectTransform.anchoredPosition=new Vector2((i-2)*230,-185+resultLift);
        }
        footer.fontSize=success?23:25;footer.color=success||results?muted:new Color(1,1,1,.8f);
        verdict.text=success?"Correct":"";unit.text=results?"milliseconds":"";
        best.gameObject.SetActive(results);
        for(int i=0;i<5;i++){roundLabels[i].gameObject.SetActive(results);roundValues[i].gameObject.SetActive(results);}
        icon.gameObject.SetActive(!success&&!results);
        body.gameObject.SetActive(success||results);
        if(!results)resultsRecorded=false;
        switch(phase)
        {
            case GestureReactionSession.Phase.Start:
                title.text="GESTURE REACTION";icon.gameObject.SetActive(false);body.gameObject.SetActive(true);body.fontSize=76;body.fontSizeMax=76;body.fontSizeMin=60;body.text="5 ROUNDS";footer.text="Single Click to Start";break;
            case GestureReactionSession.Phase.Preparing:
                title.text=fresh?"OPEN YOUR RIGHT HAND":"GET READY";icon.Show("palm");footer.text=fresh?"Hold your palm open":"Waiting for tracking";break;
            case GestureReactionSession.Phase.Waiting:
                title.text="WAIT...";icon.Show("wait");footer.text="Keep your palm open";break;
            case GestureReactionSession.Phase.Recognizing:
                title.text="SHOW "+NameOf(g.Target);icon.Show(g.Target);footer.text="Round "+g.Round+" / 5";break;
            case GestureReactionSession.Phase.Success:
                title.text="Round "+g.ScoresMs.Count+"/5";body.text=g.ScoresMs[g.ScoresMs.Count-1].ToString("F0")+" ms";
                footer.text=g.ScoresMs.Count==5?"Single Click for Results":"Single Click to Continue";break;
            case GestureReactionSession.Phase.Results:
                title.text="Average";double total=0,fastest=double.MaxValue;
                for(int i=0;i<g.ScoresMs.Count;i++)
                {double score=g.ScoresMs[i];total+=score;fastest=System.Math.Min(fastest,score);roundLabels[i].text="Round "+(i+1);roundValues[i].text=score.ToString("F0");}
                double average=total/g.ScoresMs.Count;body.text=average.ToString("F0");
                string prefix=simulation?"ReactionSimV2_":LocalClassifierTiming?"ReactionLocalV1_":"ReactionV2_";
                if(!resultsRecorded)
                {
                    PlayerPrefs.SetFloat(prefix+"Best",Mathf.Min(PlayerPrefs.GetFloat(prefix+"Best",float.MaxValue),(float)fastest));
                    PlayerPrefs.SetFloat(prefix+"BestAverage",Mathf.Min(PlayerPrefs.GetFloat(prefix+"BestAverage",float.MaxValue),(float)average));
                    PlayerPrefs.Save();resultsRecorded=true;
                }
                best.text="Best this run: <color=#FFFFFF>"+fastest.ToString("F0")+" ms</color>   All-time best: <color=#FFFFFF>"+PlayerPrefs.GetFloat(prefix+"Best").ToString("F0")+" ms</color>   Best avg: <color=#FFFFFF>"+PlayerPrefs.GetFloat(prefix+"BestAverage").ToString("F0")+" ms</color>";
                footer.text="Single Click to Restart";break;
        }
        if(alignedPage)
        {
            AlignVisibleText(title,titleY);
            AlignVisibleText(footer,footerY);
        }
    }
    static void AlignVisibleText(TMP_Text label,float targetY)
    {
        // Align actual glyph bounds, compensating for font size and descenders.
        label.ForceMeshUpdate();
        label.rectTransform.anchoredPosition=new Vector2(0,targetY-label.textBounds.center.y);
    }
    void OnDestroy()
    {
        if(anchor!=null)Destroy(anchor.gameObject);
        foreach(var font in new[]{regularFont,boldFont})if(font!=null&&font!=TMP_Settings.defaultFontAsset)
        {if(font.material!=null)Destroy(font.material);foreach(var atlas in font.atlasTextures)if(atlas!=null)Destroy(atlas);Destroy(font);}
    }
}
