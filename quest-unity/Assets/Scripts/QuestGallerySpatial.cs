using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Native, spatial gallery. The classifier still runs through the existing USB bridge;
// pointer rendering and hit testing run locally on each Unity frame.
[RequireComponent(typeof(QuestGalleryRecenter))]
public sealed class QuestGallerySpatial : MonoBehaviour
{
    [Serializable] public sealed class Artwork { public string id,title,artist,year,description,medium,file,license; public float ratio; }
    [Serializable] public sealed class Catalog { public Artwork[] artworks; }
    sealed class Target { public RectTransform rect; public Image image; public Color tint; public Action action; }
    readonly List<Target> targets=new List<Target>();
    readonly List<Material> materials=new List<Material>();
    readonly List<UnityEngine.XR.XRNodeState> headNodes=new List<UnityEngine.XR.XRNodeState>();
    readonly List<RectTransform> surfaces=new List<RectTransform>();
    RectTransform welcome,guide; CanvasGroup welcomeFade,guideFade; int introStep;
    Artwork[] works; Texture2D[] textures; GallerySpatialState state;
    Transform anchor; RectTransform detail,immersive; CanvasGroup detailFade,immersiveFade;
    RectTransform artworkArea,infoArea,searchArea; RawImage mainArt;
    readonly RawImage[] thumbs=new RawImage[6], carousel=new RawImage[5];
    readonly Image[] thumbFrames=new Image[6];
    readonly TMP_Text[] carouselTitles=new TMP_Text[5];
    TMP_Text artist,title,metadata,description,license,favorite,immersiveFavorite,status,empty,stripTitle;
    readonly RectTransform[] cards=new RectTransform[5];
    readonly Image[] navigation=new Image[5];
    readonly TMP_Text[] hearts=new TMP_Text[5];
    Coroutine slide; TMP_FontAsset serif; string pendingStatic;
    readonly RectTransform[] captions=new RectTransform[5];
    QuestXRHandReader reader; QuestHandTcpBridge bridge; OVRHand hand; Camera cameraView;
    GameObject cursor; LineRenderer rayLine; Target hovered;
    float nextAction,placementAt=-1; bool positioned; string artistFilter="";
    static readonly Color Glass=new Color(.30f,.25f,.21f,.08f), Gold=new Color(.76f,.48f,.21f,.16f), Ink=new Color(1,.985f,.955f,1);

    void Start()
    {
        works=JsonUtility.FromJson<Catalog>(Resources.Load<TextAsset>("GalleryArtworks/catalog").text).artworks;
        textures=new Texture2D[works.Length];state=new GallerySpatialState(works.Length);
        for(int i=0;i<works.Length;i++) { textures[i]=Resources.Load<Texture2D>("GalleryArtworks/"+Path.GetFileNameWithoutExtension(works[i].file));if(PlayerPrefs.GetInt("GalleryFavorite_"+works[i].id,0)==1)state.Favorites.Add(i); }
        reader=FindAnyObjectByType<QuestXRHandReader>();cameraView=Camera.main;
        foreach(var h in FindObjectsByType<OVRHand>())if(h.GetHand()==OVRPlugin.Hand.HandRight){hand=h;break;}
        anchor=new GameObject("Spatial gallery anchor").transform;
        detail=Canvas("Landing and details",anchor,1536,864); detailFade=detail.gameObject.AddComponent<CanvasGroup>();
        immersive=Rect("Immersive carousel",anchor,1,1,0,0);immersiveFade=immersive.gameObject.AddComponent<CanvasGroup>();
        var titleFont=Resources.Load<Font>("GalleryFonts/GallerySerif");if(titleFont!=null)serif=TMP_FontAsset.CreateFontAsset(titleFont);
        BuildDetail();BuildImmersive();BuildIntro();BuildPointer();Render();
        detailFade.alpha=immersiveFade.alpha=welcomeFade.alpha=guideFade.alpha=0;
        Debug.Log("U21_SPATIAL: native gallery ready; six artworks; local hand ray");
        var frost=Resources.Load<Texture2D>("GalleryStableFrost");
        Shader.SetGlobalTexture("_GalleryStableFrost",frost);
        Shader.SetGlobalVector("_GalleryStableFrost_TexelSize",new Vector4(1f/frost.width,1f/frost.height,frost.width,frost.height));
        StartCoroutine(RenderDiagnostics());
    }
    IEnumerator RenderDiagnostics()
    {
        yield return new WaitForSecondsRealtime(2);
        var pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        Debug.Log("U21_RENDER: quality="+QualitySettings.names[QualitySettings.GetQualityLevel()]+" renderScale="+(pipeline!=null?pipeline.renderScale:1)+" msaa="+(pipeline!=null?pipeline.msaaSampleCount:QualitySettings.antiAliasing)+" xrEyes="+UnityEngine.XR.XRSettings.eyeTextureWidth+"x"+UnityEngine.XR.XRSettings.eyeTextureHeight);
    }
    void Update()
    {
        if(cameraView==null)cameraView=Camera.main;
        if(!positioned&&cameraView!=null)
        {
            bool headTracked=false;
            UnityEngine.XR.InputTracking.GetNodeStates(headNodes);
            foreach(var node in headNodes)if(node.nodeType==UnityEngine.XR.XRNode.Head&&node.tracked){headTracked=true;break;}
#if UNITY_EDITOR
            headTracked=true;
#endif
            if(!headTracked)placementAt=-1;
            else { if(placementAt<0)placementAt=Time.unscaledTime; if(Time.unscaledTime-placementAt>.7f)Recenter(); }
        }
        if(bridge==null&&reader!=null){bridge=reader.GetComponent<QuestHandTcpBridge>();if(bridge!=null){bridge.GestureReceived+=Gesture;bridge.StaticGestureChanged+=StaticGesture;}}
        if(pendingStatic!=null&&introStep==2&&positioned&&reader!=null&&reader.HasFreshTracking&&Time.unscaledTime>=nextAction)
        {string gesture=pendingStatic;pendingStatic=null;Gesture(gesture);}
        float step=Time.unscaledDeltaTime*6;
        detailFade.alpha=Mathf.MoveTowards(detailFade.alpha,positioned&&introStep==2&&!state.Immersive?1:0,step);
        immersiveFade.alpha=Mathf.MoveTowards(immersiveFade.alpha,positioned&&introStep==2&&state.Immersive?1:0,step);
        detail.gameObject.SetActive(introStep==2&&(!state.Immersive||detailFade.alpha>0));
        immersive.gameObject.SetActive(introStep==2&&(state.Immersive||immersiveFade.alpha>0));
        welcomeFade.alpha=Mathf.MoveTowards(welcomeFade.alpha,positioned&&introStep==0?1:0,step);
        guideFade.alpha=Mathf.MoveTowards(guideFade.alpha,positioned&&introStep==1?1:0,step);
        welcome.gameObject.SetActive(introStep==0||welcomeFade.alpha>0);
        guide.gameObject.SetActive(introStep==1||guideFade.alpha>0);
        status.text=(reader!=null&&reader.HasFreshTracking?"HAND TRACKED":"WAITING FOR RIGHT HAND")+"  /  Pinch: select   Swipe: browse   Thumbs up: favorite   1: immersive   2: details   3: favorites";
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
        if(Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame){Point();if(hovered!=null)hovered.action();}
        if(Keyboard.current!=null){if(Keyboard.current.leftArrowKey.wasPressedThisFrame)Move(-1);if(Keyboard.current.rightArrowKey.wasPressedThisFrame)Move(1);if(Keyboard.current.rKey.wasPressedThisFrame)Recenter();}
#endif
    }
    void LateUpdate(){Point();}
    public void Recenter()
    {
        PlaceGallery(false);
    }
    void SystemRecenter() { if(positioned)PlaceGallery(true); }
    void PlaceGallery(bool systemRecenter)
    {
        cameraView=QuestGalleryRecenter.CenterCamera(cameraView);
        if(cameraView==null||anchor==null)return;
        Vector3 forward=Vector3.ProjectOnPlane(systemRecenter?QuestGalleryRecenter.SystemForward(cameraView):cameraView.transform.forward,Vector3.up).normalized;if(forward.sqrMagnitude<.1f)forward=Vector3.forward;
        anchor.SetPositionAndRotation(cameraView.transform.position+forward*2.2f-Vector3.up*.04f,Quaternion.LookRotation(forward));positioned=true;
        var room=FindAnyObjectByType<QuestGalleryEnvironment>();if(room==null)room=new GameObject("Gallery room").AddComponent<QuestGalleryEnvironment>();room.Place(cameraView,forward);
        Shader.SetGlobalMatrix("_GalleryRoomWorldToLocal",room.transform.worldToLocalMatrix);
        Debug.Log("U21_GLASS: Liquid Glass profile 20261013; neutral diffusion; room-locked stereo sampling");
    }
    void BuildIntro()
    {
        welcome=Canvas("Welcome",anchor,1536,864);welcomeFade=welcome.gameObject.AddComponent<CanvasGroup>();
        var card=Panel("Welcome glass",welcome,680,360,0,70,Glass);Radius(card,32);
        var eyebrow=Text(card,"WELCOME TO THE",600,40,0,112,22,TextAlignmentOptions.Center);eyebrow.characterSpacing=7;
        var heading=Text(card,"Art Gallery",620,100,0,34,72,TextAlignmentOptions.Center);Serif(heading);
        Rule(card,540,-36);
        Text(card,"A stationary VR experience for art,\ninteraction, and discovery.",590,80,0,-108,25,TextAlignmentOptions.Center);
        var enter=Button(welcome,"Single Click to Enter  >",420,80,0,-224,()=>SetIntro(1));Radius(enter,40);
        guide=Canvas("How to explore",anchor,1536,864);guideFade=guide.gameObject.AddComponent<CanvasGroup>();
        Text(guide,"How to Explore",1400,76,0,340,52,TextAlignmentOptions.Center);
        Text(guide,"Point with your right hand. Use the gestures below to explore.",1400,46,0,268,25,TextAlignmentOptions.Center);
        string[] names={"Hover / Point","Single Click","Swipe Left / Right","Thumbs Up / Down"};
        string[] captions={"Aim the hand ray\nHighlight a target","Brief pinch and release\nSelect / Confirm","Left: next artwork\nRight: previous artwork","Up: add to Favorites\nDown: remove favorite"};
        GalleryMenuIcon.Kind[] symbols={GalleryMenuIcon.Kind.Point,GalleryMenuIcon.Kind.Pinch,GalleryMenuIcon.Kind.Swipe,GalleryMenuIcon.Kind.Thumb};
        for(int i=0;i<4;i++)
        {
            var panel=Panel(names[i],guide,300,340,-498+i*332,40,Glass);Radius(panel,26);
            Icon(panel,symbols[i],110,0,74);
            Text(panel,names[i],280,44,0,-26,25,TextAlignmentOptions.Center);Rule(panel,48,-62);
            Text(panel,captions[i],276,76,0,-112,21,TextAlignmentOptions.Center);
        }
        string[] shortcuts={"1  ·  Immersive Mode","2  ·  Home Details","3  ·  Favorites Details"};
        for(int i=0;i<3;i++){var panel=Panel("Number gesture "+(i+1),guide,310,86,-332+i*332,-208,Glass);Radius(panel,26);Text(panel,shortcuts[i],294,62,0,0,22,TextAlignmentOptions.Center);}
        Text(guide,"Hold up 1, 2 or 3 fingers for the corresponding shortcut.",1300,38,0,-274,20,TextAlignmentOptions.Center);
        var confirm=Button(guide,"Confirm and Enter  >",430,76,0,-350,()=>SetIntro(2));Radius(confirm,38);
    }
    void SetIntro(int step)
    {
        introStep=step;nextAction=Time.unscaledTime+.35f;hovered=null;
        if(step==2){state.Navigate(GallerySpatialState.Section.Home);Render();}
        Debug.Log("U21_SPATIAL: intro="+step);
    }
    void BuildDetail()
    {
        var nav=Panel("Navigation",detail,112,660,-704,12,Glass);Radius(nav,56);
        string[] labels={"Home","Browse","Favorites","Info","Search"};
        for(int i=0;i<labels.Length;i++)
        {
            int item=i;var button=Button(nav,labels[i],96,94,0,252-i*126,()=>Navigate(item));navigation[i]=button.GetComponent<Image>();Radius(button,24);
            var label=button.GetComponentInChildren<TMP_Text>();label.fontSizeMax=19;label.fontSizeMin=17;label.rectTransform.sizeDelta=new Vector2(94,27);label.rectTransform.anchoredPosition=new Vector2(0,-26);
            var icon=Rect("Menu icon",button,31,31,0,15).gameObject.AddComponent<GalleryMenuIcon>();icon.kind=(GalleryMenuIcon.Kind)i;icon.color=Ink;icon.raycastTarget=false;
        }
        var strip=Panel("Collection thumbnails",detail,174,748,-546,-18,Glass);
        stripTitle=Text(strip,"Collection",144,54,0,331,22);
        for(int i=0;i<works.Length;i++)
        {
            int index=i;var b=Button(strip,"",148,101,0,252-i*111,()=>Select(index));thumbFrames[i]=b.GetComponent<Image>();Radius(b,12);
            thumbs[i]=Art(b,works[i],textures[i],140,93);
        }
        empty=Text(strip,"No favorites yet.\n\nUse the heart or thumbs up to save a painting.",144,300,0,0,20,TextAlignmentOptions.Center);
        artworkArea=Rect("Artwork",detail,752,708,-65,12);mainArt=Art(artworkArea,works[0],textures[0],752,708);
        searchArea=Panel("Search and information",detail,752,708,-65,12,Glass);
        infoArea=Panel("Artwork information",detail,374,748,520,12,Glass);
        var share=Button(infoArea,"",48,48,73,325,()=>{state.Navigate(GallerySpatialState.Section.Info);Render();});Radius(share,24);
        Icon(share,GalleryMenuIcon.Kind.Share,26,0,0);
        var fav=Button(infoArea,"",48,48,133,325,ToggleFavorite);Radius(fav,24);Icon(fav,GalleryMenuIcon.Kind.Favorites,28,0,0);
        favorite=Text(fav,"",1,1,0,0,1);favorite.gameObject.SetActive(false);
        artist=Text(infoArea,"",324,82,0,233,24);artist.fontStyle=FontStyles.Bold;Rule(infoArea,324,175);
        title=Text(infoArea,"",324,84,0,110,26);
        metadata=Text(infoArea,"",324,110,0,-2,21);description=Text(infoArea,"",324,190,0,-158,21);
        license=Text(infoArea,"",324,36,0,-270,14);license.gameObject.SetActive(false);
        var enter=Button(infoArea,"Enter Immersive Mode  >",338,72,0,-311,()=>Navigate(1));Radius(enter,36);
        Button(detail,"Recenter",100,32,704,413,Recenter);
        status=Text(detail,"",1500,28,0,-422,13,TextAlignmentOptions.Center);status.gameObject.SetActive(false);
    }
    void LayoutDetailText()
    {
        // Pack the text by its actual wrapped height instead of reserving empty blocks.
        float top=155;
        foreach(var text in new[]{title,metadata,description})
        {
            float height=text.GetPreferredValues(text.text,324,Mathf.Infinity).y;
            text.rectTransform.sizeDelta=new Vector2(324,height);
            text.rectTransform.anchoredPosition=new Vector2(0,top-height*.5f);
            top-=height+(text==title?14:20);
        }
    }
    void BuildImmersive()
    {
        for(int i=0;i<5;i++)
        {
            int slot=i;var c=Canvas("Sliding artwork "+i,immersive,730,850);cards[i]=c;
            var mount=Rect("Artwork",c,720,610,0,106);carousel[i]=Art(mount,works[0],textures[0],720,610);
            var hit=mount.gameObject.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=false;
            targets.Add(new Target{rect=mount,image=hit,tint=Color.clear,action=()=>{if(slot==2){state.Back();Render();}else Move(slot<2?-1:1);}});
            var caption=Panel("Artwork caption",c,660,164,0,-302,Glass);captions[i]=caption;caption.gameObject.SetActive(i==2);Radius(caption,24);
            carouselTitles[i]=Text(caption,"",540,74,0,33,29,TextAlignmentOptions.Center);carouselTitles[i].fontStyle=FontStyles.Bold;
            if(i==2)
            {
                var heart=Button(caption,"",50,50,277,42,ToggleFavorite);Radius(heart,25);Icon(heart,GalleryMenuIcon.Kind.Favorites,29,0,0);hearts[i]=Text(heart,"",1,1,0,0,1);hearts[i].gameObject.SetActive(false);immersiveFavorite=hearts[i];
                var view=Button(caption,"View Details  >",264,48,0,-43,()=>{state.Back();Render();});Radius(view,24);
            }
            if(i==1||i==3)
            {
                int direction=i==1?-1:1;var arrow=Button(c,i==1?"<":">",100,100,i==1?-340:340,106,()=>Move(direction));Radius(arrow,50);
                var glyph=arrow.GetComponentInChildren<TMP_Text>();glyph.fontSizeMax=44;glyph.fontSizeMin=42;
            }
            ResetCard(i);
        }
        var controls=Canvas("Browse mode",immersive,400,150);controls.localPosition=new Vector3(0,-.83f,0);
        var browse=Button(controls,"Browse Mode",300,136,0,0,()=>{state.Back();Render();});Radius(browse,68);
        var label=browse.GetComponentInChildren<TMP_Text>();label.rectTransform.anchoredPosition=new Vector2(0,-14);label.rectTransform.sizeDelta=new Vector2(270,35);label.fontSizeMax=25;
        Icon(browse,GalleryMenuIcon.Kind.Carousel,58,0,32);Text(browse,"•  •  •",130,22,0,-47,20,TextAlignmentOptions.Center);

    }
    static void Serif(TMP_Text text){var owner=FindAnyObjectByType<QuestGallerySpatial>();if(owner!=null&&owner.serif!=null)text.font=owner.serif;}
    static void Rule(Transform parent,float width,float y){var r=Rect("Divider",parent,width,1,0,y);var image=r.gameObject.AddComponent<Image>();image.color=new Color(1,.96f,.88f,.65f);image.raycastTarget=false;}
    static void Icon(Transform parent,GalleryMenuIcon.Kind kind,float size,float x,float y){var icon=Rect("Icon",parent,size,size,x,y).gameObject.AddComponent<GalleryMenuIcon>();icon.kind=kind;icon.color=Ink;icon.raycastTarget=false;}
    static void Radius(RectTransform r,float value){r.GetComponent<Image>().material.SetFloat("_Radius",value);}
    Vector3 CardPosition(int slot){int d=slot-2;return new Vector3(d*.96f,0,Mathf.Abs(d)*.24f);}
    float CardScale(int slot){return slot==2?1:Mathf.Abs(slot-2)==1?.70f:.48f;}
    void ResetCard(int i){cards[i].localPosition=CardPosition(i);cards[i].localRotation=Quaternion.Euler(0,(i-2)*16,0);cards[i].localScale=Vector3.one*.00165f*CardScale(i);cards[i].gameObject.SetActive(i>=1&&i<=3);}
    IEnumerator SlideCards(int direction)
    {
        for(int i=0;i<5;i++){cards[i].gameObject.SetActive(true);captions[i].gameObject.SetActive(false);}
        float elapsed=0;
        while(elapsed<.42f)
        {
            elapsed+=Time.unscaledDeltaTime;float t=Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/.42f));
            for(int i=0;i<5;i++)
            {
                int to=i-direction;cards[i].localPosition=Vector3.Lerp(CardPosition(i),CardPosition(to),t);
                cards[i].localRotation=Quaternion.Euler(0,Mathf.Lerp((i-2)*16,(to-2)*16,t),0);
                cards[i].localScale=Vector3.one*.00165f*Mathf.Lerp(CardScale(i),CardScale(to),t);
                float visibility=Mathf.Lerp(i>=1&&i<=3?1:0,to>=1&&to<=3?1:0,t);
                var group=cards[i].GetComponent<CanvasGroup>();if(group==null)group=cards[i].gameObject.AddComponent<CanvasGroup>();group.alpha=visibility;
            }
            yield return null;
        }
        slide=null;Render();
    }
    void Navigate(int item)
    {
        artistFilter="";
        if(item==1)state.Enter();else state.Navigate(item==2?GallerySpatialState.Section.Favorites:item==3?GallerySpatialState.Section.Info:item==4?GallerySpatialState.Section.Search:GallerySpatialState.Section.Home);
        Render();
    }
    void Select(int index){state.Select(index);if(state.CurrentSection==GallerySpatialState.Section.Search)state.Navigate(GallerySpatialState.Section.Home);Render();}
    void Move(int direction){if(slide!=null)return;int before=state.Index;if(!state.Move(direction))return;if(state.Immersive&&before!=state.Index)slide=StartCoroutine(SlideCards(direction));else Render();}
    void ToggleFavorite(){state.ToggleFavorite();SaveFavorites();Render();}
    void SaveFavorites(){for(int i=0;i<works.Length;i++)PlayerPrefs.SetInt("GalleryFavorite_"+works[i].id,state.Favorites.Contains(i)?1:0);PlayerPrefs.Save();}
    void Render()
    {
        if(slide!=null){StopCoroutine(slide);slide=null;}
        Artwork a=works[state.Index];mainArt.texture=textures[state.Index];Fit(mainArt.rectTransform,a.ratio,752,708);UpdateArtMaterial(mainArt);
        artist.text=a.artist.ToUpperInvariant()+"\n<size=80%>"+a.year+"</size>";title.text=a.title;metadata.text=a.medium;description.text=a.description;LayoutDetailText();license.text="IMAGE LICENSE\n"+a.license;
        favorite.text=state.Favorites.Contains(state.Index)?"Favorited":"Favorite";immersiveFavorite.text=favorite.text;
        SetHeart(favorite);SetHeart(immersiveFavorite);
        stripTitle.text=(state.CurrentSection==GallerySpatialState.Section.Favorites?"Favorites":"Collection")+"\n<size=65%>"+(state.CurrentSection==GallerySpatialState.Section.Favorites?state.Favorites.Count:works.Length)+" artworks</size>";
        for(int i=0;i<navigation.Length;i++){bool selected=i==2?state.CurrentSection==GallerySpatialState.Section.Favorites:i==0?state.CurrentSection==GallerySpatialState.Section.Home:i==3?state.CurrentSection==GallerySpatialState.Section.Info:i==4?state.CurrentSection==GallerySpatialState.Section.Search:false;var target=targets.Find(t=>t.image==navigation[i]);if(target!=null)target.tint=selected?Gold:Glass;navigation[i].material.SetFloat("_Highlight",selected?1:0);var icon=navigation[i].GetComponentInChildren<GalleryMenuIcon>();icon.filled=i==2&&selected;icon.SetVerticesDirty();}
        bool favorites=state.CurrentSection==GallerySpatialState.Section.Favorites;int row=0;
        for(int i=0;i<works.Length;i++)
        {
            bool show=!favorites||state.Favorites.Contains(i);var t=thumbFrames[i].rectTransform;t.gameObject.SetActive(show);
            if(show)t.anchoredPosition=new Vector2(0,252-row++*111);
            thumbFrames[i].color=i==state.Index?Gold:Glass;
            foreach(var target in targets)if(target.rect==t)target.tint=thumbFrames[i].color;
        }
        empty.gameObject.SetActive(favorites&&row==0);
        bool auxiliary=state.CurrentSection==GallerySpatialState.Section.Info||state.CurrentSection==GallerySpatialState.Section.Search;
        searchArea.gameObject.SetActive(auxiliary);artworkArea.gameObject.SetActive(!auxiliary);if(auxiliary)RenderAuxiliary();
        for(int slot=0;slot<5;slot++)
        {
            ResetCard(slot);captions[slot].gameObject.SetActive(slot==2);var group=cards[slot].GetComponent<CanvasGroup>();if(group!=null)group.alpha=1;
            int index=Neighbor(slot-2);carousel[slot].texture=textures[index];Fit(carousel[slot].rectTransform,works[index].ratio,720,610);
            UpdateArtMaterial(carousel[slot]);
            carouselTitles[slot].text=works[index].title+"\n<size=65%><b>"+works[index].artist+" · "+works[index].year+"</b></size>";
        }
        Debug.Log("U21_SPATIAL: view="+(state.Immersive?"immersive":"details")+" artwork="+a.id+" favorites="+state.Favorites.Count);
    }
    void SetHeart(TMP_Text label){var icon=label.transform.parent.GetComponentInChildren<GalleryMenuIcon>();if(icon!=null){icon.filled=state.Favorites.Contains(state.Index);icon.SetVerticesDirty();}var image=label.transform.parent.GetComponent<Image>();var target=targets.Find(t=>t.image==image);if(target!=null)target.tint=state.Favorites.Contains(state.Index)?Gold:Glass;}
    int Neighbor(int direction)
    {
        int index=state.Index,sign=direction<0?-1:1;
        for(int step=0;step<Mathf.Abs(direction);step++)
            for(int n=1;n<=works.Length;n++){int candidate=(index+sign*n+works.Length)%works.Length;if(state.CurrentSection!=GallerySpatialState.Section.Favorites||state.Favorites.Contains(candidate)){index=candidate;break;}}
        return index;
    }
    void RenderAuxiliary()
    {
        // Remove old targets before rebuilding this small optional panel.
        targets.RemoveAll(t=>t.rect==null||t.rect.IsChildOf(searchArea));
        for(int i=searchArea.childCount-1;i>=0;i--)
        {
            var go=searchArea.GetChild(i).gameObject;
            foreach(var image in go.GetComponentsInChildren<Image>(true))if(materials.Remove(image.material))Destroy(image.material);
            go.SetActive(false);Destroy(go);
        }
        if(state.CurrentSection==GallerySpatialState.Section.Info)
        {
            Text(searchArea,"BEYOND THE FRAME",630,60,0,270,34,TextAlignmentOptions.Center);
            Text(searchArea,"Point with your right hand. Pinch to select.\n\nSwipe left for the next artwork; swipe right for the previous one.\n\nThumbs up saves the current painting. Thumbs down removes it. Raise one finger to enter immersive mode, two for details, three for favorites.\n\nArtwork images are public domain. Your favorites stay on this headset.",610,450,0,-10,27);
            return;
        }
        Text(searchArea,"Find an artwork",630,60,0,286,34,TextAlignmentOptions.Center);
        string[] filters={"All","van Gogh","Monet","Vermeer","Klimt"};
        for(int n=0;n<filters.Length;n++){string filter=n==0?"":filters[n];Button(searchArea,filters[n],126,54,-274+n*137,216,()=>{artistFilter=filter;RenderAuxiliary();});}
        int row=0;for(int i=0;i<works.Length;i++)if(artistFilter==""||works[i].artist.Contains(artistFilter))
        {int index=i;Button(searchArea,works[i].title+"  /  "+works[i].artist,650,68,0,125-row++*78,()=>Select(index));}
    }
    void StaticGesture(string g){pendingStatic=introStep==2&&(g=="thumbs_up"||g=="thumbs_down"||g=="number_1"||g=="number_2"||g=="number_3")?g:null;}
    void Gesture(string g)
    {
        if(!isActiveAndEnabled||reader==null||!reader.HasFreshTracking||!positioned||Time.unscaledTime<nextAction)return;
        Point();bool applied=true;
        if(introStep<2)
        {
            if(g=="single_click"&&hovered!=null){hovered.action();nextAction=Time.unscaledTime+.35f;}
            return;
        }
        switch(g){case "single_click":if(hovered==null)return;hovered.action();break;case "swipe_left":Move(1);break;case "swipe_right":Move(-1);break;case "thumbs_up":state.Like(true);SaveFavorites();Render();break;case "thumbs_down":state.Like(false);SaveFavorites();Render();break;case "number_1":state.Enter();Render();break;case "number_2":Navigate(0);break;case "number_3":Navigate(2);break;default:applied=false;break;}
        if(applied){nextAction=Time.unscaledTime+(g=="single_click"?.25f:.45f);Debug.Log("U21_SPATIAL: gesture="+g);}
    }
    void BuildPointer()
    {
        cursor=GameObject.CreatePrimitive(PrimitiveType.Sphere);cursor.name="Native hand cursor";Destroy(cursor.GetComponent<Collider>());cursor.transform.localScale=Vector3.one*.013f;
        var m=new Material(Resources.Load<Shader>("QuestGallerySurface"));m.color=new Color(1,.88f,.65f);materials.Add(m);cursor.GetComponent<Renderer>().sharedMaterial=m;
        rayLine=new GameObject("Native hand ray").AddComponent<LineRenderer>();rayLine.sharedMaterial=m;rayLine.positionCount=2;rayLine.startWidth=.0015f;rayLine.endWidth=.0007f;rayLine.useWorldSpace=true;
    }
    void Point()
    {
        bool valid=positioned&&hand!=null&&hand.IsTracked&&hand.IsPointerPoseValid&&hand.PointerPose!=null&&reader!=null&&reader.HasFreshTracking;Ray ray=default;
        if(valid)ray=new Ray(hand.PointerPose.position,hand.PointerPose.forward);
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
        if(positioned&&cameraView!=null&&Mouse.current!=null){valid=true;ray=cameraView.ScreenPointToRay(Mouse.current.position.ReadValue());}
#endif
        hovered=null;float distance=5;bool hit=false;
        if(valid&&slide==null)
        {
            foreach(var surface in surfaces)if(Visible(surface)&&Intersect(surface,ray,out float d)&&d<distance){distance=d;hit=true;}
            float targetDistance=5;
            foreach(var target in targets)if(Visible(target.rect)&&Intersect(target.rect,ray,out float d)&&d<targetDistance){targetDistance=d;hovered=target;}
        }
        cursor.SetActive(valid&&hit);rayLine.enabled=valid&&hit;
        if(valid&&hit){Vector3 p=ray.GetPoint(distance)-ray.direction*.008f;cursor.transform.position=p;rayLine.SetPosition(0,ray.origin);rayLine.SetPosition(1,p);}
        foreach(var target in targets)if(target.image!=null)
        {
            if(target.image.material.shader.name!="Quest/GalleryGlass")continue;
            Color color=target==hovered?Gold:target.tint;
            if(Array.IndexOf(navigation,target.image)>=0&&target!=hovered&&target.tint!=Gold)color.a=0;
            // Smooth only the visual feedback; hit-testing and click timing stay immediate.
            float visualStep=1-Mathf.Exp(-12*Time.unscaledDeltaTime);
            target.image.color=Color.Lerp(target.image.color,color,visualStep);
            target.image.material.SetFloat("_TintAlpha",target.image.color.a);
            if(target==hovered&&hit)
            {
                Vector3 local=target.rect.InverseTransformPoint(ray.GetPoint(distance));
                Rect rect=target.rect.rect;
                target.image.material.SetVector("_PointerUV",new Vector4((local.x-rect.xMin)/rect.width,(local.y-rect.yMin)/rect.height,0,0));
            }
            float highlight=target==hovered||target.tint==Gold?1:0;
            target.image.material.SetFloat("_Highlight",Mathf.Lerp(target.image.material.GetFloat("_Highlight"),highlight,visualStep));
        }
    }
    bool Visible(RectTransform rect)
    {
        if(rect==null||!rect.gameObject.activeInHierarchy)return false;
        if(introStep==0)return rect.IsChildOf(welcome);
        if(introStep==1)return rect.IsChildOf(guide);
        return state.Immersive?rect.IsChildOf(immersive):rect.IsChildOf(detail);
    }
    static bool Intersect(RectTransform r,Ray ray,out float distance)
    {
        if(new Plane(r.forward,r.position).Raycast(ray,out distance)&&distance>0&&distance<=5){Vector3 p=r.InverseTransformPoint(ray.GetPoint(distance));return r.rect.Contains(new Vector2(p.x,p.y));}return false;
    }
    RectTransform Canvas(string name,Transform parent,float width,float height)
    {
        var r=Rect(name,parent,width,height,0,0);r.localScale=Vector3.one*.00165f;
        var c=r.gameObject.AddComponent<Canvas>();c.renderMode=RenderMode.WorldSpace;c.worldCamera=cameraView;c.sortingOrder=10;surfaces.Add(r);return r;
    }
    static RectTransform Rect(string name,Transform parent,float width,float height,float x,float y)
    {
        var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.sizeDelta=new Vector2(width,height);r.anchoredPosition=new Vector2(x,y);return r;
    }
    RectTransform Panel(string name,Transform parent,float w,float h,float x,float y,Color tint)
    {
        var r=Rect(name,parent,w,h,x,y);var image=r.gameObject.AddComponent<Image>();image.color=tint;image.raycastTarget=false;
        var material=new Material(Resources.Load<Shader>("QuestGalleryGlass"));material.SetColor("_Color",Color.white);material.SetFloat("_TintAlpha",tint.a);material.SetVector("_RectSize",new Vector4(w,h,0,0));material.SetFloat("_Radius",Mathf.Min(22,Mathf.Min(w,h)*.18f));// One explicit profile for welcome, guide, menus, details and immersive controls.
        material.SetFloat("_BodyOpacity",.72f);
        material.SetFloat("_FrostLOD",5.3f);material.SetFloat("_BorderPixels",1.7f);
        material.SetFloat("_RimStrength",.28f);
        image.material=material;materials.Add(material);return r;
    }
    RectTransform Button(Transform parent,string label,float w,float h,float x,float y,Action action)
    {
        var r=Panel(label==""?"Artwork selector":label,parent,w,h,x,y,Glass);Text(r,label,w-14,h-8,0,0,21,TextAlignmentOptions.Center);
        targets.Add(new Target{rect=r,image=r.GetComponent<Image>(),tint=Glass,action=action});return r;
    }
    static TMP_Text Text(Transform parent,string value,float w,float h,float x,float y,int fontSize,TextAlignmentOptions align=TextAlignmentOptions.TopLeft)
    {
        var r=Rect("Text",parent,w,h,x,y);var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=TMP_Settings.defaultFontAsset;t.text=value;t.fontSize=fontSize;t.color=Ink;t.alignment=align;t.raycastTarget=false;t.enableAutoSizing=true;t.fontSizeMax=fontSize;t.fontSizeMin=fontSize-2;t.overflowMode=TextOverflowModes.Overflow;return t;
    }
    RawImage Art(Transform parent,Artwork a,Texture texture,float w,float h)
    {var r=Rect("Artwork image",parent,w,h,0,0);var image=r.gameObject.AddComponent<RawImage>();image.texture=texture;image.raycastTarget=false;Fit(r,a.ratio,w,h);var m=new Material(Resources.Load<Shader>("QuestGalleryArtwork"));image.material=m;materials.Add(m);UpdateArtMaterial(image);return image;}
    static void UpdateArtMaterial(RawImage image){image.material.SetVector("_RectSize",new Vector4(image.rectTransform.rect.width,image.rectTransform.rect.height,0,0));}
    static void Fit(RectTransform r,float ratio,float w,float h){float height=Mathf.Min(h,w/Mathf.Max(.1f,ratio));r.sizeDelta=new Vector2(height*ratio,height);}
    void OnEnable()
    {
        var recenter=GetComponent<QuestGalleryRecenter>();
        if(recenter==null)recenter=gameObject.AddComponent<QuestGalleryRecenter>();
        recenter.PoseRecentered+=SystemRecenter;
        recenter.WearRecentered+=Recenter;
        if(anchor!=null)anchor.gameObject.SetActive(true);
    }
    void OnDisable(){var recenter=GetComponent<QuestGalleryRecenter>();if(recenter!=null){recenter.PoseRecentered-=SystemRecenter;recenter.WearRecentered-=Recenter;}if(anchor!=null)anchor.gameObject.SetActive(false);if(cursor!=null)cursor.SetActive(false);if(rayLine!=null)rayLine.enabled=false;}
    void OnDestroy()
    {
        if(bridge!=null){bridge.GestureReceived-=Gesture;bridge.StaticGestureChanged-=StaticGesture;}
        if(serif!=null){Destroy(serif.material);foreach(var atlas in serif.atlasTextures)Destroy(atlas);Destroy(serif);}
        foreach(var m in materials)Destroy(m);if(anchor!=null)Destroy(anchor.gameObject);if(cursor!=null)Destroy(cursor);if(rayLine!=null)Destroy(rayLine.gameObject);
    }
}
