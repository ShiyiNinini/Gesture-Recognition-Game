using UnityEditor.Android;

// Generation may leave numbered copies after the early preprocess hook.
// Run after Meta's manifest callbacks and before Gradle consumes the export.
public sealed class QuestGradleGeneratedGuard : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => int.MaxValue;
    public void OnPostGenerateGradleAndroidProject(string path)
    {
        QuestBuildCacheGuard.QuarantineGradleBuildOutputs();
        QuestBuildCacheGuard.QuarantineNumberedGradleInputs();
    }
}
