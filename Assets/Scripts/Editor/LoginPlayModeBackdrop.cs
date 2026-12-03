using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using XiuXian.Core;

namespace XiuXian.EditorTools
{
    [InitializeOnLoad]
    internal static class LoginPlayModeBackdrop
    {
        private const string PendingKey = "XiuXian.LoginPlayModeBackdrop";
        private const BindingFlags WindowMembers = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly System.Type GameView = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        private static readonly PropertyInfo Viewport = GameView?.GetProperty("viewInWindow", WindowMembers);
        private static readonly PropertyInfo RenderArea = GameView?.GetProperty("targetInView", WindowMembers);
        private static readonly MethodInfo RepaintNow = typeof(EditorWindow).GetMethod("RepaintImmediately", WindowMembers);
        private static int firstPlayFrame;

        static LoginPlayModeBackdrop()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                var startScene = EditorSceneManager.playModeStartScene;
                string path = startScene != null ? AssetDatabase.GetAssetPath(startScene) : SceneManager.GetActiveScene().path;
                if (path != BootstrapSceneBuilder.ScenePath) return;
                SessionState.SetBool(PendingKey, true);
                Show();
            }
            else if (SessionState.GetBool(PendingKey, false))
            {
                if (state == PlayModeStateChange.EnteredPlayMode)
                {
                    // 域重载后 Game View 可能已经呈现登录页，此时只清理仍存留的过渡图。
                    firstPlayFrame = Time.renderedFrameCount;
                    EditorApplication.update += HideAfterFirstFrame;
                }
                else
                    Hide();
            }
        }

        private static void Show()
        {
            if (Viewport == null || RenderArea == null) return;
            var background = LoginCelestialSkin.SpriteFor("background");
            if (background == null) return;
            foreach (EditorWindow window in Resources.FindObjectsOfTypeAll(GameView))
            {
                var root = window.rootVisualElement;
                if (root.Q(PendingKey) != null) continue;
                // Game View 的绘制区域包含编辑器缩放和平移；工具栏、黑边仍由编辑器绘制。
                var image = new IMGUIContainer(() =>
                {
                    if (Event.current.type != EventType.Repaint) return;
                    var viewport = (Rect)Viewport.GetValue(window);
                    GUI.BeginGroup(viewport);
                    GUI.DrawTexture((Rect)RenderArea.GetValue(window), background.texture, ScaleMode.ScaleAndCrop, false);
                    GUI.EndGroup();
                }) { name = PendingKey, pickingMode = PickingMode.Ignore };
                image.StretchToParentSize();
                root.Add(image);
                // 域重载会占用主线程，先让可见的 Game View 呈现这一帧。
                if (RepaintNow != null) RepaintNow.Invoke(window, null);
                else window.Repaint();
            }
        }

        private static void HideAfterFirstFrame()
        {
            if (Time.renderedFrameCount != firstPlayFrame) Hide();
        }

        private static void Hide()
        {
            SessionState.EraseBool(PendingKey);
            EditorApplication.update -= HideAfterFirstFrame;
            if (GameView == null) return;
            foreach (EditorWindow window in Resources.FindObjectsOfTypeAll(GameView))
            {
                window.rootVisualElement.Q(PendingKey)?.RemoveFromHierarchy();
                window.Repaint();
            }
        }
    }
}
