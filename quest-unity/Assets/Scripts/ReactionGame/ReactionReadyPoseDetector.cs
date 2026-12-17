using UnityEngine;

// UmeTrack layout, not MediaPipe: tips 0..4, wrist 5, palm 20.
public static class ReactionReadyPoseDetector
{
    static readonly int[] Roots = {8, 11, 14, 17};
    public static bool IsOpenPalm(Vector3[] p)
    {
        if (p == null || p.Length != 21) return false;
        for (int f = 0; f < 4; f++)
        {
            int r = Roots[f];
            if (Vector3.Angle(p[r+1]-p[r], p[r+2]-p[r+1]) > 30f ||
                Vector3.Angle(p[r+2]-p[r+1], p[f+1]-p[r+2]) > 30f ||
                (p[f+1]-p[5]).sqrMagnitude <= (p[r+1]-p[5]).sqrMagnitude)
                return false;
        }
        float palmWidth = Vector3.Distance(p[8], p[17]);
        return palmWidth > .015f &&
            Vector3.Distance(p[0], p[1]) > palmWidth * .65f &&
            Vector3.Angle(p[7]-p[6], p[0]-p[7]) < 40f;
    }
}
