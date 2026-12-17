using UnityEngine;

// Keep the scene's existing script identity while starting the native spatial UI.
public sealed class QuestGalleryDemo : MonoBehaviour
{
    void Start()
    {
        if(GetComponent<QuestGallerySpatial>()==null)gameObject.AddComponent<QuestGallerySpatial>();
        enabled=false;
    }
    public void Recenter() { GetComponent<QuestGallerySpatial>()?.Recenter(); }
    public void ShowNativePanel(bool visible)
    {
        var gallery=GetComponent<QuestGallerySpatial>();
        if(gallery!=null)gallery.enabled=visible;
    }
}
