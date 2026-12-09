using UnityEditor;
using UnityEditor.SceneManagement;

namespace StarkeStimmen.EditorTools
{
    /// <summary>Opens the podcast hall and starts Play mode, so the show can be tried at once (menu or -executeMethod).</summary>
    public static class StudioPlay
    {
        [MenuItem("On Air/Play Podcast Show")]
        public static void Open()
        {
            if (!System.IO.File.Exists(StudioBuilder.ScenePath)) StudioBuilder.Build();
            EditorSceneManager.OpenScene(StudioBuilder.ScenePath);
            EditorApplication.EnterPlaymode();
        }
    }
}
