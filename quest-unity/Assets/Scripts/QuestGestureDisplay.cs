using TMPro;
using UnityEngine;

public sealed class QuestGestureDisplay : MonoBehaviour
{
    [SerializeField] private QuestXRHandReader handReader;
    [SerializeField] private TMP_Text label;
    [SerializeField, Min(0.1f)] private float displaySeconds = 2f;
    private QuestHandTcpBridge bridge;
    private float clearAt;
    private bool showingGesture;
    private string staticGesture;

    void OnEnable()
    {
        if (handReader == null || label == null)
        {
            Debug.LogError("U21_DISPLAY: Assign Hand Reader and Label in Inspector.", this);
            enabled = false;
            return;
        }
        staticGesture = null;
        ShowResting();
    }

    void Update()
    {
        if (bridge == null)
        {
            bridge = handReader.GetComponent<QuestHandTcpBridge>();
            if (bridge != null)
            {
                bridge.GestureReceived += ShowGesture;
                bridge.StaticGestureChanged += ShowStatic;
                ShowStatic(bridge.ActiveStaticGesture);
            }
        }
        if (showingGesture && Time.unscaledTime >= clearAt) ShowResting();
    }

    private static string GestureText(string gesture)
    {
        switch (gesture)
        {
            case "swipe_left": return "Swipe Left";
            case "swipe_right": return "Swipe Right";
            case "single_click": return "Single Click";
            case "thumbs_up": return "Thumbs Up";
            case "thumbs_down": return "Thumbs Down";
            case "number_1": return "Number 1";
            case "number_2": return "Number 2";
            case "number_3": return "Number 3";
            default: return null;
        }
    }

    private void ShowGesture(string gesture)
    {
        string text = GestureText(gesture);
        if (text == null) return;
        label.text = text;
        label.color = Color.green;
        clearAt = Time.unscaledTime + Mathf.Max(0.1f, displaySeconds);
        showingGesture = true;
        Debug.Log("U21_DISPLAY: " + gesture);
    }

    private void ShowStatic(string gesture)
    {
        staticGesture = gesture;
        if (!showingGesture) ShowResting();
    }

    private void ShowResting()
    {
        showingGesture = false;
        string text = GestureText(staticGesture);
        string nextText = text ?? "Waiting for gesture";
        if (label.text != nextText) Debug.Log("U21_LABEL: " + nextText);
        label.text = nextText;
        label.color = text == null ? Color.white : Color.green;
    }

    void OnDisable()
    {
        if (bridge != null)
        {
            bridge.GestureReceived -= ShowGesture;
            bridge.StaticGestureChanged -= ShowStatic;
        }
        bridge = null;
    }
}
