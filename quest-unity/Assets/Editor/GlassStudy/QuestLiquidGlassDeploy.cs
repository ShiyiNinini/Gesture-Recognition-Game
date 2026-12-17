using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class QuestLiquidGlassDeploy
{
    public static void CaptureAndBuild()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var camera=new GameObject("Stable glass capture").AddComponent<Camera>();
        camera.transform.position=new Vector3(0,1.6f,0);camera.fieldOfView=58;camera.nearClipPlane=.05f;camera.farClipPlane=90;
        var room=new GameObject("Approved gallery background").AddComponent<QuestGalleryEnvironment>();room.Place(camera,Vector3.forward);
        var target=new RenderTexture(2400,1350,24);target.Create();camera.targetTexture=target;camera.Render();RenderTexture.active=target;
        var texture=new Texture2D(2400,1350,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,2400,1350),0,0);texture.Apply();
        const string path="Assets/Resources/GalleryStableFrost.png";File.WriteAllBytes(path,texture.EncodeToPNG());
        camera.targetTexture=null;RenderTexture.active=null;Object.DestroyImmediate(target);Object.DestroyImmediate(texture);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.mipmapEnabled=true;importer.filterMode=FilterMode.Trilinear;importer.wrapMode=TextureWrapMode.Clamp;importer.maxTextureSize=4096;
        var android=importer.GetPlatformTextureSettings("Android");android.overridden=true;android.maxTextureSize=4096;android.format=TextureImporterFormat.ASTC_6x6;importer.SetPlatformTextureSettings(android);importer.SaveAndReimport();
        Debug.Log("U21_GLASS_DEPLOY: approved neutral Liquid Glass; stable room capture 2400x1350 / FOV58");
        QuestGalleryDemoBuild.Build();
    }
}
