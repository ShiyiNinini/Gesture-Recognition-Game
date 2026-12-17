using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

// Place once after donning/resuming, and notify views after a system origin recenter.
public sealed class QuestGalleryRecenter : MonoBehaviour
{
    public event Action PoseRecentered;
    public event Action WearRecentered;
    readonly List<XRInputSubsystem> inputs = new List<XRInputSubsystem>();
    readonly List<XRNodeState> nodes = new List<XRNodeState>();
    OVRDisplay display;
    float refreshAt, applyAt;
    int requestedFrame;
    bool pending;
    bool pendingWear, hadTracking, lostTracking;
    float trackingLostAt, stableSince = -1;
    Vector3 previousHeadPosition;
    Quaternion previousHeadRotation;
    bool hasHeadSample;
    int lastSampleFrame = -1;
    int previousSleepTimeout;

    void OnEnable()
    {
        refreshAt = 0;
        previousSleepTimeout = Screen.sleepTimeout;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        OVRManager.HMDMounted += HeadsetMounted;
        OVRManager.HMDUnmounted += HeadsetRemoved;
        hadTracking = lostTracking = hasHeadSample = false;
        QueueWearRecenter("enabled");
        RefreshSubscriptions();
        Application.onBeforeRender += ApplyRecenter;
    }

    public static Camera CenterCamera(Camera fallback)
    {
        var rig = fallback != null ? fallback.GetComponentInParent<OVRCameraRig>() : null;
        if (rig == null) rig = FindAnyObjectByType<OVRCameraRig>();
        var center = rig != null && rig.centerEyeAnchor != null
            ? rig.centerEyeAnchor.GetComponent<Camera>() : null;
        return center != null ? center : fallback;
    }

    public static Vector3 SystemForward(Camera camera)
    {
        var rig = camera.GetComponentInParent<OVRCameraRig>();
        // Floor-level recenter defines the new tracking-space +Z as the requested front.
        // Sampling gaze here also includes any head turn made after pressing Meta.
        return rig != null && rig.trackingSpace != null
            ? rig.trackingSpace.forward : camera.transform.forward;
    }

    void Update()
    {
        // OVRManager and the XR loader may initialize after this component.
        if (Time.unscaledTime >= refreshAt) RefreshSubscriptions();
        bool tracked = HeadTracked();
        if (!tracked)
        {
            if (hadTracking && !lostTracking) { lostTracking = true; trackingLostAt = Time.unscaledTime; }
            stableSince = -1;
            hasHeadSample = false;
        }
        else
        {
            if (lostTracking && Time.unscaledTime - trackingLostAt >= 1f)
                QueueWearRecenter("tracking recovered");
            lostTracking = false;
            hadTracking = true;
        }
    }

    bool HeadTracked()
    {
        InputTracking.GetNodeStates(nodes);
        foreach (var node in nodes)
            if (node.nodeType == XRNode.Head && node.tracked) return true;
        return false;
    }

    void HeadsetMounted() { QueueWearRecenter("headset mounted"); }
    void HeadsetRemoved()
    {
        pending = false;
        pendingWear = false;
        stableSince = -1;
        hasHeadSample = false;
        Debug.Log("U21_AUTO_CENTER: headset removed");
    }
    void OnApplicationPause(bool paused)
    {
        if (!paused && isActiveAndEnabled) QueueWearRecenter("application resumed");
    }
    void QueueWearRecenter(string reason)
    {
        pendingWear = true;
        stableSince = -1;
        hasHeadSample = false;
        Debug.Log("U21_AUTO_CENTER: waiting for stable head pose; reason=" + reason);
    }

    void RefreshSubscriptions()
    {
        refreshAt = Time.unscaledTime + 1f;
        if (display != OVRManager.display)
        {
            if (display != null) display.RecenteredPose -= QueueRecenter;
            display = OVRManager.display;
            if (display != null) display.RecenteredPose += QueueRecenter;
        }
        foreach (var input in inputs) input.trackingOriginUpdated -= OriginUpdated;
        inputs.Clear();
        SubsystemManager.GetSubsystems(inputs);
        foreach (var input in inputs) input.trackingOriginUpdated += OriginUpdated;
    }

    void OriginUpdated(XRInputSubsystem input) { QueueRecenter(); }

    void QueueRecenter()
    {
        // Coalesce Meta/OpenXR notifications and avoid sampling the pre-reset camera pose.
        pending = true;
        requestedFrame = Time.frameCount;
        applyAt = Time.unscaledTime + .35f;
        Debug.Log("U21_RECENTER_V2: queued at frame=" + requestedFrame);
    }

    [BeforeRenderOrder(10000)]
    void ApplyRecenter()
    {
        ApplyWearRecenter();
        if (pendingWear) return;
        if (!pending || Time.unscaledTime < applyAt || Time.frameCount <= requestedFrame + 1) return;
        if (!HeadTracked()) return;
        pending = false;
        PoseRecentered?.Invoke();
        var camera = CenterCamera(Camera.main);
        if (camera != null)
        {
            var forward = SystemForward(camera);
            Debug.Log("U21_RECENTER_V2: applied frame=" + Time.frameCount +
                " camera=" + camera.name + " eye=" + camera.transform.position.ToString("F3") +
                " gazeYaw=" + camera.transform.eulerAngles.y.ToString("F2") +
                " originYaw=" + (Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg).ToString("F2"));
        }
    }

    void ApplyWearRecenter()
    {
        if (!pendingWear) return;
        if (lastSampleFrame == Time.frameCount) return;
        lastSampleFrame = Time.frameCount;
        if (OVRManager.instance == null || !OVRManager.instance.isUserPresent ||
            !OVRManager.hasInputFocus || !HeadTracked())
        {
            stableSince = -1;
            hasHeadSample = false;
            return;
        }
        var camera = CenterCamera(Camera.main);
        if (camera == null) return;
        var head = camera.transform;
        // Require a short quiet interval after donning, rather than placing during the lifting motion.
        float dt = Mathf.Max(Time.unscaledDeltaTime, .001f);
        bool stable = hasHeadSample && Vector3.Distance(previousHeadPosition, head.position) / dt < .08f &&
            Quaternion.Angle(previousHeadRotation, head.rotation) / dt < 15f;
        previousHeadPosition = head.position;
        previousHeadRotation = head.rotation;
        hasHeadSample = true;
        if (!stable) { stableSince = -1; return; }
        if (stableSince < 0) stableSince = Time.unscaledTime;
        if (Time.unscaledTime - stableSince < .6f) return;
        pendingWear = false;
        // A wear placement uses the user's current gaze, and supersedes a startup origin reset.
        pending = false;
        WearRecentered?.Invoke();
        Debug.Log("U21_AUTO_CENTER: applied camera=" + camera.name +
            " gazeYaw=" + head.eulerAngles.y.ToString("F2"));
    }

    void OnDisable()
    {
        Application.onBeforeRender -= ApplyRecenter;
        OVRManager.HMDMounted -= HeadsetMounted;
        OVRManager.HMDUnmounted -= HeadsetRemoved;
        Screen.sleepTimeout = previousSleepTimeout;
        if (display != null) display.RecenteredPose -= QueueRecenter;
        display = null;
        foreach (var input in inputs) input.trackingOriginUpdated -= OriginUpdated;
        inputs.Clear();
        pending = false;
        pendingWear = false;
    }
}
