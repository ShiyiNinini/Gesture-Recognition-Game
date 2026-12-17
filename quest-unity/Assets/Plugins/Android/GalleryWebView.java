package com.fyp.gallery;

import android.app.Activity;
import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.net.Uri;
import android.util.Log;
import android.view.View;
import android.view.ViewGroup;
import android.webkit.*;
import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;

/** Offscreen software WebView -> Unity texture. All WebView calls use the UI thread. */
public final class GalleryWebView {
    private final Activity activity;
    private final int width,height;
    private WebView view;
    private Bitmap bitmap;
    private volatile boolean ready=false,disposed=false,pageLoaded=false;
    private volatile String error="";
    private byte[] frame;
    private boolean capturing=false;
    public GalleryWebView(Activity activity,int width,int height) {
        this.activity=activity;this.width=width;this.height=height;
        activity.runOnUiThread(()->{
            if(disposed)return;
            try {
                view=new WebView(activity);
                view.setLayerType(View.LAYER_TYPE_SOFTWARE,null);
                view.setBackgroundColor(0xfffaf6ed);
                view.getSettings().setJavaScriptEnabled(true);
                view.getSettings().setDomStorageEnabled(true);
                view.getSettings().setUseWideViewPort(true);
                view.getSettings().setLoadWithOverviewMode(true);
                view.getSettings().setAllowFileAccess(false);
                view.getSettings().setAllowContentAccess(false);
                view.setWebChromeClient(new WebChromeClient(){
                    @Override public boolean onConsoleMessage(ConsoleMessage m){Log.i("GalleryWebView",m.message());return true;}
                });
                view.setWebViewClient(new WebViewClient(){
                    @Override public WebResourceResponse shouldInterceptRequest(WebView w,WebResourceRequest r){
                        Uri uri=r.getUrl();
                        if(!"gallery.local".equals(uri.getHost()))return empty();
                        String path=uri.getPath();
                        if(path==null||path.equals("/"))path="/index.html";
                        if(path.contains(".."))return empty();
                        String mime=path.endsWith(".js")?"text/javascript":path.endsWith(".css")?"text/css":path.endsWith(".jpg")?"image/jpeg":path.endsWith(".png")?"image/png":"text/html";
                        try{return new WebResourceResponse(mime,"UTF-8",activity.getAssets().open("gallery"+path));}
                        catch(Exception e){Log.e("GalleryWebView","Asset missing: "+path,e);return empty();}
                    }
                    @Override public boolean shouldOverrideUrlLoading(WebView w,WebResourceRequest r){return !"gallery.local".equals(r.getUrl().getHost());}
                    @Override public void onPageFinished(WebView w,String url){
                        pageLoaded=true;probeReady();
                    }
                    @Override public void onReceivedError(WebView w,WebResourceRequest r,WebResourceError e){if(r.isForMainFrame())error=e.getDescription().toString();}
                });
                // Keep the WebView attached behind Unity, never as a 2D overlay above XR.
                ViewGroup decor=(ViewGroup)activity.getWindow().getDecorView();
                decor.addView(view,0,new ViewGroup.LayoutParams(width,height));
                view.measure(View.MeasureSpec.makeMeasureSpec(width,View.MeasureSpec.EXACTLY),View.MeasureSpec.makeMeasureSpec(height,View.MeasureSpec.EXACTLY));
                view.layout(0,0,width,height);
                bitmap=Bitmap.createBitmap(width,height,Bitmap.Config.ARGB_8888);
                view.loadUrl("https://gallery.local/index.html?quest=1");
            }catch(Exception e){error=e.toString();Log.e("GalleryWebView","Init failed",e);}
        });
    }
    private void probeReady(){
        if(view==null||disposed||ready||!pageLoaded)return;
        view.evaluateJavascript("Boolean(document.getElementById('root')?.children.length)",value->{
            if("true".equals(value)&&!ready){ready=true;Log.i("GalleryWebView","PAGE_READY=true");}
        });
    }
    private static WebResourceResponse empty(){return new WebResourceResponse("text/plain","UTF-8",new ByteArrayInputStream(new byte[0]));}
    public boolean isReady(){return ready;}
    public String getError(){return error;}
    public void input(String json){activity.runOnUiThread(()->{
        if(view==null||!ready||disposed)return;
        view.evaluateJavascript("window.dispatchEvent(new CustomEvent('quest-input',{detail:"+json+"}));",null);
    });}
    public synchronized byte[] takeFrame(){byte[] result=frame;frame=null;return result;}
    public synchronized void requestFrame(){
        if(disposed||capturing||frame!=null)return;
        if(!ready){if(pageLoaded)activity.runOnUiThread(this::probeReady);return;}
        capturing=true;
        activity.runOnUiThread(()->{
            try{
                if(disposed||view==null)return;
                view.draw(new Canvas(bitmap));
                ByteArrayOutputStream out=new ByteArrayOutputStream();
                bitmap.compress(Bitmap.CompressFormat.JPEG,88,out);
                synchronized(this){frame=out.toByteArray();}
            }catch(Exception e){error=e.toString();}
            finally{synchronized(this){capturing=false;}}
        });
    }
    public void dispose(){disposed=true;ready=false;activity.runOnUiThread(()->{
        if(view!=null){ViewGroup parent=(ViewGroup)view.getParent();if(parent!=null)parent.removeView(view);view.stopLoading();view.destroy();view=null;}
        if(bitmap!=null){bitmap.recycle();bitmap=null;}
        synchronized(this){frame=null;}
    });}
}
