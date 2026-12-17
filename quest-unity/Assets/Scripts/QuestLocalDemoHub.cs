using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Each scene owns its XR rig; Single scene loading disposes the previous reader/backend.
public sealed class QuestLocalDemoHub : MonoBehaviour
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
    void Recenter(){PlaceNavigation(false);}
    void SystemRecenter(){if(placed)PlaceNavigation(true);}
    void PlaceNavigation(bool system)
    {
        var cam=QuestGalleryRecenter.CenterCamera(Camera.main);
        if(cam==null||anchor==null)return;
        var forward=Vector3.ProjectOnPlane(system?QuestGalleryRecenter.SystemForward(cam):cam.transform.forward,Vector3.up).normalized;
        if(forward.sqrMagnitude<.1f)return;
        anchor.SetPositionAndRotation(cam.transform.position+forward*3f,Quaternion.LookRotation(forward));
        placed=true;gazeSince=-1;acceptAfter=Time.unscaledTime+1.25f;
        Debug.Log("LOCAL_HUB: navigation recentered");
    }
    public const string HubScene="QuestLocalDemoHub";
    public const string GalleryScene="QuestGalleryLocal";
    public const string ReactionScene="QuestReactionHubLocal";
    public bool isHub;
    public const float HomeHoldSeconds=2f;
    Transform anchor;
    RectTransform home;
    TMP_Text heading,hint,homeLabel;
    readonly Image[] cards=new Image[2];
    readonly List<UnityEngine.XR.XRNodeState> nodes=new List<UnityEngine.XR.XRNodeState>();
    TMP_FontAsset font;
    QuestXRHandReader reader;
    QuestHandTcpBridge bridge;
    int selected;
    bool placed,loading;
    float trackedSince=-1,gazeSince=-1,acceptAfter;
    readonly Color ink=new Color(.06f,.18f,.12f),muted=new Color(.37f,.43f,.38f);
    void Start()
    {
        reader=FindAnyObjectByType<QuestXRHandReader>();
        var source=Resources.Load<Font>("ReactionFonts/Inter-Regular");
        font=source!=null?TMP_FontAsset.CreateFontAsset(source):TMP_Settings.defaultFontAsset;
        anchor=new GameObject("Demo navigation anchor").transform;
        anchor.SetParent(transform,false);
        var go=new GameObject("Canvas",typeof(RectTransform),typeof(Canvas));
        go.transform.SetParent(anchor,false);
        var rect=go.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(1440,1050);rect.localScale=Vector3.one*.00165f;
        go.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
        if(isHub)
        {
            foreach(var cam in Camera.allCameras){cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.965f,.956f,.92f);}
            Text(rect,"FYP / HAND GESTURE INTERACTION",0,390,1250,55,25,muted);
            heading=Text(rect,"Choose an experience",0,280,1300,110,64,ink);
            for(int i=0;i<2;i++)
            {
                float x=i==0?-340:340;
                cards[i]=Panel(rect,"Experience "+i,x,-5,620,360);
                Text(cards[i].rectTransform,i==0?"01 / APPLICATION":"02 / PERFORMANCE",0,125,570,45,22,muted);
                Text(cards[i].rectTransform,i==0?"Art Gallery":"Reaction Game",0,35,570,90,43,ink);
                Text(cards[i].rectTransform,i==0?"Explore, browse and save art.":"Test your gesture response.",0,-55,570,65,25,muted);
                Text(cards[i].rectTransform,i==0?"NUMBER 1":"NUMBER 2",0,-125,570,45,22,ink);
            }
            hint=Text(rect,"",0,-290,1380,115,25,muted);
            Select(0);
        }
        else
        {
            home=Panel(rect,"Return home",0,480,520,85).rectTransform;
            home.GetComponent<Image>().color=new Color(.965f,.956f,.92f,.96f);
            homeLabel=Text(home,"HOME  /  LOOK HERE FOR 2s",0,0,500,80,23,ink);
        }
        acceptAfter=Time.unscaledTime+1.25f;
        Debug.Log("LOCAL_HUB: scene="+SceneManager.GetActiveScene().name+" navigation ready");
    }
    Image Panel(Transform parent,string name,float x,float y,float w,float h)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));go.transform.SetParent(parent,false);
        var r=go.GetComponent<RectTransform>();r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);
        var image=go.GetComponent<Image>();image.raycastTarget=false;return image;
    }
    TMP_Text Text(Transform parent,string value,float x,float y,float w,float h,float size,Color color)
    {
        var go=new GameObject(value,typeof(RectTransform),typeof(TextMeshProUGUI));go.transform.SetParent(parent,false);
        var t=go.GetComponent<TextMeshProUGUI>();t.rectTransform.anchoredPosition=new Vector2(x,y);t.rectTransform.sizeDelta=new Vector2(w,h);
        t.font=font;t.text=value;t.fontSize=size;t.color=color;t.alignment=TextAlignmentOptions.Center;t.raycastTarget=false;return t;
    }
    void Update()
    {
        if(loading)return;
        if(bridge==null&&reader!=null)
        {
            bridge=reader.GetComponent<QuestHandTcpBridge>();
            if(bridge!=null){bridge.GestureReceived+=Gesture;bridge.StaticGestureChanged+=Static;}
        }
        var cam=Camera.main;
        if(!placed&&cam!=null)
        {
            bool tracked=false;UnityEngine.XR.InputTracking.GetNodeStates(nodes);
            foreach(var n in nodes)if(n.nodeType==UnityEngine.XR.XRNode.Head&&n.tracked){tracked=true;break;}
#if UNITY_EDITOR
            tracked=true;
#endif
            if(!tracked)trackedSince=-1;
            else if(trackedSince<0)trackedSince=Time.unscaledTime;
            else if(Time.unscaledTime-trackedSince>.7f)
            {
                var forward=Vector3.ProjectOnPlane(cam.transform.forward,Vector3.up).normalized;
                if(forward.sqrMagnitude>.1f){anchor.SetPositionAndRotation(cam.transform.position+forward*3f,Quaternion.LookRotation(forward));placed=true;}
            }
        }
        if(isHub&&hint!=null)
            hint.text=reader!=null&&reader.HasFreshTracking&&bridge!=null&&bridge.HasFreshResults
                ?"Number 1 / 2 or swipe to choose\nSingle Click to enter"
                :"Raise your right hand into view\nNumber 1 / 2 to choose · Single Click to enter";
        if(!isHub&&placed&&cam!=null&&Time.unscaledTime>=acceptAfter)
        {
            var ray=new Ray(cam.transform.position,cam.transform.forward);
            // Ray-plane intersection in local coordinates is independent of screen resolution/XR eye.
            var plane=new Plane(home.forward,home.position);
            bool gaze=plane.Raycast(ray,out float distance)&&distance>0&&home.rect.Contains((Vector2)home.InverseTransformPoint(ray.GetPoint(distance)));
            if(!gaze)gazeSince=-1;else if(gazeSince<0)gazeSince=Time.unscaledTime;
            float progress=gazeSince<0?0:(Time.unscaledTime-gazeSince)/HomeHoldSeconds;
            homeLabel.text=progress>0?"RETURN HOME  "+Mathf.Clamp(Mathf.CeilToInt((1-progress)*HomeHoldSeconds),1,2):"HOME  /  LOOK HERE FOR 2s";
            home.GetComponent<Image>().color=Color.Lerp(new Color(.965f,.956f,.92f,.96f),new Color(.7f,.85f,.72f),Mathf.Clamp01(progress));
            if(progress>=1)Load(HubScene);
        }
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
        var k=Keyboard.current;if(k!=null){if(k.digit1Key.wasPressedThisFrame)Select(0);if(k.digit2Key.wasPressedThisFrame)Select(1);if(k.enterKey.wasPressedThisFrame&&isHub)Load(selected==0?GalleryScene:ReactionScene);if(k.hKey.wasPressedThisFrame&&!isHub)Load(HubScene);}
#endif
    }
    void Select(int value)
    {
        selected=Mathf.Clamp(value,0,1);
        for(int i=0;i<cards.Length;i++)if(cards[i]!=null)cards[i].color=i==selected?new Color(.79f,.85f,.73f):new Color(.91f,.92f,.87f);
    }
    bool Ready=>isHub&&placed&&!loading&&Time.unscaledTime>=acceptAfter&&reader!=null&&reader.HasFreshTracking&&bridge!=null&&bridge.HasFreshResults;
    void Static(string gesture){if(!Ready)return;if(gesture=="number_1")Select(0);else if(gesture=="number_2")Select(1);}
    void Gesture(string gesture)
    {
        if(!Ready)return;
        if(gesture=="swipe_left"||gesture=="swipe_right")Select(1-selected);
        else if(gesture=="single_click")Load(selected==0?GalleryScene:ReactionScene);
    }
    void Load(string scene)
    {
        if(loading)return;loading=true;
        Debug.Log("LOCAL_HUB: transition "+SceneManager.GetActiveScene().name+" -> "+scene);
        // Stop acquisition before the outgoing scene is disposed; no old events reach the next module.
        if(reader!=null)reader.enabled=false;
        SceneManager.LoadScene(scene,LoadSceneMode.Single);
    }
    void OnApplicationPause(bool paused){if(paused){gazeSince=-1;acceptAfter=Time.unscaledTime+1.25f;}}
    void OnApplicationFocus(bool focused){if(!focused)gazeSince=-1;}
    void OnDestroy()
    {
        if(bridge!=null){bridge.GestureReceived-=Gesture;bridge.StaticGestureChanged-=Static;}
        if(font!=null&&font!=TMP_Settings.defaultFontAsset){if(font.material!=null)Destroy(font.material);foreach(var a in font.atlasTextures)if(a!=null)Destroy(a);Destroy(font);}
    }
}
