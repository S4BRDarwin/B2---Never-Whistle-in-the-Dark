using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Tsitski.ProBuilderTools {
    [InitializeOnLoad]
    internal static class TextMeshProInstallPrompt {
        private const string Title = "tsitski ProBuilder Tools";
        private const string DemoFolder = "tsitski ProBuilder Tools/Demo/";
        private const string PromptedKey = "Tsitski.ProBuilderTools.TextMeshProPrompted";
#if UNITY_6000_0_OR_NEWER
        private const string PackageName = "com.unity.ugui";
        private const string PackageLabel = "Unity UI (which includes TextMeshPro)";
#else
        private const string PackageName = "com.unity.textmeshpro";
        private const string PackageLabel = "TextMeshPro";
#endif
        private static AddRequest _request;
        private static int _progressId;

        static TextMeshProInstallPrompt() {
            if (Application.isBatchMode)
                return;

            EditorSceneManager.sceneOpened += (scene, _) => PromptForScene(scene);
            EditorApplication.delayCall += PromptForOpenScenes;
        }

        private static string StartupKey {
            get {
                foreach (string guid in AssetDatabase.FindAssets($"{nameof(TextMeshProInstallPrompt)} t:MonoScript")) {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (Path.GetFileNameWithoutExtension(path) == nameof(TextMeshProInstallPrompt) && File.Exists(path))
                        return $"{PromptedKey}.{File.GetCreationTimeUtc(path).Ticks}.{File.GetLastWriteTimeUtc(path).Ticks}";
                }

                return PromptedKey;
            }
        }

        private static void PromptForOpenScenes() {
            string key = StartupKey;
            if (SessionState.GetBool(key, false))
                return;

            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (PromptForScene(SceneManager.GetSceneAt(i))) {
                    SessionState.SetBool(key, true);
                    return;
                }
        }

        private static bool PromptForScene(Scene scene) {
            if (!scene.IsValid() || !scene.path.Contains(DemoFolder) || _request is { IsCompleted: false })
                return false;

            if (EditorUtility.DisplayDialog(Title,
                    $"The demo scene's labels use TextMeshPro, which isn't installed in this project, so they show as missing scripts.\n\nInstall the {PackageLabel} package now?",
                    "Install", "Later"))
                Install();

            return true;
        }

        [MenuItem("Tools/tsitski/ProBuilder/Install TextMeshPro")]
        private static void Install() {
            if (_request != null && !_request.IsCompleted)
                return;

            Debug.Log($"{Title}: installing {PackageLabel}...");
            _progressId = Progress.Start($"Installing {PackageLabel}", null, Progress.Options.Indefinite);
            _request = Client.Add(PackageName);
            EditorApplication.update += WaitForInstall;
        }

        private static void WaitForInstall() {
            if (!_request.IsCompleted) {
                EditorApplication.QueuePlayerLoopUpdate();
                return;
            }

            EditorApplication.update -= WaitForInstall;

            if (_request.Status == StatusCode.Failure) {
                Progress.Finish(_progressId, Progress.Status.Failed);
                Debug.LogError($"{Title}: installing {PackageLabel} failed: {_request.Error.message}");
                return;
            }

            Progress.Finish(_progressId);
            Debug.Log($"{Title}: {_request.Result.displayName} {_request.Result.version} installed. Reopen the demo scene, and click Import TMP Essentials if TextMeshPro asks.");
            Client.Resolve();
            AssetDatabase.Refresh();
        }
    }
}
