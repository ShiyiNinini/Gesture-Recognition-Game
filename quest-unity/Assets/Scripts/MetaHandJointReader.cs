using UnityEngine;
using Oculus.Interaction.Input;

public class MetaHandJointReader : MonoBehaviour
{
    [SerializeField]
    private HandRef hand;

    private float timer = 0f;

    void Start()
    {
        Debug.Log("HAND_DEBUG: Script started");

        if (hand == null)
        {
            Debug.LogError("HAND_DEBUG: HandRef is NULL");
        }
        else
        {
            Debug.Log("HAND_DEBUG: HandRef assigned");
        }
    }

    void Update()
    {
        timer += Time.deltaTime;

        if (timer < 0.5f)
            return;

        timer = 0f;

        if (hand == null)
        {
            Debug.LogError("HAND_DEBUG: HandRef is NULL");
            return;
        }

        bool success = hand.GetJointPoseFromWrist(
            HandJointId.HandIndexTip,
            out Pose pose
        );

        if (success)
        {
            Debug.Log(
                $"HAND_DEBUG: IndexTip " +
                $"x={pose.position.x:F4}, " +
                $"y={pose.position.y:F4}, " +
                $"z={pose.position.z:F4}"
            );
        }
        else
        {
            Debug.LogWarning(
                "HAND_DEBUG: IndexTip pose unavailable"
            );
        }
    }
}