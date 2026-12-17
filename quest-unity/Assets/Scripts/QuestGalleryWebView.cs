using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using System.Collections.Generic;

// The supplied React gallery runs inside Android WebView, rendered on an XR world-space canvas.
[RequireComponent(typeof(QuestGalleryRecenter))]
public sealed class QuestGalleryWebView : MonoBehaviour
{
    private const int Width=1280, Height=900;
    private QuestXRHandReader reader;
    private QuestHandTcpBridge bridge;
    private OVRHand hand;
    private Camera cameraView;
    private RectTransform panel;
    private RawImage image;
    private TMP_Text status;
    private Texture2D texture;
    private QuestGalleryEnvironment room;
    private QuestGalleryDemo fallback;
    private readonly List<XRNodeState> headNodes=new List<XRNodeState>();
    private float nextFrame, nextPointer, trackingSince=-1, nextGesture;
    private bool positioned,ready;
#if UNITY_ANDROID && !UNITY_EDITOR
    private AndroidJavaObject web;
#endif
    [Serializable] private class Pointer {public bool valid;public float x,y;}
    [Serializable] private class Input {public string type="quest_gallery_input_v1";public bool tracking_valid;public string gesture;public Pointer pointer;}
    void Start()
    {
        reader=FindAnyObjectByType<QuestXRHandReader>();cameraView=Camera.main;
        foreach(var h in FindObjectsByType<OVRHand>())if(h.GetHand()==OVRPlugin.Hand.HandRight){hand=h;break;}
        fallback=GetComponent<QuestGalleryDemo>();
        var go=new GameObject("Beyond the Frame Web Gallery",typeof(RectTransform),typeof(Canvas));
        panel=(RectTransform)go.transform;panel.SetParent(transform,false);panel.sizeDelta=new Vector2(Width,Height);panel.localScale=Vector3.one*.00125f;
        var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=cameraView;
        image=go.AddComponent<RawImage>();image.color=new Color(.98f,.96f,.92f);
        texture=new Texture2D(2,2,TextureFormat.RGB24,false);image.texture=texture;
        var label=new GameObject("Web gallery status",typeof(RectTransform));label.transform.SetParent(panel,false);
        var rect=(RectTransform)label.transform;rect.sizeDelta=new Vector2(1200,48);rect.anchoredPosition=new Vector2(0,-Height/2-38);
        status=label.AddComponent<TextMeshProUGUI>();status.font=TMP_Settings.defaultFontAsset;status.fontSize=22;status.alignment=TextAlignmentOptions.Center;status.color=new Color(.15f,.2f,.25f);
        status.text="Loading Beyond the Frame…";
        room=new GameObject("Gallery exhibition room").AddComponent<QuestGalleryEnvironment>();
        panel.gameObject.SetActive(false);
#if UNITY_ANDROID && !UNITY_EDITOR
        try{using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))web=new AndroidJavaObject("com.fyp.gallery.GalleryWebView",activity,Width,Height);}
        catch(Exception e){status.text="Web gallery unavailable; native demo retained";Debug.LogException(e);}
#else
        status.text="Android WebView preview requires Quest APK | Website: art-gallery";
#endif
    }
    void Update()
    {
        if(cameraView==null)cameraView=Camera.main;
        if(!positioned && cameraView!=null)
        {
            InputTracking.GetNodeStates(headNodes);bool tracked=false;
            foreach(var node in headNodes)if(node.nodeType==XRNode.Head&&node.tracked)tracked=true;
#if UNITY_EDITOR
            tracked=true;
#endif
            if(tracked){if(trackingSince<0)trackingSince=Time.unscaledTime;if(Time.unscaledTime-trackingSince>=.4f)Recenter();}else trackingSince=-1;
        }
        if(bridge==null&&reader!=null){bridge=reader.GetComponent<QuestHandTcpBridge>();if(bridge!=null){bridge.GestureReceived+=Gesture;bridge.StaticGestureChanged+=StaticGesture;}}
#if UNITY_ANDROID && !UNITY_EDITOR
        if(web!=null)
        {
            if(Time.unscaledTime>=nextFrame)
            {
                nextFrame=Time.unscaledTime+.125f;
                var bytes=web.Call<byte[]>("takeFrame");
                if(bytes!=null&&bytes.Length>0){texture.LoadImage(bytes);image.color=Color.white;if(!ready){ready=true;fallback?.ShowNativePanel(false);Debug.Log("U21_WEB: texture ready");}}
                web.Call("requestFrame");
                string error=web.Call<string>("getError");if(!string.IsNullOrEmpty(error))status.text="Web gallery: "+error;
            }
            if(ready&&Time.unscaledTime>=nextPointer){nextPointer=Time.unscaledTime+.1f;Send(null);}
        }
#endif
        if(ready)status.text=reader!=null&&reader.HasFreshTracking?"Point + pinch to select  |  Swipe to browse  |  One finger to return":"Waiting for right hand tracking";
    }
    public void Recenter()
    {
        PlaceGallery(false);
    }
    private void SystemRecenter(){if(positioned)PlaceGallery(true);}
    private void PlaceGallery(bool systemRecenter)
    {
        cameraView=QuestGalleryRecenter.CenterCamera(cameraView);
        if(cameraView==null||panel==null||room==null)return;
        Vector3 forward=Vector3.ProjectOnPlane(systemRecenter?QuestGalleryRecenter.SystemForward(cameraView):cameraView.transform.forward,Vector3.up).normalized;
        if(forward.sqrMagnitude<.1f)forward=Vector3.forward;
        panel.position=cameraView.transform.position+forward*1.8f;panel.rotation=Quaternion.LookRotation(forward,Vector3.up);
        room.Place(cameraView,forward);positioned=true;panel.gameObject.SetActive(true);
    }
    private Pointer GetPointer()
    {
        var p=new Pointer();
        if(hand==null||!hand.IsTracked||!hand.IsPointerPoseValid||reader==null||!reader.HasFreshTracking||!positioned)return p;
        var ray=new Ray(hand.PointerPose.position,hand.PointerPose.forward);
        if(!new Plane(panel.forward,panel.position).Raycast(ray,out float distance)||distance<=0||distance>5)return p;
        var local=panel.InverseTransformPoint(ray.GetPoint(distance));
        p.x=local.x/Width+.5f;p.y=.5f-local.y/Height;
        p.valid=p.x>=0&&p.x<=1&&p.y>=0&&p.y<=1;return p;
    }
    private void StaticGesture(string gesture){if(gesture=="thumbs_up"||gesture=="thumbs_down"||gesture=="number_1")Gesture(gesture);}
    private void Gesture(string gesture)
    {
        if(!ready||reader==null||!reader.HasFreshTracking||Time.unscaledTime<nextGesture)return;
        if(gesture!="single_click"&&gesture!="swipe_left"&&gesture!="swipe_right"&&gesture!="thumbs_up"&&gesture!="thumbs_down"&&gesture!="number_1")return;
        nextGesture=Time.unscaledTime+(gesture=="single_click"?.25f:.45f);Send(gesture);Debug.Log("U21_WEB_INPUT: "+gesture);
    }
    private void Send(string gesture)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if(web==null)return;
        web.Call("input",JsonUtility.ToJson(new Input{tracking_valid=reader!=null&&reader.HasFreshTracking,gesture=gesture,pointer=GetPointer()}));
#endif
    }
    void OnEnable()
    {
        var recenter=GetComponent<QuestGalleryRecenter>();
        if(recenter==null)recenter=gameObject.AddComponent<QuestGalleryRecenter>();
        recenter.PoseRecentered+=SystemRecenter;
        recenter.WearRecentered+=Recenter;
    }
    void OnDisable(){var recenter=GetComponent<QuestGalleryRecenter>();if(recenter!=null){recenter.PoseRecentered-=SystemRecenter;recenter.WearRecentered-=Recenter;}}
    void OnDestroy()
    {
        if(bridge!=null){bridge.GestureReceived-=Gesture;bridge.StaticGestureChanged-=StaticGesture;}
#if UNITY_ANDROID && !UNITY_EDITOR
        if(web!=null){web.Call("dispose");web.Dispose();web=null;}
#endif
        if(texture!=null)Destroy(texture);if(room!=null)Destroy(room.gameObject);
    }
}
