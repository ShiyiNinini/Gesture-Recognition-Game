using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class QuestGalleryRoomPreview
{
    [MenuItem("FYP/Preview Full 3D Gallery Room")]
    public static void Preview()
    {
        if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
        var cam=new GameObject("Preview camera").AddComponent<Camera>();cam.transform.position=new Vector3(0,1.6f,0);cam.fieldOfView=80;cam.nearClipPlane=.05f;cam.farClipPlane=90;
        var room=new GameObject("Full 3D room").AddComponent<QuestGalleryEnvironment>();room.Place(cam,Vector3.forward);
        Directory.CreateDirectory("Builds/Room3DPreview");
        var target=new RenderTexture(1600,1000,24);target.Create();cam.targetTexture=target;
        foreach(int yaw in new[]{0,-75,75,180})
        {
            cam.transform.rotation=Quaternion.Euler(5,yaw,0);cam.Render();RenderTexture.active=target;
            var texture=new Texture2D(1600,1000,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1600,1000),0,0);texture.Apply();
            File.WriteAllBytes("Builds/Room3DPreview/room-"+yaw+".png",texture.EncodeToPNG());Object.DestroyImmediate(texture);
        }
        int triangles=0,renderers=0;foreach(var mf in room.GetComponentsInChildren<MeshFilter>())if(mf.GetComponent<Renderer>().enabled){triangles+=mf.sharedMesh.triangles.Length/3;renderers++;}
        File.WriteAllText("Builds/Room3DPreview/geometry.txt","enabled_mesh_renderers="+renderers+" triangles="+triangles);
        cam.targetTexture=null;RenderTexture.active=null;Object.DestroyImmediate(target);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        Debug.Log("U21_ROOM_PREVIEW: finished triangles="+triangles);
    }
    public static void PreviewAndBuild()
    {
        Preview();
        // Keep the stable frosted backdrop in sync with room materials and layout.
        const string frost="Assets/Resources/GalleryStableFrost.png";
        using(var source=File.OpenRead("Builds/Room3DPreview/room-0.png"))
        using(var destination=File.Create(frost))source.CopyTo(destination);
        AssetDatabase.ImportAsset(frost,ImportAssetOptions.ForceUpdate);
        var importer=(TextureImporter)AssetImporter.GetAtPath(frost);
        importer.mipmapEnabled=true;importer.filterMode=FilterMode.Bilinear;
        importer.wrapMode=TextureWrapMode.Clamp;importer.SaveAndReimport();
        QuestGalleryDemoBuild.Build();
    }
}
